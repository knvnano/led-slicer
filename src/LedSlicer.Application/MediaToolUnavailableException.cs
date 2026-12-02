namespace LedSlicer.Application;

public sealed class MediaToolUnavailableException(string executable, Exception innerException)
    : InvalidOperationException(L.F("Text0001", Path.GetFileName(executable)), innerException);
