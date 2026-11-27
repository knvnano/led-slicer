using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using LedSlicer.Application;
using LedSlicer.Desktop;
using LedSlicer.Desktop.Controls;
using LedSlicer.Domain;
using LedSlicer.Infrastructure;
using LedSlicer.Infrastructure.FFmpeg;

namespace LedSlicer.UiSmoke;

internal static class Program
{
    [STAThread] public static int Main(string[] args)
    {
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
        using var stop = new CancellationTokenSource(); var result = 0;
        Dispatcher.UIThread.Post(async () =>
        {
            try { await RunAsync(args); Console.WriteLine("UI smoke checks passed."); }
            catch (Exception ex) { Console.Error.WriteLine(ex); result = 1; }
            finally { stop.Cancel(); }
        });
        Dispatcher.UIThread.MainLoop(stop.Token); return result;
    }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static async Task RunAsync(string[] args)
    {
        var output = Path.GetFullPath(args.ElementAtOrDefault(0) ?? "artifacts/ui"); Directory.CreateDirectory(output);
        var settings = new SettingsService(Path.Combine(output, "settings.json"));
        await settings.SaveAsync(new(Environment.GetEnvironmentVariable("LEDSLICER_FFMPEG") ?? "ffmpeg", Environment.GetEnvironmentVariable("LEDSLICER_FFPROBE") ?? "ffprobe"));
        using var log = new LogFeed(Path.Combine(output, "logs"));
        var runner = new ProcessRunner(log); var media = new MediaService(settings, runner); var session = new ProjectSession();
        using var vm = new MainWindowViewModel(session, media, media, new JsonProjectStore(), settings, new ExportService(settings, runner, new CompositionService()), log);
        var window = new MainWindow(vm); window.Show(); Dispatcher.UIThread.RunJobs();
        using (var image = window.CaptureRenderedFrame()) { Require(image is not null, "Main window did not render."); image!.Save(Path.Combine(output, "empty-editor.png"), PngBitmapEncoderOptions.Default); }
        var sourcePath = args.ElementAtOrDefault(1);
        if (sourcePath is not null)
        {
            await vm.ImportAsync(sourcePath); vm.LedPresetCommand.Execute(null); Dispatcher.UIThread.RunJobs();
            using var image = window.CaptureRenderedFrame(); image!.Save(Path.Combine(output, "led-editor.png"), PngBitmapEncoderOptions.Default);
            await vm.ExportAsync(Path.Combine(output, "original-led-output.png"));
            Require(File.Exists(Path.Combine(output, "original-led-output.png")), vm.ExportStatus);
        }
        var navigation = window.FindControl<TabControl>("Navigation")!;
        for (var index = 1; index < 5; index++)
        {
            navigation.SelectedIndex = index; Dispatcher.UIThread.RunJobs();
            using var image = window.CaptureRenderedFrame(); Require(image is not null, "Tab did not render.");
            image!.Save(Path.Combine(output, $"tab-{index}.png"), PngBitmapEncoderOptions.Default);
        }
        session.MarkSaved(); window.Close(); TestCanvasGestures();
    }
    private static void TestCanvasGestures()
    {
        var slice = Slice.Create("A", new(10, 10, 20, 20), 10, 10);
        var project = new SlicerProject { Source = new("test.png", 100, 100), CanvasWidth = 100, CanvasHeight = 100, Slices = [slice] };
        var canvas = new SliceCanvas { Project = project, SelectedId = slice.Id };
        var window = new Window { Width = 400, Height = 400, Content = canvas }; window.Show(); Dispatcher.UIThread.RunJobs();
        Slice? edited = null; canvas.SliceEdited += x => edited = x;
        canvas.SliceSelected += x => canvas.SelectedId = x;
        window.MouseDown(new(74, 74), MouseButton.Left);
        window.MouseMove(new(110, 110), RawInputModifiers.LeftMouseButton);
        window.MouseUp(new(110, 110), MouseButton.Left);
        Require(edited?.Source.X == 20 && edited.Source.Y == 20, "Source drag did not preserve pixel coordinates.");
        Require(edited!.Source.Width == 20 && edited.Destination.Width == 20, "Drag unexpectedly scaled slice.");
        canvas.Project = project with { Slices = [slice with { Locked = true }] }; edited = null;
        window.MouseDown(new(74, 74), MouseButton.Left); window.MouseMove(new(110, 110), RawInputModifiers.LeftMouseButton); window.MouseUp(new(110, 110), MouseButton.Left);
        Require(edited is null, "Locked slice moved."); window.Close();
    }
}

