using SkiaSharp;

namespace CastIronAndCursive.Recipes;

internal static class PhotoPreview
{
    internal const int MaxBytes = 12 * 1024 * 1024;
    private const int MaxSide = 12000;
    private const int MaxPixels = 50_000_000;
    private const int PreviewSide = 1600;

    internal static SKData? Create(byte[] bytes, string contentType)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null) return null;
        var type = codec.EncodedFormat switch
        {
            SKEncodedImageFormat.Jpeg => "image/jpeg",
            SKEncodedImageFormat.Png => "image/png",
            SKEncodedImageFormat.Webp => "image/webp",
            _ => null
        };
        var (width, height) = (codec.Info.Width, codec.Info.Height);
        if (type != contentType || width is <= 0 or > MaxSide || height is <= 0 or > MaxSide ||
            width * height > MaxPixels || codec.FrameCount > 1) return null;

        var ratio = Math.Min(1f, (float)PreviewSide / Math.Max(width, height));
        var size = codec.GetScaledDimensions(ratio);
        using var bitmap = new SKBitmap(new SKImageInfo(size.Width, size.Height));
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success) return null;

        var w = Math.Max(1, (int)Math.Round(width * ratio));
        var h = Math.Max(1, (int)Math.Round(height * ratio));
        var origin = codec.EncodedOrigin;
        var rotated = origin >= SKEncodedOrigin.LeftTop;
        using var surface = SKSurface.Create(new SKImageInfo(rotated ? h : w, rotated ? w : h));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);
        canvas.Translate((rotated ? h : w) / 2f, (rotated ? w : h) / 2f);
        canvas.RotateDegrees(origin switch
        {
            SKEncodedOrigin.BottomLeft or SKEncodedOrigin.BottomRight => 180,
            SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom => 90,
            SKEncodedOrigin.LeftTop or SKEncodedOrigin.LeftBottom => -90,
            _ => 0
        });
        if (origin is SKEncodedOrigin.TopRight or SKEncodedOrigin.BottomLeft or
            SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightBottom)
            canvas.Scale(-1, 1);
        using var image = SKImage.FromBitmap(bitmap);
        canvas.DrawImage(image, SKRect.Create(-w / 2f, -h / 2f, w, h), new SKSamplingOptions(SKFilterMode.Linear));
        using var preview = surface.Snapshot();
        return preview.Encode(SKEncodedImageFormat.Jpeg, 86);
    }
}
