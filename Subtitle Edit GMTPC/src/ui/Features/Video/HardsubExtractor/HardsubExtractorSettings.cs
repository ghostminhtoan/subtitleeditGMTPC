using Avalonia.Media;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.Config;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Nikse.SubtitleEdit.Features.Video.HardsubExtractor;

public class HardsubSettingsDto
{
    public string VsfPath { get; set; } = string.Empty;
    public bool UseCuda { get; set; } = true;
    public bool AutoOpenOcr { get; set; } = true;
    public bool FilterBinarize { get; set; } = true;
    public int FilterThreshold { get; set; } = 135;
    public bool InvertBinarizeColors { get; set; } = false;
    public bool FilterBlankFrames { get; set; } = true;
    public double MinTextPixelRatio { get; set; } = 0.0015;
    public bool DeduplicateFrames { get; set; } = true;
    public int ColorTolerance { get; set; } = 55;
    public bool UseColorFilter { get; set; } = false;
    public List<RegionSettingsDto> Regions { get; set; } = new();
}

public class RegionSettingsDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public string Actor { get; set; } = string.Empty;
    public double TopPercent { get; set; }
    public double BottomPercent { get; set; }
    public double LeftPercent { get; set; }
    public double RightPercent { get; set; }
    public string TextColorHex { get; set; } = "#FFFFFF";
}

public static class HardsubExtractorSettings
{
    private static string GetSettingsPath()
    {
        var dataDir = Configuration.DataDirectory;
        if (string.IsNullOrEmpty(dataDir) || !Directory.Exists(dataDir))
        {
            dataDir = AppDomain.CurrentDomain.BaseDirectory;
        }
        return Path.Combine(dataDir, "hardsub_extractor_settings.json");
    }

    public static HardsubSettingsDto Load()
    {
        try
        {
            var path = GetSettingsPath();
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var dto = JsonSerializer.Deserialize<HardsubSettingsDto>(json);
                if (dto != null)
                {
                    return dto;
                }
            }
        }
        catch (Exception ex)
        {
            Se.LogError(ex, "Failed to load HardsubExtractor settings");
        }
        return new HardsubSettingsDto();
    }

    public static void Save(HardsubSettingsDto dto)
    {
        try
        {
            var path = GetSettingsPath();
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var tempPath = path + ".tmp";
            var json = JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, path, overwrite: true);
        }
        catch (Exception ex)
        {
            Se.LogError(ex, "Failed to save HardsubExtractor settings");
        }
    }
}

