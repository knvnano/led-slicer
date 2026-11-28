using System.Reflection;
using System.Runtime.InteropServices;

namespace LedSlicer.Infrastructure.Mpv;

internal static class MpvNative
{
    private const string Library = "ledslicer-mpv";
    static MpvNative() => NativeLibrary.SetDllImportResolver(typeof(MpvNative).Assembly, Resolve);
    private static nint Resolve(string name, Assembly assembly, DllImportSearchPath? search)
    {
        if (name != Library) return 0;
        var names = OperatingSystem.IsWindows() ? new[] { "libmpv-2.dll" } : OperatingSystem.IsMacOS() ? ["libmpv.2.dylib", "libmpv.dylib"] : ["libmpv.so.2", "libmpv.so"];
        foreach (var file in names)
        {
            if (NativeLibrary.TryLoad(Path.Combine(AppContext.BaseDirectory, "tools", file), out var handle) || NativeLibrary.TryLoad(file, out handle)) return handle;
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (NativeLibrary.TryLoad(Path.Combine(directory.FullName, "tools", "mpv", "runtime", file), out handle)) return handle;
                directory = directory.Parent;
            }
        }
        throw new DllNotFoundException("Для предпросмотра нужен libmpv. Скачайте библиотеку с https://mpv.io/installation/ и положите libmpv-2.dll в папку tools рядом с приложением. FFmpeg используется отдельно для экспорта.");
    }
    [StructLayout(LayoutKind.Sequential)] internal struct Param(int type, nint data) { public int Type = type; public nint Data = data; }
    [StructLayout(LayoutKind.Sequential)] internal struct Event { public int Id; public int Error; public ulong Reply; public nint Data; }
    [StructLayout(LayoutKind.Sequential)] internal struct GlInit(nint getProc) { public nint GetProc = getProc; public nint Context; }
    [StructLayout(LayoutKind.Sequential)] internal struct Fbo(int id, int width, int height) { public int Id = id; public int Width = width; public int Height = height; public int Format = 0; }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate nint GetProc(nint context, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint mpv_create();
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int mpv_initialize(nint handle);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void mpv_terminate_destroy(nint handle);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int mpv_set_option_string(nint handle, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int mpv_set_property_string(nint handle, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint mpv_get_property_string(nint handle, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void mpv_free(nint pointer);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int mpv_command_async(nint handle, ulong reply, nint args);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint mpv_wait_event(nint handle, double timeout);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int mpv_render_context_create(out nint context, nint handle, Param[] parameters);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern ulong mpv_render_context_update(nint context);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int mpv_render_context_render(nint context, Param[] parameters);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void mpv_render_context_free(nint context);
    internal static void Check(int error) { if (error < 0) throw new InvalidOperationException($"Ошибка libmpv ({error})."); }
    internal static string? Get(nint handle, string name)
    {
        var ptr = mpv_get_property_string(handle, name);
        try { return Marshal.PtrToStringUTF8(ptr); } finally { if (ptr != 0) mpv_free(ptr); }
    }
    internal static void Command(nint handle, params string[] values)
    {
        var strings = values.Select(Marshal.StringToCoTaskMemUTF8).ToArray();
        var array = Marshal.AllocHGlobal((strings.Length + 1) * nint.Size);
        try
        {
            for (var i = 0; i < strings.Length; i++) Marshal.WriteIntPtr(array, i * nint.Size, strings[i]);
            Marshal.WriteIntPtr(array, strings.Length * nint.Size, 0);
            Check(mpv_command_async(handle, 0, array));
        }
        finally { foreach (var ptr in strings) Marshal.FreeCoTaskMem(ptr); Marshal.FreeHGlobal(array); }
    }
}
