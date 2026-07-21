using System.IO.Pipes;
using System.Text;
using ClipLume.App.Diagnostics;

namespace ClipLume.App;

public sealed class SingleInstanceService : IDisposable
{
    private readonly string _name;
    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _cancellation = new();
    private Task? _serverTask;

    private SingleInstanceService(string name, Mutex mutex, bool isPrimary)
    {
        _name = name;
        _mutex = mutex;
        IsPrimary = isPrimary;
    }

    public event EventHandler<SingleInstanceCommand>? CommandReceived;

    public bool IsPrimary { get; }

    private string PipeName => $"{_name}.Pipe";

    public static SingleInstanceService Create(string name)
    {
        var mutex = new Mutex(initiallyOwned: true, $"Local\\{name}", out var createdNew);
        return new SingleInstanceService(name, mutex, createdNew);
    }

    public static void NotifyPrimary(string name, SingleInstanceCommand command)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", $"{name}.Pipe", PipeDirection.Out);
            client.Connect(350);
            var bytes = Encoding.UTF8.GetBytes(command.ToString());
            client.Write(bytes, 0, bytes.Length);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
        {
            _ = ex;
            // If the primary instance is busy starting up, the duplicate process still exits.
        }
    }

    public void StartServer(FileLogger logger)
    {
        if (!IsPrimary)
        {
            return;
        }

        _serverTask = Task.Run(async () =>
        {
            while (!_cancellation.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    await server.WaitForConnectionAsync(_cancellation.Token);
                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var text = await reader.ReadToEndAsync(_cancellation.Token);
                    if (Enum.TryParse<SingleInstanceCommand>(text, out var command))
                    {
                        CommandReceived?.Invoke(this, command);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    logger.Error("Single instance pipe failed.", ex);
                }
            }
        });
    }

    public void Dispose()
    {
        _cancellation.Cancel();
        try
        {
            _serverTask?.Wait(250);
        }
        catch (AggregateException)
        {
            // The server task may be cancelled while blocked in pipe I/O.
        }

        if (IsPrimary)
        {
            _mutex.ReleaseMutex();
        }

        _mutex.Dispose();
        _cancellation.Dispose();
    }
}
