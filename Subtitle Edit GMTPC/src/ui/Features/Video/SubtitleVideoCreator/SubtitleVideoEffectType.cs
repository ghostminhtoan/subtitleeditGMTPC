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
    public string Description { get; set; } = string.Empty;

    public override string ToString() => Name;

    public static List<SubtitleVideoEffectItem> List()
    {
        return
        [
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.None,
                Name = "Giữ nguyên (None / Fit)",
                Description = "Hiển thị ảnh tĩnh chuẩn kích thước, tự động căn giữa khung hình"
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.KenBurnsZoomIn,
                Name = "Ken Burns: Phóng to (Zoom In)",
                Description = "Phóng to nhẹ nhàng từ từ 1.0x -> 1.25x vào tâm ảnh theo nhịp câu thoại"
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.KenBurnsZoomOut,
                Name = "Ken Burns: Thu nhỏ (Zoom Out)",
                Description = "Thu nhỏ nhẹ nhàng từ 1.25x về 1.0x tạo chiều sâu không gian"
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.KenBurnsPanLeft,
                Name = "Ken Burns: Trượt Trái sang Phải",
                Description = "Góc nhìn trượt ngang từ từ từ trái sang phải"
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.KenBurnsPanRight,
                Name = "Ken Burns: Trượt Phải sang Trái",
                Description = "Góc nhìn trượt ngang từ từ từ phải sang trái"
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.BlurredBackground,
                Name = "Mờ nền (Blurred Background 9:16 / 16:9)",
                Description = "Ảnh phóng to làm mờ phía sau, ảnh gốc sắc nét ở giữa (chuẩn TikTok/Shorts)"
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.Vignette,
                Name = "Làm tối 4 góc (Vignette)",
                Description = "Làm tối nhẹ 4 góc ảnh nghệ thuật, tạo tương phản làm nổi bật chữ phụ đề"
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.Grayscale,
                Name = "Đen trắng điện ảnh (Black & White)",
                Description = "Chuyển ảnh sang tông trắng đen cổ điển, phóng sự lịch sử"
            },
            new SubtitleVideoEffectItem
            {
                Type = SubtitleVideoEffectType.VintageWarm,
                Name = "Tông ấm hoài niệm (Vintage Warm)",
                Description = "Màu ấm phim cổ điển, tăng sắc vàng cam lãng mạn"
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
