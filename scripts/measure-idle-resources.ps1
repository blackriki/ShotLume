[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$ExePath,
    [string]$OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;

public static class LiteShotGuiResourceReader
{
    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(IntPtr process, uint flags);

    public static uint GetGdi(IntPtr process)
    {
        return GetGuiResources(process, 0);
    }

    public static uint GetUser(IntPtr process)
    {
        return GetGuiResources(process, 1);
    }
}
"@

function Get-ResourceSample {
    param(
        [Parameter(Mandatory)]
        [System.Diagnostics.Process]$Process,
        [Parameter(Mandatory)]
        [int]$ElapsedSeconds
    )

    $Process.Refresh()
    $cpuBefore = $Process.TotalProcessorTime
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    Start-Sleep -Seconds 1
    $clock.Stop()
    $Process.Refresh()
    $cpuAfter = $Process.TotalProcessorTime
    $cpuPercent = (
        ($cpuAfter - $cpuBefore).TotalMilliseconds /
        $clock.Elapsed.TotalMilliseconds /
        [Environment]::ProcessorCount) * 100

    return [pscustomobject]@{
        ElapsedSeconds = $ElapsedSeconds
        WorkingSetBytes = $Process.WorkingSet64
        CpuPercent = [Math]::Round($cpuPercent, 3)
        GdiObjects = [LiteShotGuiResourceReader]::GetGdi($Process.Handle)
        UserObjects = [LiteShotGuiResourceReader]::GetUser($Process.Handle)
        Threads = $Process.Threads.Count
        Handles = $Process.HandleCount
    }
}

$resolvedExe = (Resolve-Path -LiteralPath $ExePath).Path
$process = Start-Process -FilePath $resolvedExe -PassThru -WindowStyle Hidden
try {
    Start-Sleep -Seconds 9
    $sample10 = Get-ResourceSample -Process $process -ElapsedSeconds 10
    Start-Sleep -Seconds 49
    $sample60 = Get-ResourceSample -Process $process -ElapsedSeconds 60
    $result = [pscustomobject]@{
        Executable = $resolvedExe
        ProcessId = $process.Id
        Samples = @($sample10, $sample60)
    }

    $result.Samples | Format-Table -AutoSize
    if (-not [string]::IsNullOrWhiteSpace($OutputPath)) {
        $fullOutputPath = [System.IO.Path]::GetFullPath($OutputPath)
        $directory = [System.IO.Path]::GetDirectoryName($fullOutputPath)
        [System.IO.Directory]::CreateDirectory($directory) | Out-Null
        $result | ConvertTo-Json -Depth 4 |
            Set-Content -LiteralPath $fullOutputPath -Encoding UTF8
        Write-Host "Metrics: $fullOutputPath"
    }
}
finally {
    if (-not $process.HasExited) {
        $process.CloseMainWindow() | Out-Null
        Start-Sleep -Milliseconds 500
    }

    if (-not $process.HasExited) {
        $process.Kill()
    }

    $process.WaitForExit()
    $process.Dispose()
}
