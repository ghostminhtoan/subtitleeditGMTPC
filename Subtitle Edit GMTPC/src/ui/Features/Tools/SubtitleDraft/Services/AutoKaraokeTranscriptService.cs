using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.Config;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

public static class AutoKaraokeTranscriptService
{
    public const string AutoKaraokeDownloadUrl = "https://github.com/ghostminhtoan/subtitleeditGMTPC/releases/download/assets/AutoKaraoke.7z";
    public const string MelBandRoformerDownloadUrl = "https://github.com/ghostminhtoan/subtitleeditGMTPC/releases/download/assets/MelBandRoformer.7z";

    public static string GetPreferredAutoKaraokeDir()
    {
        var portableDir = Configuration.DataDirectory ?? Path.Combine(AppContext.BaseDirectory, ".portable");
        return Path.Combine(portableDir, "AutoKaraoke");
    }

    public static bool IsMelBandRoformerReady()
    {
        var candidates = new[]
        {
            Path.Combine(GetPreferredAutoKaraokeDir(), "models", "melband-roformer-kim-vocals", "MelBandRoformer.ckpt"),
            Path.Combine(AppContext.BaseDirectory, ".portable", "AutoKaraoke", "models", "melband-roformer-kim-vocals", "MelBandRoformer.ckpt"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "melband-roformer-infer", "melband-roformer-kim-vocals", "MelBandRoformer.ckpt")
        };
        foreach (var c in candidates)
        {
            if (File.Exists(c) && new FileInfo(c).Length > 100_000_000)
            {
                return true;
            }
        }
        return false;
    }

    public static string? FindPythonExecutable()
    {
        // 0. Ưu tiên cao nhất: Thư mục .portable\AutoKaraoke độc lập (đảm bảo chạy tốt trên máy khác)
        var portableDir = Configuration.DataDirectory ?? Path.Combine(AppContext.BaseDirectory, ".portable");
        var portableCandidates = new[]
        {
            Path.Combine(portableDir, "AutoKaraoke", "python", "python.exe"),
            Path.Combine(portableDir, "AutoKaraoke", "python.exe"),
            Path.Combine(portableDir, "AutoKaraoke", "AutoKaraoke", "python", "python.exe"),
            Path.Combine(portableDir, "AutoKaraoke", "AutoKaraoke", "python.exe"),
            Path.Combine(AppContext.BaseDirectory, ".portable", "AutoKaraoke", "python", "python.exe"),
            Path.Combine(AppContext.BaseDirectory, ".portable", "AutoKaraoke", "python.exe"),
            Path.Combine(AppContext.BaseDirectory, ".portable", "AutoKaraoke", "AutoKaraoke", "python", "python.exe"),
            Path.Combine(AppContext.BaseDirectory, "AutoKaraoke", "python", "python.exe"),
            Path.Combine(AppContext.BaseDirectory, "AutoKaraoke", "python.exe"),
            Path.Combine(AppContext.BaseDirectory, "AutoKaraoke", "AutoKaraoke", "python", "python.exe"),
        };

        foreach (var p in portableCandidates)
        {
            if (File.Exists(p))
            {
                return p;
            }
        }

#if DEBUG
        // 1. Chỉ dùng khi Debug phát triển nội bộ: Kiểm tra môi trường AI chuyên dụng trên máy (R:\AI_Tools)
        const string rAiPython = @"R:\AI_Tools\system\python\python.exe";
        if (File.Exists(rAiPython))
        {
            return rAiPython;
        }

        // 2. Kiểm tra thư mục Local AppData Python (Debug dev)
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var python314 = Path.Combine(localAppData, "Programs", "Python", "Python314", "python.exe");
        if (File.Exists(python314))
        {
            return python314;
        }

        var python311 = Path.Combine(localAppData, "Programs", "Python", "Python311", "python.exe");
        if (File.Exists(python311))
        {
            return python311;
        }

        var python310 = Path.Combine(localAppData, "Programs", "Python", "Python310", "python.exe");
        if (File.Exists(python310))
        {
            return python310;
        }
#endif

        return null;
    }

    public static string FindFfmpegExecutable()
    {
        var settingsPath = Se.Settings.General.FfmpegPath;
        if (!string.IsNullOrWhiteSpace(settingsPath) && File.Exists(settingsPath))
        {
            return settingsPath;
        }

        var portableFfmpeg = Path.Combine(Se.FfmpegFolder, "ffmpeg.exe");
        if (File.Exists(portableFfmpeg))
        {
            return portableFfmpeg;
        }

        var appDirFfmpeg = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
        if (File.Exists(appDirFfmpeg))
        {
            return appDirFfmpeg;
        }

        var subDirFfmpeg = Path.Combine(AppContext.BaseDirectory, "ffmpeg", "ffmpeg.exe");
        if (File.Exists(subDirFfmpeg))
        {
            return subDirFfmpeg;
        }

#if DEBUG
        const string rFfmpeg = @"R:\Subtitle Edit\ffmpeg\ffmpeg.exe";
        if (File.Exists(rFfmpeg))
        {
            return rFfmpeg;
        }
#endif

        return "ffmpeg";
    }

    public static string? FindEngineScript()
    {
        // 0. Ưu tiên số 1: Script chính thức đi kèm ứng dụng (được đóng gói cùng bản build mới nhất)
        var bundledScript = Path.Combine(AppContext.BaseDirectory, "tools", "karaoke_aligner", "auto_karaoke_engine.py");
        if (File.Exists(bundledScript))
        {
            SyncScriptToPortableDirs(bundledScript);
            return bundledScript;
        }

        // 1. Thư mục .portable\AutoKaraoke
        var portableDir = Configuration.DataDirectory ?? Path.Combine(AppContext.BaseDirectory, ".portable");
        var portableCandidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "tools", "karaoke_aligner", "auto_karaoke_engine.py"),
            Path.Combine(portableDir, "AutoKaraoke", "tools", "karaoke_aligner", "auto_karaoke_engine.py"),
            Path.Combine(portableDir, "AutoKaraoke", "auto_karaoke_engine.py"),
            Path.Combine(portableDir, "AutoKaraoke", "AutoKaraoke", "tools", "karaoke_aligner", "auto_karaoke_engine.py"),
            Path.Combine(portableDir, "AutoKaraoke", "AutoKaraoke", "auto_karaoke_engine.py"),
            Path.Combine(AppContext.BaseDirectory, ".portable", "AutoKaraoke", "tools", "karaoke_aligner", "auto_karaoke_engine.py"),
            Path.Combine(AppContext.BaseDirectory, ".portable", "AutoKaraoke", "auto_karaoke_engine.py"),
            Path.Combine(AppContext.BaseDirectory, ".portable", "AutoKaraoke", "AutoKaraoke", "tools", "karaoke_aligner", "auto_karaoke_engine.py"),
            Path.Combine(AppContext.BaseDirectory, "AutoKaraoke", "tools", "karaoke_aligner", "auto_karaoke_engine.py"),
            Path.Combine(AppContext.BaseDirectory, "AutoKaraoke", "auto_karaoke_engine.py"),
            Path.Combine(AppContext.BaseDirectory, "AutoKaraoke", "AutoKaraoke", "tools", "karaoke_aligner", "auto_karaoke_engine.py"),
        };

        foreach (var s in portableCandidates)
        {
            if (File.Exists(s))
            {
                return s;
            }
        }

#if DEBUG
        // Chỉ dùng khi Debug: Dò ngược lên các thư mục cha repo git
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 5 && dir != null; i++)
        {
            var candidate = Path.Combine(dir.FullName, "Subtitle Edit GMTPC", "tools", "karaoke_aligner", "auto_karaoke_engine.py");
            if (File.Exists(candidate))
            {
                SyncScriptToPortableDirs(candidate);
                return candidate;
            }

            var candidate2 = Path.Combine(dir.FullName, "tools", "karaoke_aligner", "auto_karaoke_engine.py");
            if (File.Exists(candidate2))
            {
                SyncScriptToPortableDirs(candidate2);
                return candidate2;
            }

            dir = dir.Parent;
        }
#endif

        return null;
    }

    private static void SyncScriptToPortableDirs(string sourceScriptPath)
    {
        try
        {
            var sourceDir = Path.GetDirectoryName(sourceScriptPath);
            if (string.IsNullOrEmpty(sourceDir) || !Directory.Exists(sourceDir)) return;

            var portableDir = Configuration.DataDirectory ?? Path.Combine(AppContext.BaseDirectory, ".portable");
            var targetDirs = new[]
            {
                Path.Combine(portableDir, "AutoKaraoke", "tools", "karaoke_aligner"),
                Path.Combine(portableDir, "AutoKaraoke"),
                Path.Combine(AppContext.BaseDirectory, ".portable", "AutoKaraoke", "tools", "karaoke_aligner"),
                Path.Combine(AppContext.BaseDirectory, ".portable", "AutoKaraoke"),
            };

            var filesToSync = new[] { "auto_karaoke_engine.py", "zh_trans.py" };
            foreach (var tDir in targetDirs)
            {
                if (Directory.Exists(tDir))
                {
                    foreach (var fn in filesToSync)
                    {
                        var srcFile = Path.Combine(sourceDir, fn);
                        var dstFile = Path.Combine(tDir, fn);
                        if (File.Exists(srcFile))
                        {
                            bool needCopy = !File.Exists(dstFile) || File.GetLastWriteTimeUtc(srcFile) > File.GetLastWriteTimeUtc(dstFile);
                            if (needCopy)
                            {
                                File.Copy(srcFile, dstFile, overwrite: true);
                            }
                        }
                    }
                }
            }
        }
        catch
        {
            // Ignore background sync errors
        }
    }

    public static bool IsAutoKaraokeReady()
    {
        var py = FindPythonExecutable();
        var sc = FindEngineScript();
        return !string.IsNullOrEmpty(py) && !string.IsNullOrEmpty(sc);
    }

    public static async Task<string> RunAutoKaraokeAsync(
        string mediaPath,
        string lyricsText,
        string langCode,
        string? exportVocalPath,
        string? exportBackgroundPath,
        string? remuxOutputPath,
        string? remuxTracks,
        IProgress<(double Percent, string Message)>? progress,
        Action<string>? logAction,
        CancellationToken cancellationToken,
        string alignerModel = "auto",
        string separatorModel = "mel_band_roformer")
    {
        if (string.IsNullOrWhiteSpace(mediaPath) || !File.Exists(mediaPath))
        {
            throw new FileNotFoundException("Input video or audio file not found.", mediaPath);
        }

        if (string.IsNullOrWhiteSpace(lyricsText))
        {
            throw new ArgumentException("Song lyrics cannot be empty.", nameof(lyricsText));
        }

        var pythonExe = FindPythonExecutable();
        var ffmpegExe = FindFfmpegExecutable();
        var scriptPath = FindEngineScript();

        if (string.IsNullOrEmpty(scriptPath) || !File.Exists(scriptPath))
        {
            throw new FileNotFoundException("Cannot find engine script 'auto_karaoke_engine.py' in tools/karaoke_aligner folder.");
        }

        var workFolder = Path.Combine(Path.GetTempPath(), "se_auto_karaoke_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workFolder);

        var tempLyrics = Path.Combine(workFolder, "lyrics.txt");
        var tempAss = Path.Combine(workFolder, "output_karaoke.ass");

        await File.WriteAllTextAsync(tempLyrics, lyricsText, Encoding.UTF8, cancellationToken).ConfigureAwait(false);

        var argsBuilder = new StringBuilder();
        argsBuilder.Append($"\"{scriptPath}\" --input \"{mediaPath}\" --lyrics \"{tempLyrics}\" --output \"{tempAss}\" --lang \"{langCode}\" --ffmpeg \"{ffmpegExe}\"");

        if (!string.IsNullOrWhiteSpace(exportVocalPath))
        {
            argsBuilder.Append($" --export-vocal \"{exportVocalPath}\"");
        }
        if (!string.IsNullOrWhiteSpace(exportBackgroundPath))
        {
            argsBuilder.Append($" --export-background \"{exportBackgroundPath}\"");
        }
        if (!string.IsNullOrWhiteSpace(remuxOutputPath) && !string.IsNullOrWhiteSpace(remuxTracks))
        {
            argsBuilder.Append($" --remux-output \"{remuxOutputPath}\" --remux-tracks \"{remuxTracks}\"");
        }
        if (!string.IsNullOrWhiteSpace(alignerModel) && alignerModel != "auto")
        {
            argsBuilder.Append($" --aligner-model \"{alignerModel}\"");
        }
        if (!string.IsNullOrWhiteSpace(separatorModel))
        {
            argsBuilder.Append($" --separator-model \"{separatorModel}\"");
        }

        var arguments = argsBuilder.ToString();

        logAction?.Invoke($"[INFO] Python: {pythonExe}");
        logAction?.Invoke($"[INFO] FFmpeg: {ffmpegExe}");
        logAction?.Invoke($"[INFO] Script: {scriptPath}");
        if (!string.IsNullOrWhiteSpace(exportVocalPath)) logAction?.Invoke($"[INFO] Export Vocal: {exportVocalPath}");
        if (!string.IsNullOrWhiteSpace(exportBackgroundPath)) logAction?.Invoke($"[INFO] Export Background: {exportBackgroundPath}");
        if (!string.IsNullOrWhiteSpace(remuxOutputPath)) logAction?.Invoke($"[INFO] Remux Output: {remuxOutputPath} (Tracks: {remuxTracks})");
        logAction?.Invoke($"[INFO] Starting process...");

        var startInfo = new ProcessStartInfo
        {
            FileName = pythonExe,
            Arguments = arguments,
            WorkingDirectory = Path.GetDirectoryName(scriptPath) ?? string.Empty,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        startInfo.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
        startInfo.EnvironmentVariables["PYTHONUTF8"] = "1";

        using var process = new Process { StartInfo = startInfo };
        var errorBuilder = new StringBuilder();

        process.OutputDataReceived += (_, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Data)) return;

            var line = e.Data.Trim();
            if (line.StartsWith("PROGRESS:", StringComparison.OrdinalIgnoreCase))
            {
                var parts = line.Split(':', 3);
                if (parts.Length >= 3 && double.TryParse(parts[1], out var pct))
                {
                    progress?.Report((pct, parts[2]));
                    logAction?.Invoke($"[{pct:0}%] {parts[2]}");
                    return;
                }
            }

            logAction?.Invoke(line);
        };

        process.ErrorDataReceived += (_, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Data)) return;
            errorBuilder.AppendLine(e.Data);
            logAction?.Invoke($"[DEBUG] {e.Data}");
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(true);
                }
            }
            catch
            {
                // Ignore kill errors on cancel
            }
            throw;
        }

        if (process.ExitCode != 0 || !File.Exists(tempAss))
        {
            var err = errorBuilder.ToString();
            throw new InvalidOperationException($"Auto Karaoke process failed (Exit code {process.ExitCode}): {err}");
        }

        var assContent = await File.ReadAllTextAsync(tempAss, Encoding.UTF8, cancellationToken).ConfigureAwait(false);

        try
        {
            Directory.Delete(workFolder, true);
        }
        catch
        {
            // Ignore temp folder cleanup failure
        }

        return assContent;
    }

    public static async Task RunExportStemsOnlyAsync(
        string mediaPath,
        string vocalPath,
        string backgroundPath,
        IProgress<(double Percent, string Message)>? progress,
        Action<string>? logAction,
        CancellationToken cancellationToken,
        string separatorModel = "mel_band_roformer")
    {
        if (string.IsNullOrWhiteSpace(mediaPath) || !File.Exists(mediaPath))
        {
            throw new FileNotFoundException("Input video or audio file not found.", mediaPath);
        }

        var pythonExe = FindPythonExecutable();
        var ffmpegExe = FindFfmpegExecutable();
        var scriptPath = FindEngineScript();

        if (string.IsNullOrEmpty(scriptPath) || !File.Exists(scriptPath))
        {
            throw new FileNotFoundException("Cannot find engine script 'auto_karaoke_engine.py' in tools/karaoke_aligner folder.");
        }

        var argsBuilder = new StringBuilder();
        argsBuilder.Append($"\"{scriptPath}\" --input \"{mediaPath}\" --stems-only --ffmpeg \"{ffmpegExe}\"");

        if (!string.IsNullOrWhiteSpace(vocalPath))
        {
            argsBuilder.Append($" --export-vocal \"{vocalPath}\"");
        }
        if (!string.IsNullOrWhiteSpace(backgroundPath))
        {
            argsBuilder.Append($" --export-background \"{backgroundPath}\"");
        }
        if (!string.IsNullOrWhiteSpace(separatorModel))
        {
            argsBuilder.Append($" --separator-model \"{separatorModel}\"");
        }

        var arguments = argsBuilder.ToString();

        logAction?.Invoke($"[INFO] Python: {pythonExe}");
        logAction?.Invoke($"[INFO] FFmpeg: {ffmpegExe}");
        logAction?.Invoke($"[INFO] Script: {scriptPath}");
        if (!string.IsNullOrWhiteSpace(vocalPath)) logAction?.Invoke($"[INFO] Target Vocal: {vocalPath}");
        if (!string.IsNullOrWhiteSpace(backgroundPath)) logAction?.Invoke($"[INFO] Target Background: {backgroundPath}");
        logAction?.Invoke($"[INFO] Starting {(separatorModel == "demucs" ? "Demucs AI" : "Mel-Band RoFormer SOTA")} stems separation...");

        var startInfo = new ProcessStartInfo
        {
            FileName = pythonExe,
            Arguments = arguments,
            WorkingDirectory = Path.GetDirectoryName(scriptPath) ?? string.Empty,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        startInfo.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
        startInfo.EnvironmentVariables["PYTHONUTF8"] = "1";

        using var process = new Process { StartInfo = startInfo };
        var errorBuilder = new StringBuilder();

        process.OutputDataReceived += (_, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Data)) return;

            var line = e.Data.Trim();
            if (line.StartsWith("PROGRESS:", StringComparison.OrdinalIgnoreCase))
            {
                var parts = line.Split(':', 3);
                if (parts.Length >= 3 && double.TryParse(parts[1], out var pct))
                {
                    progress?.Report((pct, parts[2]));
                    logAction?.Invoke($"[{pct:0}%] {parts[2]}");
                    return;
                }
            }

            logAction?.Invoke(line);
        };

        process.ErrorDataReceived += (_, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Data)) return;
            errorBuilder.AppendLine(e.Data);
            logAction?.Invoke($"[DEBUG] {e.Data}");
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(true);
                }
            }
            catch
            {
                // Ignore kill errors on cancel
            }
            throw;
        }

        if (process.ExitCode != 0)
        {
            var err = errorBuilder.ToString();
            throw new InvalidOperationException($"Stems separation failed (Exit code {process.ExitCode}): {err}");
        }
    }

    public static async Task RunRemuxOnlyAsync(
        string mediaPath,
        string remuxOutputPath,
        string remuxTracks,
        string? exportVocalPath,
        string? exportBackgroundPath,
        IProgress<(double Percent, string Message)>? progress,
        Action<string>? logAction,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(mediaPath) || !File.Exists(mediaPath))
        {
            throw new FileNotFoundException("Input video or audio file not found.", mediaPath);
        }

        var pythonExe = FindPythonExecutable();
        var ffmpegExe = FindFfmpegExecutable();
        var scriptPath = FindEngineScript();

        if (string.IsNullOrEmpty(scriptPath) || !File.Exists(scriptPath))
        {
            throw new FileNotFoundException("Cannot find engine script 'auto_karaoke_engine.py' in tools/karaoke_aligner folder.");
        }

        var argsBuilder = new StringBuilder();
        argsBuilder.Append($"\"{scriptPath}\" --input \"{mediaPath}\" --remux-only --remux-output \"{remuxOutputPath}\" --remux-tracks \"{remuxTracks}\" --ffmpeg \"{ffmpegExe}\"");

        if (!string.IsNullOrWhiteSpace(exportVocalPath))
        {
            argsBuilder.Append($" --export-vocal \"{exportVocalPath}\"");
        }
        if (!string.IsNullOrWhiteSpace(exportBackgroundPath))
        {
            argsBuilder.Append($" --export-background \"{exportBackgroundPath}\"");
        }

        var arguments = argsBuilder.ToString();

        logAction?.Invoke($"[INFO] Python: {pythonExe}");
        logAction?.Invoke($"[INFO] FFmpeg: {ffmpegExe}");
        logAction?.Invoke($"[INFO] Script: {scriptPath}");
        logAction?.Invoke($"[INFO] Remux Output: {remuxOutputPath}");
        logAction?.Invoke($"[INFO] Audio Tracks: {remuxTracks}");
        if (!string.IsNullOrWhiteSpace(exportVocalPath)) logAction?.Invoke($"[INFO] Export Vocal: {exportVocalPath}");
        if (!string.IsNullOrWhiteSpace(exportBackgroundPath)) logAction?.Invoke($"[INFO] Export Background: {exportBackgroundPath}");
        logAction?.Invoke($"[INFO] Starting Multi-Track Remux...");

        var startInfo = new ProcessStartInfo
        {
            FileName = pythonExe,
            Arguments = arguments,
            WorkingDirectory = Path.GetDirectoryName(scriptPath) ?? string.Empty,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        startInfo.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
        startInfo.EnvironmentVariables["PYTHONUTF8"] = "1";

        using var process = new Process { StartInfo = startInfo };
        var errorBuilder = new StringBuilder();

        process.OutputDataReceived += (_, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Data)) return;

            var line = e.Data.Trim();
            if (line.StartsWith("PROGRESS:", StringComparison.OrdinalIgnoreCase))
            {
                var parts = line.Split(':', 3);
                if (parts.Length >= 3 && double.TryParse(parts[1], out var pct))
                {
                    progress?.Report((pct, parts[2]));
                    logAction?.Invoke($"[{pct:0}%] {parts[2]}");
                    return;
                }
            }

            logAction?.Invoke(line);
        };

        process.ErrorDataReceived += (_, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Data)) return;
            errorBuilder.AppendLine(e.Data);
            logAction?.Invoke($"[DEBUG] {e.Data}");
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(true);
                }
            }
            catch
            {
                // Ignore kill errors on cancel
            }
            throw;
        }

        if (process.ExitCode != 0)
        {
            var err = errorBuilder.ToString();
            throw new InvalidOperationException($"Remux process failed (Exit code {process.ExitCode}): {err}");
        }
    }
}
