using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

public static class HardwareInfoService
{
    public static async Task<(string gpu, string cpu, string ram, string mainboard)> GetAllHardwareInfoAsync()
    {
        return await Task.Run(() =>
        {
            var gpu = GetGpuInfo();
            var cpu = GetCpuInfo();
            var ram = GetRamInfo();
            var mb = GetMainboardInfo();
            return (gpu, cpu, ram, mb);
        });
    }

    public static string GetGpuInfo()
    {
        try
        {
            var cmd = "Get-CimInstance Win32_VideoController | ForEach-Object { 'Tên: ' + $_.Name + \"`nDriver: \" + $_.DriverVersion + \"`nĐộ phân giải: \" + $_.CurrentHorizontalResolution + 'x' + $_.CurrentVerticalResolution + \"`nTần số quét: \" + $_.CurrentRefreshRate + ' Hz' }";
            var output = RunPsScript(cmd);
            if (!string.IsNullOrWhiteSpace(output))
            {
                return output.Trim();
            }
        }
        catch (Exception ex)
        {
            return $"Lỗi thu thập GPU: {ex.Message}";
        }

        return "Không thể nhận diện GPU hệ thống.";
    }

    public static string GetCpuInfo()
    {
        try
        {
            var cmd = "Get-CimInstance Win32_Processor | ForEach-Object { 'Tên: ' + $_.Name + \"`nSố nhân / Luồng: \" + $_.NumberOfCores + ' Cores / ' + $_.NumberOfLogicalProcessors + \" Threads`nTần số cơ sở: \" + $_.MaxClockSpeed + ' MHz' }";
            var output = RunPsScript(cmd);
            if (!string.IsNullOrWhiteSpace(output))
            {
                return output.Trim();
            }
        }
        catch (Exception ex)
        {
            return $"Lỗi thu thập CPU: {ex.Message}";
        }

        return $"CPU: {Environment.ProcessorCount} Logical Processors";
    }

    public static string GetRamInfo()
    {
        try
        {
            var cmd = "$mems = Get-CimInstance Win32_PhysicalMemory; $total = 0; $sb = New-Object System.Text.StringBuilder; foreach ($m in $mems) { $capGb = [math]::Round($m.Capacity / 1GB, 1); $total += $capGb; [void]$sb.AppendLine(\"Thanh RAM: $capGb GB (\" + $m.Manufacturer + \" \" + $m.Speed + \" MHz)\") }; $sb.Insert(0, \"Tổng RAM: $total GB`n\"); $sb.ToString()";
            var output = RunPsScript(cmd);
            if (!string.IsNullOrWhiteSpace(output))
            {
                return output.Trim();
            }
        }
        catch (Exception ex)
        {
            return $"Lỗi thu thập RAM: {ex.Message}";
        }

        return "Không thể nhận diện chi tiết RAM.";
    }

    public static string GetMainboardInfo()
    {
        try
        {
            var cmd = "Get-CimInstance Win32_BaseBoard | ForEach-Object { 'Nhà sản xuất: ' + $_.Manufacturer + \"`nModel: \" + $_.Product + \"`nSerial: \" + $_.SerialNumber }";
            var output = RunPsScript(cmd);
            if (!string.IsNullOrWhiteSpace(output))
            {
                return output.Trim();
            }
        }
        catch (Exception ex)
        {
            return $"Lỗi thu thập Mainboard: {ex.Message}";
        }

        return "Không thể nhận diện Bo mạch chủ.";
    }

    private static string RunPsScript(string script)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell",
                Arguments = $"-NoProfile -NonInteractive -Command \"{script}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            if (p == null) return string.Empty;
            var outText = p.StandardOutput.ReadToEnd();
            p.WaitForExit(4000);
            return outText;
        }
        catch
        {
            return string.Empty;
        }
    }
}

