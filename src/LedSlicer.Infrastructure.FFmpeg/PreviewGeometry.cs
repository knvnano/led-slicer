namespace LedSlicer.Infrastructure.FFmpeg;

public static class PreviewGeometry
{
    public static (int Width, int Height) Fit(int width, int height, int maxWidth)
    {
        var factor = Math.Min(1, Math.Min((double)Math.Clamp(maxWidth, 320, 3840) / width, 2160d / height));
        return (Math.Max(1, (int)Math.Round(width * factor)), Math.Max(1, (int)Math.Round(height * factor)));
    }
}
