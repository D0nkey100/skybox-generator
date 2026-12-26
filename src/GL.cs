using System.Text;

namespace SkyboxGenerator;

/// <summary>Thin OpenGL binding: only the calls this program needs, loaded from the context Avalonia gives us.</summary>
internal sealed unsafe class GL
{
    public const int TRIANGLES = 4, TRIANGLE_STRIP = 5, FLOAT = 0x1406, UNSIGNED_BYTE = 0x1401;
    public const int ARRAY_BUFFER = 0x8892, STATIC_DRAW = 0x88E4;
    public const int FRAGMENT_SHADER = 0x8B30, VERTEX_SHADER = 0x8B31, COMPILE_STATUS = 0x8B81, LINK_STATUS = 0x8B82;
    public const int FRAMEBUFFER = 0x8D40, COLOR_ATTACHMENT0 = 0x8CE0, FRAMEBUFFER_COMPLETE = 0x8CD5;
    public const int TEXTURE_2D = 0x0DE1, RGBA = 0x1908, RGBA8 = 0x8058;
    public const int TEXTURE_MIN_FILTER = 0x2801, TEXTURE_MAG_FILTER = 0x2800, NEAREST = 0x2600;
    public const int BLEND = 0x0BE2, DEPTH_TEST = 0x0B71, CULL_FACE = 0x0B44, SCISSOR_TEST = 0x0C11;
    public const int ONE = 1, ONE_MINUS_SRC_ALPHA = 0x0303;
    public const int PACK_ALIGNMENT = 0x0D05, COLOR_BUFFER_BIT = 0x4000;

    readonly delegate* unmanaged<int, int, int, int, void> _viewport;
    readonly delegate* unmanaged<float, float, float, float, void> _clearColor;
    readonly delegate* unmanaged<int, void> _clear, _enable, _disable, _compileShader, _linkProgram, _useProgram,
        _deleteShader, _deleteProgram, _bindVertexArray, _enableVertexAttribArray;
    readonly delegate* unmanaged<int, int, void> _blendFunc, _attachShader, _bindBuffer, _bindFramebuffer, _bindTexture,
        _vertexAttribDivisor, _pixelStorei, _uniform1i;
    readonly delegate* unmanaged<int, int> _createShader, _checkFramebufferStatus;
    readonly delegate* unmanaged<int> _createProgram, _getError;
    readonly delegate* unmanaged<int, int, byte**, int*, void> _shaderSource;
    readonly delegate* unmanaged<int, int, int*, void> _getShaderiv, _getProgramiv;
    readonly delegate* unmanaged<int, int, int*, byte*, void> _getShaderInfoLog, _getProgramInfoLog;
    readonly delegate* unmanaged<int, byte*, int> _getUniformLocation;
    readonly delegate* unmanaged<int, float, void> _uniform1f;
    readonly delegate* unmanaged<int, float, float, void> _uniform2f;
    readonly delegate* unmanaged<int, float, float, float, void> _uniform3f;
    readonly delegate* unmanaged<int, float, float, float, float, void> _uniform4f;
    readonly delegate* unmanaged<int, int, float*, void> _uniform4fv;
    readonly delegate* unmanaged<int, int*, void> _genBuffers, _genVertexArrays, _genFramebuffers, _genTextures,
        _deleteBuffers, _deleteVertexArrays, _deleteFramebuffers, _deleteTextures;
    readonly delegate* unmanaged<int, nint, void*, int, void> _bufferData;
    readonly delegate* unmanaged<int, int, int, byte, int, void*, void> _vertexAttribPointer;
    readonly delegate* unmanaged<int, int, int, void> _drawArrays, _texParameteri;
    readonly delegate* unmanaged<int, int, int, int, void> _drawArraysInstanced;
    readonly delegate* unmanaged<int, int, int, int, int, void> _framebufferTexture2D;
    readonly delegate* unmanaged<int, int, int, int, int, int, int, int, void*, void> _texImage2D;
    readonly delegate* unmanaged<int, int, int, int, int, int, void*, void> _readPixels;
    readonly delegate* unmanaged<void> _finish;
    readonly delegate* unmanaged<int, byte*> _getString;
    readonly delegate* unmanaged<int, int, int*, int*, void*, void> _getProgramBinary;   // may be missing
    readonly delegate* unmanaged<int, int, void*, int, void> _programBinary;              // may be missing

    public GL(Func<string, IntPtr> load)
    {
        void* P(string name)
        {
            var p = load(name);
            if (p == IntPtr.Zero) throw new InvalidOperationException("OpenGL function missing: " + name);
            return (void*)p;
        }

        _viewport = (delegate* unmanaged<int, int, int, int, void>)P("glViewport");
        _clearColor = (delegate* unmanaged<float, float, float, float, void>)P("glClearColor");
        _clear = (delegate* unmanaged<int, void>)P("glClear");
        _enable = (delegate* unmanaged<int, void>)P("glEnable");
        _disable = (delegate* unmanaged<int, void>)P("glDisable");
        _compileShader = (delegate* unmanaged<int, void>)P("glCompileShader");
        _linkProgram = (delegate* unmanaged<int, void>)P("glLinkProgram");
        _useProgram = (delegate* unmanaged<int, void>)P("glUseProgram");
        _deleteShader = (delegate* unmanaged<int, void>)P("glDeleteShader");
        _deleteProgram = (delegate* unmanaged<int, void>)P("glDeleteProgram");
        _bindVertexArray = (delegate* unmanaged<int, void>)P("glBindVertexArray");
        _enableVertexAttribArray = (delegate* unmanaged<int, void>)P("glEnableVertexAttribArray");
        _blendFunc = (delegate* unmanaged<int, int, void>)P("glBlendFunc");
        _attachShader = (delegate* unmanaged<int, int, void>)P("glAttachShader");
        _bindBuffer = (delegate* unmanaged<int, int, void>)P("glBindBuffer");
        _bindFramebuffer = (delegate* unmanaged<int, int, void>)P("glBindFramebuffer");
        _bindTexture = (delegate* unmanaged<int, int, void>)P("glBindTexture");
        _vertexAttribDivisor = (delegate* unmanaged<int, int, void>)P("glVertexAttribDivisor");
        _pixelStorei = (delegate* unmanaged<int, int, void>)P("glPixelStorei");
        _uniform1i = (delegate* unmanaged<int, int, void>)P("glUniform1i");
        _createShader = (delegate* unmanaged<int, int>)P("glCreateShader");
        _checkFramebufferStatus = (delegate* unmanaged<int, int>)P("glCheckFramebufferStatus");
        _createProgram = (delegate* unmanaged<int>)P("glCreateProgram");
        _getError = (delegate* unmanaged<int>)P("glGetError");
        _shaderSource = (delegate* unmanaged<int, int, byte**, int*, void>)P("glShaderSource");
        _getShaderiv = (delegate* unmanaged<int, int, int*, void>)P("glGetShaderiv");
        _getProgramiv = (delegate* unmanaged<int, int, int*, void>)P("glGetProgramiv");
        _getShaderInfoLog = (delegate* unmanaged<int, int, int*, byte*, void>)P("glGetShaderInfoLog");
        _getProgramInfoLog = (delegate* unmanaged<int, int, int*, byte*, void>)P("glGetProgramInfoLog");
        _getUniformLocation = (delegate* unmanaged<int, byte*, int>)P("glGetUniformLocation");
        _uniform1f = (delegate* unmanaged<int, float, void>)P("glUniform1f");
        _uniform2f = (delegate* unmanaged<int, float, float, void>)P("glUniform2f");
        _uniform3f = (delegate* unmanaged<int, float, float, float, void>)P("glUniform3f");
        _uniform4f = (delegate* unmanaged<int, float, float, float, float, void>)P("glUniform4f");
        _uniform4fv = (delegate* unmanaged<int, int, float*, void>)P("glUniform4fv");
        _genBuffers = (delegate* unmanaged<int, int*, void>)P("glGenBuffers");
        _genVertexArrays = (delegate* unmanaged<int, int*, void>)P("glGenVertexArrays");
        _genFramebuffers = (delegate* unmanaged<int, int*, void>)P("glGenFramebuffers");
        _genTextures = (delegate* unmanaged<int, int*, void>)P("glGenTextures");
        _deleteBuffers = (delegate* unmanaged<int, int*, void>)P("glDeleteBuffers");
        _deleteVertexArrays = (delegate* unmanaged<int, int*, void>)P("glDeleteVertexArrays");
        _deleteFramebuffers = (delegate* unmanaged<int, int*, void>)P("glDeleteFramebuffers");
        _deleteTextures = (delegate* unmanaged<int, int*, void>)P("glDeleteTextures");
        _bufferData = (delegate* unmanaged<int, nint, void*, int, void>)P("glBufferData");
        _vertexAttribPointer = (delegate* unmanaged<int, int, int, byte, int, void*, void>)P("glVertexAttribPointer");
        _drawArrays = (delegate* unmanaged<int, int, int, void>)P("glDrawArrays");
        _texParameteri = (delegate* unmanaged<int, int, int, void>)P("glTexParameteri");
        _drawArraysInstanced = (delegate* unmanaged<int, int, int, int, void>)P("glDrawArraysInstanced");
        _framebufferTexture2D = (delegate* unmanaged<int, int, int, int, int, void>)P("glFramebufferTexture2D");
        _texImage2D = (delegate* unmanaged<int, int, int, int, int, int, int, int, void*, void>)P("glTexImage2D");
        _readPixels = (delegate* unmanaged<int, int, int, int, int, int, void*, void>)P("glReadPixels");
        _finish = (delegate* unmanaged<void>)P("glFinish");
        _getString = (delegate* unmanaged<int, byte*>)P("glGetString");
        _getProgramBinary = (delegate* unmanaged<int, int, int*, int*, void*, void>)(void*)load("glGetProgramBinary");
        _programBinary = (delegate* unmanaged<int, int, void*, int, void>)(void*)load("glProgramBinary");
    }

    public void Viewport(int x, int y, int w, int h) => _viewport(x, y, w, h);
    public void ClearColor(float r, float g, float b, float a) => _clearColor(r, g, b, a);
    public void Clear(int mask) => _clear(mask);
    public void Enable(int cap) => _enable(cap);
    public void Disable(int cap) => _disable(cap);
    public void BlendFunc(int s, int d) => _blendFunc(s, d);
    public void UseProgram(int p) => _useProgram(p);
    public void DeleteProgram(int p) => _deleteProgram(p);
    public void BindVertexArray(int v) => _bindVertexArray(v);
    public void EnableVertexAttribArray(int i) => _enableVertexAttribArray(i);
    public void BindBuffer(int target, int b) => _bindBuffer(target, b);
    public void BindFramebuffer(int target, int f) => _bindFramebuffer(target, f);
    public void BindTexture(int target, int t) => _bindTexture(target, t);
    public void VertexAttribDivisor(int i, int d) => _vertexAttribDivisor(i, d);
    public void PixelStorei(int name, int v) => _pixelStorei(name, v);
    public int CheckFramebufferStatus(int target) => _checkFramebufferStatus(target);
    public int GetError() => _getError();
    public void Uniform1i(int loc, int v) => _uniform1i(loc, v);
    public void Uniform1f(int loc, float v) => _uniform1f(loc, v);
    public void Uniform2f(int loc, float a, float b) => _uniform2f(loc, a, b);
    public void Uniform3f(int loc, float a, float b, float c) => _uniform3f(loc, a, b, c);
    public void Uniform4f(int loc, float a, float b, float c, float d) => _uniform4f(loc, a, b, c, d);
    public void Uniform4fv(int loc, int count, float* v) => _uniform4fv(loc, count, v);
    public void BufferData(int target, nint size, void* data, int usage) => _bufferData(target, size, data, usage);
    public void VertexAttribPointer(int i, int size, int type, bool norm, int stride, nint offset) =>
        _vertexAttribPointer(i, size, type, (byte)(norm ? 1 : 0), stride, (void*)offset);
    public void DrawArrays(int mode, int first, int count) => _drawArrays(mode, first, count);
    public void DrawArraysInstanced(int mode, int first, int count, int instances) => _drawArraysInstanced(mode, first, count, instances);
    public void TexParameteri(int target, int name, int v) => _texParameteri(target, name, v);
    public void FramebufferTexture2D(int target, int attach, int texTarget, int tex, int level) =>
        _framebufferTexture2D(target, attach, texTarget, tex, level);
    public void TexImage2D(int target, int level, int internalFormat, int w, int h, int format, int type) =>
        _texImage2D(target, level, internalFormat, w, h, 0, format, type, null);
    public void ReadPixels(int x, int y, int w, int h, int format, int type, void* data) => _readPixels(x, y, w, h, format, type, data);
    public void Finish() => _finish();

    /// <summary>Name of the graphics card (or software renderer) that is drawing.</summary>
    public string RendererName()
    {
        byte* p = _getString(0x1F01);
        return p == null ? "unknown" : System.Runtime.InteropServices.Marshal.PtrToStringAnsi((IntPtr)p) ?? "unknown";
    }

    public int GenBuffer() { int v; _genBuffers(1, &v); return v; }
    public int GenVertexArray() { int v; _genVertexArrays(1, &v); return v; }
    public int GenFramebuffer() { int v; _genFramebuffers(1, &v); return v; }
    public int GenTexture() { int v; _genTextures(1, &v); return v; }
    public void DeleteBuffer(int v) => _deleteBuffers(1, &v);
    public void DeleteVertexArray(int v) => _deleteVertexArrays(1, &v);
    public void DeleteFramebuffer(int v) => _deleteFramebuffers(1, &v);
    public void DeleteTexture(int v) => _deleteTextures(1, &v);

    public int GetUniformLocation(int program, string name)
    {
        var bytes = Encoding.ASCII.GetBytes(name + "\0");
        fixed (byte* p = bytes) return _getUniformLocation(program, p);
    }

    /// <summary>Where finished shaders are kept, so only the first start has to build them. Null = no cache.</summary>
    public string? CacheFolder;

    public int CompileProgram(string vertexSource, string fragmentSource, string label)
    {
        // Building these shaders can take seconds. A finished one is saved and loaded next time instead.
        string? cacheFile = null;
        if (CacheFolder != null && _getProgramBinary != null && _programBinary != null)
        {
            var hash = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(RendererName() + "\n" + vertexSource + "\n" + fragmentSource));
            cacheFile = Path.Combine(CacheFolder, Convert.ToHexString(hash, 0, 12) + ".bin");
            try
            {
                if (File.Exists(cacheFile))
                {
                    var blob = File.ReadAllBytes(cacheFile);
                    int cached = _createProgram();
                    int linked = 0;
                    fixed (byte* b = blob)
                    {
                        _programBinary(cached, BitConverter.ToInt32(blob, 0), b + 4, blob.Length - 4);
                        _getProgramiv(cached, LINK_STATUS, &linked);
                    }
                    while (_getError() != 0) { }
                    if (linked != 0) return cached;
                    _deleteProgram(cached);   // made by another driver version: build it again
                }
            }
            catch { /* an unreadable cache file just means building again */ }
        }

        int built = BuildProgram(vertexSource, fragmentSource, label);
        if (cacheFile != null)
        {
            try
            {
                int size = 0;
                _getProgramiv(built, 0x8741, &size);   // PROGRAM_BINARY_LENGTH
                if (size > 0)
                {
                    var blob = new byte[size + 4];
                    int len = 0, format = 0;
                    fixed (byte* b = blob) _getProgramBinary(built, size, &len, &format, b + 4);
                    if (len > 0 && _getError() == 0)
                    {
                        BitConverter.TryWriteBytes(blob, format);
                        Directory.CreateDirectory(CacheFolder!);
                        File.WriteAllBytes(cacheFile, blob.AsSpan(0, len + 4).ToArray());
                    }
                }
                while (_getError() != 0) { }
            }
            catch { /* not being able to save the cache only costs time next start */ }
        }
        return built;
    }

    int BuildProgram(string vertexSource, string fragmentSource, string label)
    {
        int vs = CompileShader(VERTEX_SHADER, vertexSource, label + " (vertex)");
        int fs = CompileShader(FRAGMENT_SHADER, fragmentSource, label + " (fragment)");
        int prog = _createProgram();
        _attachShader(prog, vs);
        _attachShader(prog, fs);
        _linkProgram(prog);
        int ok;
        _getProgramiv(prog, LINK_STATUS, &ok);
        if (ok == 0)
        {
            var buf = new byte[4096];
            int len;
            fixed (byte* b = buf) _getProgramInfoLog(prog, buf.Length, &len, b);
            throw new InvalidOperationException($"Shader link failed: {label}\n{Encoding.ASCII.GetString(buf, 0, Math.Max(len, 0))}");
        }
        _deleteShader(vs);
        _deleteShader(fs);
        return prog;
    }

    int CompileShader(int type, string source, string label)
    {
        int sh = _createShader(type);
        var bytes = Encoding.ASCII.GetBytes(source + "\0");
        fixed (byte* p = bytes)
        {
            byte* pp = p;
            _shaderSource(sh, 1, &pp, null);
        }
        _compileShader(sh);
        int ok;
        _getShaderiv(sh, COMPILE_STATUS, &ok);
        if (ok == 0)
        {
            var buf = new byte[8192];
            int len;
            fixed (byte* b = buf) _getShaderInfoLog(sh, buf.Length, &len, b);
            throw new InvalidOperationException($"Shader compile failed: {label}\n{Encoding.ASCII.GetString(buf, 0, Math.Max(len, 0))}");
        }
        return sh;
    }
}
