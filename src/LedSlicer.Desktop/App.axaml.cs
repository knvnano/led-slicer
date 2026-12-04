using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using LedSlicer.Application;
using LedSlicer.Infrastructure;
using LedSlicer.Infrastructure.FFmpeg;

namespace LedSlicer.Desktop;

public partial class App : Avalonia.Application
{
    internal static MainWindowViewModel ResolveViewModel() => ((App)Current!)._services!.GetRequiredService<MainWindowViewModel>();
    private ServiceProvider? _services;
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _services = new ServiceCollection()
                .AddSingleton<ProjectSession>().AddSingleton<IProjectStore, JsonProjectStore>()
                .AddSingleton<ISettingsService>(_ => new SettingsService())
                .AddSingleton<ILogFeed>(_ => new LogFeed())
                .AddSingleton<ProcessRunner>().AddSingleton<MediaService>()
                .AddSingleton<IMediaProbeService>(x => x.GetRequiredService<MediaService>())
                .AddSingleton<IPreviewService>(x => x.GetRequiredService<MediaService>())
                .AddSingleton<IPlaybackService, LedSlicer.Infrastructure.Mpv.MpvPlaybackService>()
                .AddSingleton<IHardwareLoadService, HardwareLoadService>()
                .AddSingleton<ICompositionService, CompositionService>().AddSingleton<IExportService, ExportService>()
                .AddSingleton<IBatchExportService, BatchExportService>()
                .AddSingleton<MainWindowViewModel>().AddSingleton<MainWindow>().BuildServiceProvider();
            desktop.MainWindow = _services.GetRequiredService<MainWindow>();
            desktop.Exit += (_, _) => _services.Dispose();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
