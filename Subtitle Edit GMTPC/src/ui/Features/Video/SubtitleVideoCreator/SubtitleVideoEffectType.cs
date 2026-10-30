using Nikse.SubtitleEdit.Logic.Config;
using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Features.Video.SubtitleVideoCreator;

public enum SubtitleVideoEffectType
{
    None,
    KenBurnsZoomIn,
    KenBurnsZoomOut,
    KenBurnsPanLeft,
    KenBurnsPanRight,
    BlurredBackground,
    Vignette,
    Grayscale,
    VintageWarm,
}

public class SubtitleVideoEffectItem
{
    public SubtitleVideoEffectType Type { get; set; }
    public string Name { get; set; } = string.Empty;

    public override string ToString() => Name;

    public static List<SubtitleVideoEffectItem> List()
    {
        var l = Se.Language.Video.SubtitleVideoCreator;
        return
        [
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.None,
                Name = l.EffectNone,
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.KenBurnsZoomIn,
                Name = l.EffectZoomIn,
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.KenBurnsZoomOut,
                Name = l.EffectZoomOut,
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.KenBurnsPanLeft,
                Name = l.EffectPanLeft,
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.KenBurnsPanRight,
                Name = l.EffectPanRight,
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.BlurredBackground,
                Name = l.EffectBlurredBackground,
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.Vignette,
                Name = l.EffectVignette,
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.Grayscale,
                Name = l.EffectGrayscale,
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.VintageWarm,
                Name = l.EffectVintageWarm,
            },
        ];
    }

    public static string BuildFfmpegFilter(SubtitleVideoEffectType type, int width, int height, double durationSeconds, int fps)
    {
        var totalFrames = Math.Max(1, (int)Math.Round(durationSeconds * fps));

        return type switch
        {
            SubtitleVideoEffectType.KenBurnsZoomIn =>
                $"scale={width * 2}:{height * 2},zoompan=z='min(zoom+0.0015,1.25)':d={totalFrames}:x='iw/2-(iw/zoom/2)':y='ih/2-(ih/zoom/2)':s={width}x{height}:fps={fps},setsar=1",

            SubtitleVideoEffectType.KenBurnsZoomOut =>
                $"scale={width * 2}:{height * 2},zoompan=z='if(lte(zoom,1.0),1.25,max(1.001,zoom-0.0015))':d={totalFrames}:x='iw/2-(iw/zoom/2)':y='ih/2-(ih/zoom/2)':s={width}x{height}:fps={fps},setsar=1",

            SubtitleVideoEffectType.KenBurnsPanLeft =>
                $"scale={width * 2}:{height * 2},zoompan=z='1.15':d={totalFrames}:x='if(lte(on,1),(iw-iw/zoom)/2,max(0,x-1))':y='(ih-ih/zoom)/2':s={width}x{height}:fps={fps},setsar=1",

            SubtitleVideoEffectType.KenBurnsPanRight =>
                $"scale={width * 2}:{height * 2},zoompan=z='1.15':d={totalFrames}:x='if(lte(on,1),(iw-iw/zoom)/2,min(iw-iw/zoom,x+1))':y='(ih-ih/zoom)/2':s={width}x{height}:fps={fps},setsar=1",

            SubtitleVideoEffectType.BlurredBackground =>
                $"split[bg][fg];[bg]scale={width}:{height}:force_original_aspect_ratio=increase,crop={width}:{height},boxblur=20:5[bgblur];[fg]scale={width}:{height}:force_original_aspect_ratio=decrease[fgscaled];[bgblur][fgscaled]overlay=(W-w)/2:(H-h)/2,setsar=1",

            SubtitleVideoEffectType.Vignette =>
                $"scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2,vignette=PI/5,setsar=1",

            SubtitleVideoEffectType.Grayscale =>
                $"scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2,hue=s=0,setsar=1",

            SubtitleVideoEffectType.VintageWarm =>
                $"scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2,colorbalance=rs=0.15:gs=0.05:bs=-0.15,setsar=1",

            _ =>
                $"scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2,setsar=1",
        };
    }
}
