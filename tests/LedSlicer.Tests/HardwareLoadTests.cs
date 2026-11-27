using LedSlicer.Infrastructure;
using Xunit;

namespace LedSlicer.Tests;

public class HardwareLoadTests
{
    [Fact] public void CpuUsesBusyFractionAndRejectsResetCounters()
    {
        Assert.Equal(50d, HardwareLoadService.CpuPercent(100, 20, 200, 70));
        Assert.Equal(0d, HardwareLoadService.CpuPercent(100, 20, 200, 120));
        Assert.Equal(100d, HardwareLoadService.CpuPercent(100, 20, 200, 20));
        Assert.Null(HardwareLoadService.CpuPercent(100, 20, 100, 20));
        Assert.Null(HardwareLoadService.CpuPercent(100, 20, 50, 10));
    }
    [Fact] public void GpuCombinesProcessesPerEngineInsteadOfAddingIndependentEngines()
    {
        var counters = new[] { ("pid_1_luid_A_phys_0_eng_0_engtype_3D", 30d),
            ("pid_2_luid_A_phys_0_eng_0_engtype_3D", 25d), ("pid_1_luid_A_phys_0_eng_1_engtype_Copy", 40d) };
        Assert.Equal(55d, HardwareLoadService.GpuPercent(counters));
        Assert.Null(HardwareLoadService.GpuPercent([]));
        Assert.Null(HardwareLoadService.GpuPercent([("invalid", double.NaN)]));
        Assert.Equal(100d, HardwareLoadService.GpuPercent([("same", 75), ("same", 75)]));
    }
    [Fact] public async Task NativeSamplerProducesBoundedValuesAndStopsOnCancellation()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var samples = new List<LedSlicer.Application.HardwareLoadSample>();
        await foreach (var sample in new HardwareLoadService().WatchAsync(cancellation.Token))
        {
            if (sample.Cpu is { } cpu) Assert.InRange(cpu, 0, 100);
            if (sample.Gpu is { } gpu) Assert.InRange(gpu, 0, 100);
            samples.Add(sample); if (samples.Count == 2) break;
        }
        Assert.Equal(2, samples.Count);
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux()) Assert.NotNull(samples[^1].Cpu);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => { await foreach (var _ in new HardwareLoadService().WatchAsync(cancellation.Token)) { } });
    }
}
