using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using LedSlicer.Application;

namespace LedSlicer.Infrastructure;

public sealed class HardwareLoadService : IHardwareLoadService
{
    public async IAsyncEnumerable<HardwareLoadSample> WatchAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var reader = await Task.Run(() => new LoadReader(), cancellationToken).ConfigureAwait(false);
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return await Task.Run(reader.Read, cancellationToken).ConfigureAwait(false);
            await Task.Delay(1000, cancellationToken).ConfigureAwait(false);
        }
    }
    public static double? CpuPercent(ulong previousTotal, ulong previousIdle, ulong total, ulong idle)
    {
        if (total <= previousTotal || idle < previousIdle) return null;
        return Math.Clamp(100d * (1 - (double)(idle - previousIdle) / (total - previousTotal)), 0, 100);
    }
    public static double? GpuPercent(IEnumerable<(string Name, double Value)> counters)
    {
        var engines = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in counters)
        {
            if (!double.IsFinite(value) || value < 0) continue;
            var index = name.IndexOf("_luid_", StringComparison.OrdinalIgnoreCase);
            var engine = index >= 0 ? name[index..] : name;
            engines[engine] = engines.GetValueOrDefault(engine) + value;
        }
        return engines.Count == 0 ? null : Math.Clamp(engines.Values.Max(), 0, 100);
    }
    private sealed class LoadReader : IDisposable
    {
        private (ulong Total, ulong Idle)? _previous;
        private IntPtr _query, _gpu;
        public LoadReader()
        {
            if (!OperatingSystem.IsWindows()) return;
            if (Native.PdhOpenQueryW(null, IntPtr.Zero, out _query) == 0 &&
                Native.PdhAddEnglishCounterW(_query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out _gpu) != 0) _gpu = IntPtr.Zero;
        }
        public HardwareLoadSample Read()
        {
            double? cpu = null, gpu = null;
            try
            {
                var current = ReadCpu();
                if (current is { } ticks && _previous is { } previous) cpu = CpuPercent(previous.Total, previous.Idle, ticks.Total, ticks.Idle);
                _previous = current;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or OverflowException) { }
            if (OperatingSystem.IsWindows() && _query != IntPtr.Zero && _gpu != IntPtr.Zero) gpu = ReadGpu();
            return new(DateTimeOffset.Now, cpu, gpu, gpu.HasValue ? "Самый загруженный движок GPU" : "Нет данных GPU: счётчики недоступны");
        }
        private static (ulong Total, ulong Idle)? ReadCpu()
        {
            if (OperatingSystem.IsWindows())
            {
                if (!Native.GetSystemTimes(out var idle, out var kernel, out var user)) return null;
                return (kernel + user, idle);
            }
            if (OperatingSystem.IsLinux())
            {
                var parts = File.ReadLines("/proc/stat").First().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                var values = parts.Skip(1).Take(8).Select(ulong.Parse).ToArray();
                return values.Length >= 5 ? (values.Aggregate(0UL, (sum, value) => sum + value), values[3] + values[4]) : null;
            }
            if (OperatingSystem.IsMacOS())
            {
                var host = Native.mach_host_self(); uint count = 4;
                try
                {
                    if (Native.host_statistics(host, 3, out var ticks, ref count) != 0) return null;
                    return ((ulong)ticks.User + ticks.System + ticks.Idle + ticks.Nice, ticks.Idle);
                }
                finally { Native.mach_port_deallocate(Native.mach_task_self(), host); }
            }
            return null;
        }
        private double? ReadGpu()
        {
            if (Native.PdhCollectQueryData(_query) != 0) return null;
            uint size = 0;
            if (Native.PdhGetFormattedCounterArrayW(_gpu, 0x200, ref size, out _, IntPtr.Zero) != 0x800007D2 || size == 0 || size > 16_000_000) return null;
            var buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                if (Native.PdhGetFormattedCounterArrayW(_gpu, 0x200, ref size, out var count, buffer) != 0) return null;
                var stride = Marshal.SizeOf<CounterItem>(); var values = new List<(string, double)>();
                for (var i = 0; i < count && (long)(i + 1) * stride <= size; i++)
                {
                    var item = Marshal.PtrToStructure<CounterItem>(buffer + i * stride);
                    if (item.Value.Status <= 1 && Marshal.PtrToStringUni(item.Name) is { } name) values.Add((name, item.Value.Number));
                }
                return GpuPercent(values);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        public void Dispose() { if (_query != IntPtr.Zero) { Native.PdhCloseQuery(_query); _query = IntPtr.Zero; } }
    }
    [StructLayout(LayoutKind.Sequential)] private struct CounterValue { public uint Status; public double Number; }
    [StructLayout(LayoutKind.Sequential)] private struct CounterItem { public IntPtr Name; public CounterValue Value; }
    [StructLayout(LayoutKind.Sequential)] private struct CpuTicks { public uint User, System, Idle, Nice; }
    private static class Native
    {
        [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] public static extern uint PdhOpenQueryW(string? source, IntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] public static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")] public static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] public static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint size, out uint count, IntPtr buffer);
        [DllImport("pdh.dll")] public static extern uint PdhCloseQuery(IntPtr query);
        [DllImport("/usr/lib/libSystem.B.dylib")] public static extern uint mach_host_self();
        [DllImport("/usr/lib/libSystem.B.dylib")] public static extern uint mach_task_self();
        [DllImport("/usr/lib/libSystem.B.dylib")] public static extern int host_statistics(uint host, int flavor, out CpuTicks info, ref uint count);
        [DllImport("/usr/lib/libSystem.B.dylib")] public static extern int mach_port_deallocate(uint task, uint name);
    }
}
