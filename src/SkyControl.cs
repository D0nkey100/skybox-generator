using Avalonia;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using Avalonia.Threading;

namespace SkyboxGenerator;

/// <summary>The look-around preview. Also runs off-screen jobs (export, self-test) on the same OpenGL context.</summary>
internal sealed class SkyControl : OpenGlControlBase
{
    public SkyPreset Preset { get; set; } = new();
    public double Yaw { get; set; }
    public double Pitch { get; set; }
    public double Fov { get; set; } = 70;
    /// <summary>Extra turn around the vertical axis for "Preview spin". Never used by export.</summary>
    public double Spin { get; set; }
    /// <summary>Clock for "Preview motion" (moving patterns). Never used by export.</summary>
    public double Time { get; set; }
    public string? InitError { get; private set; }
    public event Action? InitFailed;

    SkyRenderer? _renderer;
    readonly Queue<Action<SkyRenderer?>> _jobs = new();

    public void Redraw()
    {
        if (Dispatcher.UIThread.CheckAccess()) RequestNextFrameRendering();
        else Dispatcher.UIThread.Post(RequestNextFrameRendering);
    }

    /// <summary>Runs a job with the renderer while the OpenGL context is current.</summary>
    public Task<T> RunGl<T>(Func<SkyRenderer, T> job)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_jobs)
        {
            _jobs.Enqueue(r =>
            {
                try
                {
                    if (r == null) throw new InvalidOperationException(InitError ?? "OpenGL is not available.");
                    tcs.SetResult(job(r));
                }
                catch (Exception ex) { tcs.SetException(ex); }
            });
        }
        Redraw();
        return tcs.Task;
    }

    protected override void OnOpenGlInit(GlInterface gl)
    {
        try
        {
            var g = new GL(gl.GetProcAddress)
            {
                CacheFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SkyboxGenerator", "shaders"),
            };
            _renderer = new SkyRenderer(g, GlVersion.Type == GlProfileType.OpenGLES);
            InitError = null;
        }
        catch (Exception ex)
        {
            _renderer = null;
            InitError = ex.Message;
            Dispatcher.UIThread.Post(() => InitFailed?.Invoke());
        }
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        _renderer = null;
    }

    protected override void OnOpenGlRender(GlInterface gl, int fb)
    {
        while (true)
        {
            Action<SkyRenderer?>? job;
            lock (_jobs) { if (!_jobs.TryDequeue(out job)) break; }
            job(_renderer);
        }

        if (_renderer == null) return;
        double scale = VisualRoot?.RenderScaling ?? 1.0;
        int w = Math.Max(1, (int)Math.Round(Bounds.Width * scale));
        int h = Math.Max(1, (int)Math.Round(Bounds.Height * scale));
        Camera.Basis(Yaw + Spin, Pitch, out var f, out var r, out var u);
        _renderer.RenderView(Preset, f, r, u, Fov, new RenderTarget(fb, w, h), Time);
    }
}
