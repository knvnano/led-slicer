using LedSlicer.Application;
using log4net;
using log4net.Appender;
using log4net.Config;
using log4net.Core;
using log4net.Layout;

namespace LedSlicer.Infrastructure;

public sealed class LogFeed : ILogFeed, IDisposable
{
    private readonly Queue<LogEntry> _entries = new();
    private readonly object _gate = new();
    private readonly string _repository = "LedSlicer-" + Guid.NewGuid().ToString("N");
    private readonly ILog _log;
    public IReadOnlyList<LogEntry> Entries { get { lock (_gate) return _entries.ToArray(); } }
    public event Action<LogEntry>? Added;
    public LogFeed(string? directory = null)
    {
        directory ??= Path.Combine(SettingsService.DataDirectory, "logs"); Directory.CreateDirectory(directory);
        var layout = new PatternLayout("%date %-5level %message%newline%exception"); layout.ActivateOptions();
        var file = new RollingFileAppender { File = Path.Combine(directory, "ledslicer.log"), AppendToFile = true,
            RollingStyle = RollingFileAppender.RollingMode.Size, MaximumFileSize = "5MB", MaxSizeRollBackups = 5,
            StaticLogFileName = true, Layout = layout, LockingModel = new FileAppender.InterProcessLock() };
        file.ActivateOptions();
        var feed = new FeedAppender(this); feed.ActivateOptions();
        var repository = LogManager.CreateRepository(_repository); repository.Threshold = Level.Debug;
        BasicConfigurator.Configure(repository, file, feed);
        _log = LogManager.GetLogger(_repository, "LedSlicer");
        Write("INFO", L.T("Text0129"));
    }
    public void Write(string level, string message, Exception? exception = null)
    {
        switch (level.ToUpperInvariant())
        {
            case "DEBUG": _log.Debug(message, exception); break;
            case "WARN": _log.Warn(message, exception); break;
            case "ERROR": _log.Error(message, exception); break;
            default: _log.Info(message, exception); break;
        }
    }
    private void Add(LoggingEvent entry)
    {
        var message = entry.RenderedMessage + (entry.ExceptionObject is { } ex ? "\n" + ex : "");
        if (message.Length > 16384) message = message[..16384] + "…";
        var item = new LogEntry(DateTimeOffset.Now, entry.Level?.Name ?? "INFO", message);
        lock (_gate) { _entries.Enqueue(item); while (_entries.Count > 1000) _entries.Dequeue(); }
        Added?.Invoke(item);
    }
    public void Dispose() => LogManager.ShutdownRepository(_repository);
    private sealed class FeedAppender(LogFeed owner) : AppenderSkeleton
    {
        protected override void Append(LoggingEvent loggingEvent) => owner.Add(loggingEvent);
    }
}
