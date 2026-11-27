namespace LedSlicer.Application;

public sealed record HardwareLoadSample(DateTimeOffset Time, double? Cpu, double? Gpu, string GpuDescription);
public interface IHardwareLoadService
{
    IAsyncEnumerable<HardwareLoadSample> WatchAsync(CancellationToken cancellationToken = default);
}
