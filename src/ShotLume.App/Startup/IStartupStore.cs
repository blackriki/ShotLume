namespace ShotLume.App.Startup;

public interface IStartupStore
{
    string? Read(string valueName);

    void Write(string valueName, string command);

    void Delete(string valueName);
}
