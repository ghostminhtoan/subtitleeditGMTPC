using Nikse.SubtitleEdit.Logic.Config;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Features.Video.SubtitleVideoCreator;

public class SubtitleVideoResolutionPreset
{
    public string Name { get; set; } = string.Empty;
    public int Width { get; set; }
    public int Height { get; set; }
    public string AspectRatio { get; set; } = string.Empty;
    public bool IsCustom { get; set; }

    public override string ToString() => Name;

    public static List<SubtitleVideoResolutionPreset> List()
    {
        var l = Se.Language.Video.SubtitleVideoCreator;
        return
        [
            new SubtitleVideoResolutionPreset
            {
                Name = "16:9 Landscape - Full HD (1920x1080) [YouTube, TV]",
                Width = 1920,
                Height = 1080,
                AspectRatio = "16:9",
                IsCustom = false,
            },
            new SubtitleVideoResolutionPreset
            {
                Name = "16:9 Landscape - HD (1280x720)",
                Width = 1280,
                Height = 720,
                AspectRatio = "16:9",
                IsCustom = false,
            },
            new SubtitleVideoResolutionPreset
            {
                Name = "16:9 Landscape - 4K Ultra HD (3840x2160)",
                Width = 3840,
                Height = 2160,
                AspectRatio = "16:9",
                IsCustom = false,
            },
            new SubtitleVideoResolutionPreset
            {
                Name = "9:16 Portrait - Full HD (1080x1920) [TikTok, Shorts, Reels]",
                Width = 1080,
                Height = 1920,
                AspectRatio = "9:16",
                IsCustom = false,
            },
            new SubtitleVideoResolutionPreset
            {
                Name = "9:16 Portrait - HD (720x1280) [TikTok, Shorts]",
                Width = 720,
                Height = 1280,
                AspectRatio = "9:16",
                IsCustom = false,
            },
            new SubtitleVideoResolutionPreset
            {
                Name = "1:1 Square (1080x1080) [Instagram, Facebook]",
                Width = 1080,
                Height = 1080,
                AspectRatio = "1:1",
                IsCustom = false,
            },
            new SubtitleVideoResolutionPreset
            {
                Name = "4:5 Portrait (1080x1350) [Instagram, Facebook]",
                Width = 1080,
                Height = 1350,
                AspectRatio = "4:5",
                IsCustom = false,
            },
            new SubtitleVideoResolutionPreset
            {
                Name = l.CustomResolution,
                Width = 1920,
                Height = 1080,
                AspectRatio = "Custom",
                IsCustom = true,
            },
        ];
    }
}
