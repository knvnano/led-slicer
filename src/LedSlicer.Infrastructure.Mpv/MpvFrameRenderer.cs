using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using LedSlicer.Application;

namespace LedSlicer.Infrastructure.Mpv;

// Render API threading rule: this thread never calls blocking mpv client APIs.
internal sealed class MpvFrameRenderer : IDisposable
{
    private readonly Thread _thread;
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _stop;
    private ExceptionDispatchInfo? _failure;
    private double _position;
    public MpvFrameRenderer(nint handle, long generation, int width, int height, Func<PlaybackVisual, Task> deliver, ILogFeed log)
    {
        _thread = new Thread(() => Run(handle, generation, width, height, deliver, log)) { IsBackground = true, Name = "Led Slicer mpv OpenGL" };
        _thread.Start();
        _ready.Task.GetAwaiter().GetResult();
    }
    public void SetPosition(double value) => Volatile.Write(ref _position, value);
    public void ThrowIfFailed() => Volatile.Read(ref _failure)?.Throw();
    private unsafe void Run(nint handle, long generation, int width, int height, Func<PlaybackVisual, Task> deliver, ILogFeed log)
    {
        nint render = 0;
        try
        {
            using var surface = new WindowsGlSurface(width, height);
            MpvNative.GetProc getProc = (_, name) => { try { return surface.GetProc(name); } catch { return 0; } };
            try
            {
                var api = Marshal.StringToCoTaskMemUTF8("opengl");
                var init = new MpvNative.GlInit(Marshal.GetFunctionPointerForDelegate(getProc));
                try { MpvNative.Check(MpvNative.mpv_render_context_create(out render, handle, [new(1, api), new(2, (nint)(&init)), new(0, 0)])); }
                finally { Marshal.FreeCoTaskMem(api); }
                _ready.TrySetResult();
                var fbo = new MpvNative.Fbo(surface.Framebuffer, width, height);
                // glReadPixels returns framebuffer rows in the order expected by
                // this offscreen mpv target. An extra FLIP_Y inverts the image.
                int flip = 0, noWait = 0;
                var lastFrame = Stopwatch.StartNew();
                Task delivery = Task.CompletedTask; bool pending = false;
                while (!_stop)
                {
                    pending |= (MpvNative.mpv_render_context_update(render) & 1) != 0;
                    if (pending && delivery.IsCompleted && lastFrame.ElapsedMilliseconds >= 33)
                    {
                        MpvNative.Check(MpvNative.mpv_render_context_render(render, [new(3, (nint)(&fbo)), new(4, (nint)(&flip)), new(12, (nint)(&noWait)), new(0, 0)]));
                        if (delivery.IsFaulted) log.Write("ERROR", "Не удалось показать кадр libmpv.", delivery.Exception);
                        var position = Volatile.Read(ref _position);
                        delivery = deliver(new(generation, position, new(width, height, position, surface.Read())));
                        pending = false; lastFrame.Restart();
                    }
                    Thread.Sleep(4);
                }
            }
            finally
            {
                if (render != 0) MpvNative.mpv_render_context_free(render);
                GC.KeepAlive(getProc);
            }
        }
        catch (Exception ex) { Volatile.Write(ref _failure, ExceptionDispatchInfo.Capture(ex)); _ready.TrySetException(ex); }
    }
    public void Dispose() { _stop = true; _thread.Join(); }
}
