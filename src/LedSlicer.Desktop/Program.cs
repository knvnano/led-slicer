using Avalonia;
using LedSlicer.Infrastructure;
using LedSlicer.Infrastructure.FFmpeg;

namespace LedSlicer.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--check-tools"))
        {
            try
            {
                var settings = new SettingsService();
                var info = new MediaService(settings, new ProcessRunner()).CheckToolsAsync().GetAwaiter().GetResult();
                Console.WriteLine(info.FfmpegVersion); Console.WriteLine(info.FfprobeVersion); return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
        }
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
