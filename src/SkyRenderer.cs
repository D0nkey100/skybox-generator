using System.Diagnostics;
using System.Numerics;
using System.Text.Json;

namespace SkyboxGenerator;

internal readonly record struct RenderTarget(int Fbo, int Width, int Height);

/// <summary>Draws a sky. The preview and the export both go through RenderView.</summary>
internal sealed unsafe class SkyRenderer
{
    readonly GL _gl;
    readonly int _progSky, _progStars, _progBodies;
    readonly int _vaoTri, _vaoStars, _vboCorner, _vboStars;
    readonly Dictionary<(int, string), int> _locs = new();
    int _starCount;
    string _starSig = "";
    int _fbo, _fboTex, _fboW, _fboH;

    public string RendererName => _gl.RendererName();

    public SkyRenderer(GL gl, bool es)
    {
        _gl = gl;
        string h = Shaders.Header(es);
        _progSky = gl.CompileProgram(h + Shaders.FullscreenVertex, h + Shaders.SkyFragment, "sky");
        _progStars = gl.CompileProgram(h + Shaders.StarVertex, h + Shaders.StarFragment, "stars");
        _progBodies = gl.CompileProgram(h + Shaders.FullscreenVertex, h + Shaders.BodiesFragment, "bodies");

        _vaoTri = gl.GenVertexArray();

        _vaoStars = gl.GenVertexArray();
        gl.BindVertexArray(_vaoStars);
        _vboCorner = gl.GenBuffer();
        gl.BindBuffer(GL.ARRAY_BUFFER, _vboCorner);
        float* corners = stackalloc float[] { -1, -1, 1, -1, -1, 1, 1, 1 };
        gl.BufferData(GL.ARRAY_BUFFER, 8 * sizeof(float), corners, GL.STATIC_DRAW);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 2, GL.FLOAT, false, 0, 0);
        _vboStars = gl.GenBuffer();
        gl.BindBuffer(GL.ARRAY_BUFFER, _vboStars);
        int stride = Stars.FloatsPerStar * sizeof(float);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 4, GL.FLOAT, false, stride, 0);
        gl.VertexAttribDivisor(1, 1);
        gl.EnableVertexAttribArray(2);
        gl.VertexAttribPointer(2, 3, GL.FLOAT, false, stride, 4 * sizeof(float));
        gl.VertexAttribDivisor(2, 1);
        gl.BindVertexArray(0);
        gl.BindBuffer(GL.ARRAY_BUFFER, 0);
    }

    // ------------------------------------------------------------------------------------------
    //  THE one render function. Preview: any fov and size. Export: 90 degrees into a square target.
    //  Pixel (s, t) in -1..1 looks along normalize(forward + s*tanH*right + t*tanV*up).
    // ------------------------------------------------------------------------------------------
    public void RenderView(SkyPreset p, Vector3 forward, Vector3 right, Vector3 up, double fovDeg, RenderTarget target)
    {
        var gl = _gl;
        EnsureStars(p);

        gl.BindFramebuffer(GL.FRAMEBUFFER, target.Fbo);
        gl.Viewport(0, 0, target.Width, target.Height);
        gl.Disable(GL.DEPTH_TEST);
        gl.Disable(GL.CULL_FACE);
        gl.Disable(GL.SCISSOR_TEST);
        gl.Disable(GL.BLEND);

        float tanV = (float)Math.Tan(fovDeg * Math.PI / 360);
        float tanH = tanV * target.Width / Math.Max(1, target.Height);
        float pix = 2 * tanV / Math.Max(1, target.Height);

        void Common(int prog)
        {
            gl.UseProgram(prog);
            U3(prog, "uF", forward);
            U3(prog, "uR", right);
            U3(prog, "uU", up);
            gl.Uniform2f(Loc(prog, "uTan"), tanH, tanV);
            gl.Uniform1f(Loc(prog, "uPix"), pix);
        }

        // 1. background + nebulae
        Common(_progSky);
        U4(_progSky, "uBgTop", Col.Parse(p.Background.Top), (float)p.Background.Sharpness);
        U4(_progSky, "uBgBottom", Col.Parse(p.Background.Bottom), p.Background.Enabled ? 1 : 0);
        SetNebulae(p);
        gl.BindVertexArray(_vaoTri);
        gl.DrawArrays(GL.TRIANGLES, 0, 3);

        // 2. stars (added on top)
        if (p.Stars.Enabled && _starCount > 0)
        {
            gl.Enable(GL.BLEND);
            gl.BlendFunc(GL.ONE, GL.ONE);
            Common(_progStars);
            gl.BindVertexArray(_vaoStars);
            gl.DrawArraysInstanced(GL.TRIANGLE_STRIP, 0, 4, _starCount);
        }

        // 3. sun, then planets (planets hide what is behind them)
        bool planets = p.Planets.Enabled && p.Planets.Bodies.Count > 0;
        if (p.Sun.Enabled || planets)
        {
            gl.Enable(GL.BLEND);
            gl.BlendFunc(GL.ONE, GL.ONE_MINUS_SRC_ALPHA);
            Common(_progBodies);
            SetBodies(p, planets);
            gl.BindVertexArray(_vaoTri);
            gl.DrawArrays(GL.TRIANGLES, 0, 3);
        }

        gl.Disable(GL.BLEND);
        gl.BindVertexArray(0);
        gl.UseProgram(0);
    }

    /// <summary>Renders into an off-screen image. Returns RGBA bytes, top row first, fully opaque.</summary>
    public byte[] RenderToPixels(SkyPreset p, Vector3 forward, Vector3 right, Vector3 up, double fovDeg, int width, int height)
    {
        var gl = _gl;
        EnsureFbo(width, height);
        RenderView(p, forward, right, up, fovDeg, new RenderTarget(_fbo, width, height));
        gl.BindFramebuffer(GL.FRAMEBUFFER, _fbo);
        var raw = new byte[width * height * 4];
        gl.PixelStorei(GL.PACK_ALIGNMENT, 1);
        fixed (byte* ptr = raw) gl.ReadPixels(0, 0, width, height, GL.RGBA, GL.UNSIGNED_BYTE, ptr);

        var img = new byte[raw.Length];
        int row = width * 4;
        for (int y = 0; y < height; y++)
            Buffer.BlockCopy(raw, (height - 1 - y) * row, img, y * row, row);   // OpenGL rows run bottom to top
        for (int i = 3; i < img.Length; i += 4) img[i] = 255;
        return img;
    }

    /// <summary>Milliseconds to draw one full frame (fastest of several) at the given size (used by the self-test).</summary>
    public double TimeFrames(SkyPreset p, int width, int height, int frames)
    {
        EnsureFbo(width, height);
        Camera.Basis(20, 10, out var f, out var r, out var u);
        var target = new RenderTarget(_fbo, width, height);
        for (int i = 0; i < 12; i++)   // warm-up: the first frames include one-off shader set-up
        {
            RenderView(p, f, r, u, 70, target);
            _gl.Finish();
        }
        // Fastest frame, not the average: another program using the graphics card (a game) delays single frames.
        double best = double.MaxValue;
        for (int i = 0; i < frames; i++)
        {
            Camera.Basis(20 + i, 10, out f, out r, out u);
            var sw = Stopwatch.StartNew();
            RenderView(p, f, r, u, 70, target);
            _gl.Finish();
            best = Math.Min(best, sw.Elapsed.TotalMilliseconds);
        }
        return best;
    }

    void EnsureFbo(int w, int h)
    {
        var gl = _gl;
        if (_fbo != 0 && _fboW == w && _fboH == h) return;
        if (_fbo != 0) { gl.DeleteFramebuffer(_fbo); gl.DeleteTexture(_fboTex); }
        _fboTex = gl.GenTexture();
        gl.BindTexture(GL.TEXTURE_2D, _fboTex);
        gl.TexImage2D(GL.TEXTURE_2D, 0, GL.RGBA8, w, h, GL.RGBA, GL.UNSIGNED_BYTE);
        gl.TexParameteri(GL.TEXTURE_2D, GL.TEXTURE_MIN_FILTER, GL.NEAREST);
        gl.TexParameteri(GL.TEXTURE_2D, GL.TEXTURE_MAG_FILTER, GL.NEAREST);
        gl.BindTexture(GL.TEXTURE_2D, 0);
        _fbo = gl.GenFramebuffer();
        gl.BindFramebuffer(GL.FRAMEBUFFER, _fbo);
        gl.FramebufferTexture2D(GL.FRAMEBUFFER, GL.COLOR_ATTACHMENT0, GL.TEXTURE_2D, _fboTex, 0);
        if (gl.CheckFramebufferStatus(GL.FRAMEBUFFER) != GL.FRAMEBUFFER_COMPLETE)
            throw new InvalidOperationException($"Could not create a {w} x {h} render target.");
        _fboW = w; _fboH = h;
    }

    void EnsureStars(SkyPreset p)
    {
        string sig = p.Seed + "|" + JsonSerializer.Serialize(p.Stars);
        if (sig == _starSig) return;
        _starSig = sig;
        var data = Stars.Generate(p.Stars, p.Seed);
        _starCount = data.Length / Stars.FloatsPerStar;
        _gl.BindBuffer(GL.ARRAY_BUFFER, _vboStars);
        fixed (float* ptr = data)
            _gl.BufferData(GL.ARRAY_BUFFER, Math.Max(data.Length, 1) * sizeof(float), data.Length == 0 ? null : ptr, GL.STATIC_DRAW);
        _gl.BindBuffer(GL.ARRAY_BUFFER, 0);
    }

    void SetNebulae(SkyPreset p)
    {
        var a = new float[12]; var b = new float[12]; var off = new float[12];
        var c1 = new float[12]; var c2 = new float[12]; var c3 = new float[12]; var band = new float[12];
        int n = 0;
        for (int i = 0; i < Math.Min(3, p.Nebulae.Count); i++)
        {
            var nb = p.Nebulae[i];
            if (!nb.Enabled) continue;
            var rng = new Rng(p.Seed, 100 + i);   // tied to the slot, so switching one off leaves the others alone
            Put(a, n, (float)nb.Scale, (float)nb.Fluidity, (float)nb.Density, (float)nb.Softness);
            Put(b, n, Math.Clamp(nb.Detail, 1, 8), (float)nb.Strength, (float)(Math.Max(nb.BandWidth, 0.5) * Math.PI / 180), 0);
            Put(off, n, (float)(rng.Next() * 100 - 50), (float)(rng.Next() * 100 - 50), (float)(rng.Next() * 100 - 50), 0);
            Put(c1, n, Col.Parse(nb.Color1), 0);
            Put(c2, n, Col.Parse(nb.Color2), 0);
            Put(c3, n, Col.Parse(nb.Color3), nb.UseThirdColor ? 1 : 0);
            Put(band, n, Camera.Dir(nb.BandYaw, nb.BandPitch), nb.BandEnabled ? 1 : 0);
            n++;
        }
        _gl.Uniform1i(Loc(_progSky, "uNebCount"), n);
        U4v(_progSky, "uNebA", a, 3); U4v(_progSky, "uNebB", b, 3); U4v(_progSky, "uNebOff", off, 3);
        U4v(_progSky, "uNebC1", c1, 3); U4v(_progSky, "uNebC2", c2, 3); U4v(_progSky, "uNebC3", c3, 3);
        U4v(_progSky, "uNebBand", band, 3);
    }

    void SetBodies(SkyPreset p, bool planets)
    {
        const double D2R = Math.PI / 180;
        var sunDir = Camera.Dir(p.Sun.Yaw, p.Sun.Pitch);
        U4(_progBodies, "uSunDir", sunDir, p.Sun.Enabled ? 1 : 0);
        U4(_progBodies, "uSunCol", Col.Parse(p.Sun.Color), (float)(Math.Max(p.Sun.Size, 0.05) * D2R));
        _gl.Uniform4f(Loc(_progBodies, "uSunGlow"), (float)(p.Sun.GlowSize * D2R), (float)p.Sun.GlowStrength, 0, 0);
        U3(_progBodies, "uLight", sunDir);   // planets are lit from the sun direction even when the sun is switched off

        const int M = PlanetSettings.MaxBodies;
        var dir = new float[M * 4]; var axis = new float[M * 4]; var colA = new float[M * 4]; var colB = new float[M * 4];
        var rim = new float[M * 4]; var ring = new float[M * 4]; var ringP = new float[M * 4];
        int n = 0;
        if (planets)
        {
            foreach (var body in p.Planets.Bodies.Take(M))
            {
                var rng = new Rng(p.Seed, 200 + n);
                Put(dir, n, Camera.Dir(body.Yaw, body.Pitch), (float)(Math.Clamp(body.Size, 0.2, 60) * D2R));
                Put(axis, n, Planets.Axis(body), Math.Clamp(body.Style, 0, 3));
                Put(colA, n, Col.Parse(body.ColorA), (float)(rng.Next() * 50));
                Put(colB, n, Col.Parse(body.ColorB), 0);
                Put(rim, n, Col.Parse(body.RimColor), (float)body.RimStrength);
                Put(ring, n, Col.Parse(body.RingColor), body.Ring ? 1 : 0);
                Put(ringP, n, (float)Math.Max(body.RingWidth, 0.02), 0, 0, 0);
                n++;
            }
        }
        _gl.Uniform1i(Loc(_progBodies, "uPCount"), n);
        U4v(_progBodies, "uPDir", dir, M); U4v(_progBodies, "uPAxis", axis, M);
        U4v(_progBodies, "uPColA", colA, M); U4v(_progBodies, "uPColB", colB, M);
        U4v(_progBodies, "uPRim", rim, M); U4v(_progBodies, "uPRing", ring, M); U4v(_progBodies, "uPRingP", ringP, M);
    }

    static void Put(float[] arr, int i, float x, float y, float z, float w)
    {
        arr[i * 4] = x; arr[i * 4 + 1] = y; arr[i * 4 + 2] = z; arr[i * 4 + 3] = w;
    }

    static void Put(float[] arr, int i, Vector3 v, float w) => Put(arr, i, v.X, v.Y, v.Z, w);

    int Loc(int prog, string name)
    {
        if (!_locs.TryGetValue((prog, name), out int loc))
            _locs[(prog, name)] = loc = _gl.GetUniformLocation(prog, name);
        return loc;
    }

    void U3(int prog, string name, Vector3 v) => _gl.Uniform3f(Loc(prog, name), v.X, v.Y, v.Z);
    void U4(int prog, string name, Vector3 v, float w) => _gl.Uniform4f(Loc(prog, name), v.X, v.Y, v.Z, w);

    void U4v(int prog, string name, float[] data, int count)
    {
        fixed (float* ptr = data) _gl.Uniform4fv(Loc(prog, name), count, ptr);
    }
}
