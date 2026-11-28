using System.Runtime.InteropServices;

namespace LedSlicer.Infrastructure.Mpv;

// All calls and destruction belong to the single playback worker thread.
internal sealed class WindowsGlSurface : IDisposable
{
    private nint _window, _dc, _context;
    private uint _texture, _framebuffer;
    private readonly Dictionary<string, Delegate> _functions = [];
    private readonly nint _library = NativeLibrary.Load("opengl32.dll");
    public int Width { get; }
    public int Height { get; }
    public int Framebuffer => (int)_framebuffer;
    public WindowsGlSurface(int width, int height)
    {
        Width = width; Height = height;
        try
        {
            _window = CreateWindowExW(0, "STATIC", "Led Slicer offscreen preview", 0, 0, 0, 1, 1, 0, 0, 0, 0);
            _dc = GetDC(_window);
            var format = new PixelFormat { Size = (ushort)Marshal.SizeOf<PixelFormat>(), Version = 1, Flags = 0x24, ColorBits = 32, AlphaBits = 8 };
            if (_window == 0 || _dc == 0 || !SetPixelFormat(_dc, ChoosePixelFormat(_dc, ref format), ref format)) throw new InvalidOperationException("Не удалось создать поверхность OpenGL для предпросмотра.");
            _context = wglCreateContext(_dc);
            if (_context == 0 || !wglMakeCurrent(_dc, _context)) throw new InvalidOperationException("Не удалось активировать OpenGL.");
            Fn<Gen>("glGenTextures")(1, out _texture);
            Fn<Bind>("glBindTexture")(0x0DE1, _texture);
            Fn<TexImage>("glTexImage2D")(0x0DE1, 0, 0x8058, width, height, 0, 0x80E1, 0x1401, 0);
            Fn<Gen>("glGenFramebuffers")(1, out _framebuffer);
            Fn<Bind>("glBindFramebuffer")(0x8D40, _framebuffer);
            Fn<Attach>("glFramebufferTexture2D")(0x8D40, 0x8CE0, 0x0DE1, _texture, 0);
            if (Fn<Status>("glCheckFramebufferStatus")(0x8D40) != 0x8CD5) throw new InvalidOperationException("Неполный буфер OpenGL.");
        }
        catch { Dispose(); throw; }
    }
    public nint GetProc(string name)
    {
        var ptr = wglGetProcAddress(name);
        return ptr == 0 || ptr == 1 || ptr == 2 || ptr == 3 || ptr == -1 ? NativeLibrary.GetExport(_library, name) : ptr;
    }
    private T Fn<T>(string name) where T : Delegate
    {
        if (!_functions.TryGetValue(name, out var fn)) _functions[name] = fn = Marshal.GetDelegateForFunctionPointer<T>(GetProc(name));
        return (T)fn;
    }
    public unsafe byte[] Read()
    {
        var pixels = new byte[checked(Width * Height * 4)];
        Fn<Bind>("glBindFramebuffer")(0x8D40, _framebuffer);
        fixed (byte* data = pixels) Fn<ReadPixels>("glReadPixels")(0, 0, Width, Height, 0x80E1, 0x1401, (nint)data);
        return pixels;
    }
    public void Dispose()
    {
        if (_context != 0)
        {
            if (_framebuffer != 0) Fn<Delete>("glDeleteFramebuffers")(1, ref _framebuffer);
            if (_texture != 0) Fn<Delete>("glDeleteTextures")(1, ref _texture);
            wglMakeCurrent(0, 0); wglDeleteContext(_context); _context = 0;
        }
        if (_dc != 0) { ReleaseDC(_window, _dc); _dc = 0; }
        if (_window != 0) { DestroyWindow(_window); _window = 0; }
        NativeLibrary.Free(_library);
    }
    [StructLayout(LayoutKind.Sequential)] private struct PixelFormat
    {
        public ushort Size, Version; public uint Flags;
        public byte PixelType, ColorBits, RedBits, RedShift, GreenBits, GreenShift, BlueBits, BlueShift, AlphaBits, AlphaShift, AccumBits, AccumRed, AccumGreen, AccumBlue, AccumAlpha, DepthBits, StencilBits, AuxBuffers, LayerType, Reserved;
        public uint LayerMask, VisibleMask, DamageMask;
    }
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void Gen(int count, out uint value);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void Delete(int count, ref uint value);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void Bind(uint target, uint value);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void TexImage(uint target, int level, int format, int width, int height, int border, uint pixelFormat, uint type, nint data);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void Attach(uint target, uint attachment, uint textureTarget, uint texture, int level);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint Status(uint target);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void ReadPixels(int x, int y, int width, int height, uint format, uint type, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowExW(uint exStyle, string className, string title, uint style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);
    [DllImport("gdi32.dll")] private static extern int ChoosePixelFormat(nint dc, ref PixelFormat format);
    [DllImport("gdi32.dll")] private static extern bool SetPixelFormat(nint dc, int index, ref PixelFormat format);
    [DllImport("opengl32.dll")] private static extern nint wglCreateContext(nint dc);
    [DllImport("opengl32.dll")] private static extern bool wglMakeCurrent(nint dc, nint context);
    [DllImport("opengl32.dll")] private static extern bool wglDeleteContext(nint context);
    [DllImport("opengl32.dll", CharSet = CharSet.Ansi)] private static extern nint wglGetProcAddress(string name);
}
