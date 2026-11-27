namespace LedSlicer.Application;

public sealed class MediaToolUnavailableException(string executable, Exception innerException)
    : InvalidOperationException($"Не удалось запустить {Path.GetFileName(executable)}. Откройте настройки и выберите FFmpeg и ffprobe.", innerException);
