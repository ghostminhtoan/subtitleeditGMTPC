using System;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

public static class HardwareInfoService
{
    public static async Task<(string gpu, string cpu, string ram, string mainboard)> GetAllHardwareInfoAsync()
    {
        return await Task.Run(() =>
        {
            var script = """
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$gpu = (Get-CimInstance Win32_VideoController | ForEach-Object {
    "Tên: " + $_.Name + "`nDriver: " + $_.DriverVersion + "`nĐộ phân giải: " + $_.CurrentHorizontalResolution + "x" + $_.CurrentVerticalResolution + "`nTần số quét: " + $_.CurrentRefreshRate + " Hz"
}) -join "`n---`n"

$cpu = (Get-CimInstance Win32_Processor | ForEach-Object {
    "Tên: " + $_.Name + "`nSố nhân / Luồng: " + $_.NumberOfCores + " Cores / " + $_.NumberOfLogicalProcessors + " Threads`nTần số cơ sở: " + $_.MaxClockSpeed + " MHz"
}) -join "`n---`n"

$mems = Get-CimInstance Win32_PhysicalMemory
$total = 0
$memList = @()
foreach ($m in $mems) {
    $capGb = [math]::Round($m.Capacity / 1GB, 1)
    $total += $capGb
    $memList += ("Thanh RAM: " + $capGb + " GB (" + $m.Manufacturer + " " + $m.Speed + " MHz)")
}
$ram = "Tổng RAM: " + $total + " GB`n" + ($memList -join "`n")

$mb = (Get-CimInstance Win32_BaseBoard | ForEach-Object {
    "Nhà sản xuất: " + $_.Manufacturer + "`nModel: " + $_.Product + "`nSerial: " + $_.SerialNumber
}) -join "`n---`n"

Write-Output "===GPU==="
Write-Output $gpu
Write-Output "===CPU==="
Write-Output $cpu
Write-Output "===RAM==="
Write-Output $ram
Write-Output "===MB==="
Write-Output $mb
""";

            var output = RunEncodedPsScript(script, 25000);
            string gpu = ExtractSection(output, "===GPU===", "===CPU===");
            string cpu = ExtractSection(output, "===CPU===", "===RAM===");
            string ram = ExtractSection(output, "===RAM===", "===MB===");
            string mb = ExtractSection(output, "===MB===", null);

            if (string.IsNullOrWhiteSpace(gpu)) gpu = "Không thể nhận diện GPU hệ thống.";
            if (string.IsNullOrWhiteSpace(cpu)) cpu = $"CPU: {Environment.ProcessorCount} Logical Processors";
            if (string.IsNullOrWhiteSpace(ram)) ram = "Không thể nhận diện chi tiết RAM.";
            if (string.IsNullOrWhiteSpace(mb)) mb = "Không thể nhận diện Bo mạch chủ.";

            return (gpu, cpu, ram, mb);
        });
    }

    public static string GetGpuInfo()
    {
        var script = """
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
(Get-CimInstance Win32_VideoController | ForEach-Object {
    "Tên: " + $_.Name + "`nDriver: " + $_.DriverVersion + "`nĐộ phân giải: " + $_.CurrentHorizontalResolution + "x" + $_.CurrentVerticalResolution + "`nTần số quét: " + $_.CurrentRefreshRate + " Hz"
}) -join "`n---`n"
""";
        var outText = RunEncodedPsScript(script, 8000);
        return !string.IsNullOrWhiteSpace(outText) ? outText.Trim() : "Không thể nhận diện GPU hệ thống.";
    }

    public static string GetCpuInfo()
    {
        var script = """
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
(Get-CimInstance Win32_Processor | ForEach-Object {
    "Tên: " + $_.Name + "`nSố nhân / Luồng: " + $_.NumberOfCores + " Cores / " + $_.NumberOfLogicalProcessors + " Threads`nTần số cơ sở: " + $_.MaxClockSpeed + " MHz"
}) -join "`n---`n"
""";
        var outText = RunEncodedPsScript(script, 8000);
        return !string.IsNullOrWhiteSpace(outText) ? outText.Trim() : $"CPU: {Environment.ProcessorCount} Logical Processors";
    }

    public static string GetRamInfo()
    {
        var script = """
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$mems = Get-CimInstance Win32_PhysicalMemory
$total = 0
$memList = @()
foreach ($m in $mems) {
    $capGb = [math]::Round($m.Capacity / 1GB, 1)
    $total += $capGb
    $memList += ("Thanh RAM: " + $capGb + " GB (" + $m.Manufacturer + " " + $m.Speed + " MHz)")
}
"Tổng RAM: " + $total + " GB`n" + ($memList -join "`n")
""";
        var outText = RunEncodedPsScript(script, 8000);
        return !string.IsNullOrWhiteSpace(outText) ? outText.Trim() : "Không thể nhận diện chi tiết RAM.";
    }

    public static string GetMainboardInfo()
    {
        var script = """
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
(Get-CimInstance Win32_BaseBoard | ForEach-Object {
    "Nhà sản xuất: " + $_.Manufacturer + "`nModel: " + $_.Product + "`nSerial: " + $_.SerialNumber
}) -join "`n---`n"
""";
        var outText = RunEncodedPsScript(script, 8000);
        return !string.IsNullOrWhiteSpace(outText) ? outText.Trim() : "Không thể nhận diện Bo mạch chủ.";
    }

    private static string ExtractSection(string text, string startTag, string? endTag)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        int start = text.IndexOf(startTag, StringComparison.OrdinalIgnoreCase);
        if (start < 0) return string.Empty;
        start += startTag.Length;

        int end = endTag != null ? text.IndexOf(endTag, start, StringComparison.OrdinalIgnoreCase) : text.Length;
        if (end < 0) end = text.Length;

        return text.Substring(start, end - start).Trim();
    }

    private static string RunEncodedPsScript(string script, int timeoutMs = 25000)
    {
        try
        {
            var bytes = Encoding.Unicode.GetBytes(script);
            var base64 = Convert.ToBase64String(bytes);

            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {base64}",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            if (p == null) return string.Empty;

            var errTask = p.StandardError.ReadToEndAsync();
            var outTask = p.StandardOutput.ReadToEndAsync();

            if (p.WaitForExit(timeoutMs))
            {
                Task.WaitAll(new Task[] { errTask, outTask }, 3000);
                return outTask.Result;
            }
            else
            {
                try { p.Kill(); } catch { }
                return string.Empty;
            }
        }
        catch
        {
            return string.Empty;
        }
    }
}
