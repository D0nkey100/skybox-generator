using System.Numerics;

namespace SkyboxGenerator;

/// <summary>Outlines for the ready-made shapes, and turning a hand-drawn stroke into a shape.</summary>
public static class ShapeFactory
{
    public static readonly string[] Kinds =
    {
        "Circle", "Triangle", "Square", "Pentagon", "Hexagon", "Diamond", "Star (4 points)", "Star (5 points)",
        "Star (8 points)", "Heart", "Crescent", "Cross", "Lightning", "Arrow", "Blob",
    };

    public static SkyShape Make(string kind, int seed)
    {
        var pts = new List<(double X, double Y)>();
        void Poly(int n, double start = 90)
        {
            for (int i = 0; i < n; i++)
            {
                double a = (start + i * 360.0 / n) * Math.PI / 180;
                pts.Add((Math.Cos(a), Math.Sin(a)));
            }
        }
        void Star(int n, double inner)
        {
            for (int i = 0; i < n * 2; i++)
            {
                double a = (90 + i * 180.0 / n) * Math.PI / 180, r = i % 2 == 0 ? 1 : inner;
                pts.Add((r * Math.Cos(a), r * Math.Sin(a)));
            }
        }

        switch (kind)
        {
            case "Triangle": Poly(3); break;
            case "Square": Poly(4, 45); break;
            case "Pentagon": Poly(5); break;
            case "Hexagon": Poly(6, 0); break;
            case "Diamond": pts.AddRange(new[] { (0.0, 1.0), (0.6, 0.0), (0.0, -1.0), (-0.6, 0.0) }); break;
            case "Star (4 points)": Star(4, 0.32); break;
            case "Star (5 points)": Star(5, 0.42); break;
            case "Star (8 points)": Star(8, 0.55); break;
            case "Heart":
                for (int i = 0; i < 32; i++)
                {
                    double t = i * 2 * Math.PI / 32;
                    double x = 16 * Math.Pow(Math.Sin(t), 3);
                    double y = 13 * Math.Cos(t) - 5 * Math.Cos(2 * t) - 2 * Math.Cos(3 * t) - Math.Cos(4 * t);
                    pts.Add((x / 17, (y + 2.5) / 17));
                }
                break;
            case "Crescent":
                for (int i = 0; i < 16; i++)
                {
                    double a = (50 + i * 260.0 / 15) * Math.PI / 180;
                    pts.Add((Math.Cos(a), Math.Sin(a)));
                }
                for (int i = 0; i < 16; i++)
                {
                    double a = (280.6 - i * 201.2 / 15) * Math.PI / 180;
                    pts.Add((0.5 + 0.779 * Math.Cos(a), 0.779 * Math.Sin(a)));
                }
                break;
            case "Cross":
                const double w = 0.3;
                pts.AddRange(new[]
                {
                    (-w, 1.0), (w, 1.0), (w, w), (1.0, w), (1.0, -w), (w, -w),
                    (w, -1.0), (-w, -1.0), (-w, -w), (-1.0, -w), (-1.0, w), (-w, w),
                });
                break;
            case "Lightning":
                pts.AddRange(new[] { (0.15, 1.0), (-0.55, 0.05), (-0.05, 0.05), (-0.3, -1.0), (0.6, 0.2), (0.1, 0.2), (0.55, 1.0) });
                break;
            case "Arrow":
                pts.AddRange(new[] { (0.0, 1.0), (0.7, 0.2), (0.28, 0.2), (0.28, -1.0), (-0.28, -1.0), (-0.28, 0.2), (-0.7, 0.2) });
                break;
            case "Blob":
                var rng = new Rng(seed, 700);
                double p1 = rng.Next() * 6.28, p2 = rng.Next() * 6.28, p3 = rng.Next() * 6.28;
                for (int i = 0; i < 32; i++)
                {
                    double a = i * 2 * Math.PI / 32;
                    double r = 0.68 + 0.14 * Math.Sin(2 * a + p1) + 0.10 * Math.Sin(3 * a + p2) + 0.07 * Math.Sin(5 * a + p3);
                    pts.Add((r * Math.Cos(a), r * Math.Sin(a)));
                }
                break;
            default: Poly(32); kind = "Circle"; break;
        }

        var s = new SkyShape { Kind = kind };
        foreach (var (x, y) in pts) { s.Points.Add(Math.Round(x, 4)); s.Points.Add(Math.Round(y, 4)); }
        return s;
    }

    /// <summary>Turns a stroke of sky directions into a shape: centre, size and an outline of at most 32 corners.</summary>
    public static SkyShape? FromStroke(IReadOnlyList<Vector3> dirs)
    {
        if (dirs.Count < 6) return null;
        var mean = Vector3.Zero;
        foreach (var d in dirs) mean += d;
        if (mean.Length() < 1e-3f) return null;
        mean = Vector3.Normalize(mean);
        var (yaw, pitch) = Camera.ToYawPitch(mean);
        Camera.Basis(yaw, pitch, out var f, out var r, out var u);

        var flat = new List<(double X, double Y)>();
        foreach (var d in dirs)
        {
            float z = Vector3.Dot(d, f);
            if (z < 0.15f) continue;   // too far round the sky to flatten
            flat.Add((Vector3.Dot(d, r) / z, Vector3.Dot(d, u) / z));
        }
        if (flat.Count < 6) return null;

        // Re-centre on the middle of the outline's bounding box, so the shape sits inside its square.
        double minX = flat.Min(p => p.X), maxX = flat.Max(p => p.X), minY = flat.Min(p => p.Y), maxY = flat.Max(p => p.Y);
        double cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
        var centre = Vector3.Normalize(f + (float)cx * r + (float)cy * u);
        (yaw, pitch) = Camera.ToYawPitch(centre);
        Camera.Basis(yaw, pitch, out f, out r, out u);
        flat.Clear();
        foreach (var d in dirs)
        {
            float z = Vector3.Dot(d, f);
            if (z < 0.15f) continue;
            flat.Add((Vector3.Dot(d, r) / z, Vector3.Dot(d, u) / z));
        }
        double ext = flat.Max(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Y)));
        if (ext < 0.01) return null;   // a click, not a drawing

        // Walk the closed outline and take 32 evenly spaced corners.
        var lens = new double[flat.Count];
        double total = 0;
        for (int i = 0; i < flat.Count; i++)
        {
            var a = flat[i]; var b = flat[(i + 1) % flat.Count];
            lens[i] = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            total += lens[i];
        }
        if (total < 1e-6) return null;
        var shape = new SkyShape { Kind = "Drawn", Yaw = Math.Round(yaw, 2), Pitch = Math.Round(pitch, 2), Size = Math.Round(Math.Atan(ext) * 180 / Math.PI, 2) };
        int seg = 0; double before = 0;
        for (int k = 0; k < SkyShape.MaxCorners; k++)
        {
            double target = total * k / SkyShape.MaxCorners;
            while (seg < flat.Count - 1 && before + lens[seg] < target) { before += lens[seg]; seg++; }
            double h = lens[seg] < 1e-12 ? 0 : (target - before) / lens[seg];
            var a = flat[seg]; var b = flat[(seg + 1) % flat.Count];
            shape.Points.Add(Math.Round((a.X + (b.X - a.X) * h) / ext, 4));
            shape.Points.Add(Math.Round((a.Y + (b.Y - a.Y) * h) / ext, 4));
        }
        return shape;
    }
}

/// <summary>
/// Builds the glowing 3D objects as light strands: triangles of (position, colour, soft-edge coordinate).
/// Everything gives off its own light and is added to the sky, so no depth sorting is needed.
/// </summary>
public static class ModelBuilder
{
    public const int FloatsPerVertex = 8;

    sealed class Ctx
    {
        public List<float> V = null!;
        public Vector3 Centre;
        public float R;
        public Matrix4x4 Rot;
        public Vector3 A, B, C;
        public double Bright, Time;
        public Rng Rng;

        public Vector3 World(Vector3 local) => Centre + Vector3.Transform(local, Rot) * R;

        /// <summary>Colour that drifts through the three stops.</summary>
        public Vector3 Shift(double phase, double k)
        {
            double p = (phase - Math.Floor(phase)) * 3;
            int i = Math.Min((int)p, 2);
            double f = p - i; f = f * f * (3 - 2 * f);
            Vector3 from = i == 0 ? A : i == 1 ? B : C, to = i == 0 ? B : i == 1 ? C : A;
            return Vector3.Lerp(from, to, (float)f) * (float)(k * Bright);
        }

        void Vert(Vector3 p, Vector3 c, float u, float v)
        {
            V.Add(p.X); V.Add(p.Y); V.Add(p.Z); V.Add(c.X); V.Add(c.Y); V.Add(c.Z); V.Add(u); V.Add(v);
        }

        /// <summary>A round soft glow that faces the centre of the sky.</summary>
        public void Glow(Vector3 local, double radius, Vector3 colour)
        {
            var w = World(local);
            var n = Vector3.Normalize(w);
            var t1 = Vector3.Normalize(Vector3.Cross(Math.Abs(n.Y) < 0.99f ? Vector3.UnitY : Vector3.UnitX, n));
            var t2 = Vector3.Cross(n, t1);
            float r = (float)radius * R;
            Vector3 a = w - t1 * r - t2 * r, b = w + t1 * r - t2 * r, c = w + t1 * r + t2 * r, d = w - t1 * r + t2 * r;
            Vert(a, colour, -1, -1); Vert(b, colour, 1, -1); Vert(c, colour, 1, 1);
            Vert(a, colour, -1, -1); Vert(c, colour, 1, 1); Vert(d, colour, -1, 1);
        }

        /// <summary>A soft strip along a path. t runs 0..1. The strip turns its flat side to the viewer unless 'across' is given.</summary>
        public void Strand(Func<double, Vector3> path, int segs, Func<double, double> width, Func<double, Vector3> colour,
            Func<double, Vector3>? across = null, float edge = 1f)
        {
            var pts = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++) pts[i] = World(path((double)i / segs));
            var side = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                double t = (double)i / segs;
                Vector3 s;
                if (across != null) s = Vector3.Transform(across(t), Rot);
                else
                {
                    var tan = pts[Math.Min(i + 1, segs)] - pts[Math.Max(i - 1, 0)];
                    s = Vector3.Cross(tan, pts[i]);
                    if (s.LengthSquared() < 1e-14f) s = Vector3.Cross(tan, Vector3.UnitY);
                }
                if (s.LengthSquared() < 1e-14f) s = Vector3.UnitX;
                side[i] = Vector3.Normalize(s) * (float)(width(t) * R);
            }
            for (int i = 0; i < segs; i++)
            {
                Vector3 c0 = colour((double)i / segs), c1 = colour((double)(i + 1) / segs);
                Vector3 a = pts[i] - side[i], b = pts[i] + side[i], c = pts[i + 1] + side[i + 1], d = pts[i + 1] - side[i + 1];
                Vert(a, c0, 0, -edge); Vert(b, c0, 0, edge); Vert(c, c1, 0, edge);
                Vert(a, c0, 0, -edge); Vert(c, c1, 0, edge); Vert(d, c1, 0, -edge);
            }
        }

        public void Sparks(int count, double spread, double size, double k)
        {
            for (int i = 0; i < count; i++)
            {
                double z = 2 * Rng.Next() - 1, phi = 2 * Math.PI * Rng.Next(), rad = spread * Math.Cbrt(Rng.Next()), rxy = Math.Sqrt(1 - z * z);
                double tw = 0.5 + 0.5 * Math.Sin(Time * 6.28 * 3 + Rng.Next() * 6.28);
                Glow(new Vector3((float)(rad * rxy * Math.Cos(phi)), (float)(rad * z), (float)(rad * rxy * Math.Sin(phi))),
                    size * (0.6 + 0.8 * Rng.Next()), Shift(Rng.Next(), k * (0.4 + 0.6 * tw)));
            }
        }
    }

    public static void Build(List<float> v, SkyModel m, int seed, int index, double extraTime)
    {
        const double D2R = Math.PI / 180;
        var c = new Ctx
        {
            V = v,
            Centre = Camera.Dir(m.Yaw, m.Pitch),
            R = (float)Math.Sin(Math.Clamp(m.Size, 0.2, 60) * D2R),
            A = Col.Parse(m.ColorA), B = Col.Parse(m.ColorB), C = Col.Parse(m.ColorC),
            Bright = m.Brightness,
            Time = m.Moment + extraTime,
            Rng = new Rng(seed, 600 + index),
        };
        // The object's own turn, then turned to stand upright where it sits in the sky.
        Camera.Basis(m.Yaw, m.Pitch, out var f, out var r, out var u);
        var place = new Matrix4x4(r.X, r.Y, r.Z, 0, u.X, u.Y, u.Z, 0, -f.X, -f.Y, -f.Z, 0, 0, 0, 0, 1);
        c.Rot = Matrix4x4.CreateRotationY((float)(m.RotY * D2R)) * Matrix4x4.CreateRotationX((float)(m.RotX * D2R))
                * Matrix4x4.CreateRotationZ((float)(m.RotZ * D2R)) * place;

        switch (m.Kind)
        {
            case "Core": Core(c, 1); break;
            case "Streaks": Streams(c, 0, 1); break;
            case "Ribbons": Streams(c, 1, 1); break;
            case "Wide ribbons": Streams(c, 2, 1); break;
            case "Nexus": Core(c, 0.8); Streams(c, m.Variant, 1); break;
            case "Continuum": Continuum(c, 1); break;
            case "Triad": Triad(c); break;
            case "Convergence": Shells(c, 0.45); Continuum(c, 0.6); Streams(c, m.Variant, 1); break;
            case "Pulsar": Pulsar(c); break;
            case "Comet": Comet(c); break;
            case "Binary star": Binary(c); break;
            case "Ringworld": Ringworld(c); break;
            default: Core(c, 1); break;
        }
    }

    static Vector3 V(double x, double y, double z) => new((float)x, (float)y, (float)z);

    static void Shells(Ctx c, double scale)
    {
        for (int i = 0; i < 7; i++)
            c.Glow(Vector3.Zero, scale * (0.45 + 0.09 * i), c.Shift(c.Time + i * 0.11, 0.10));
    }

    static void Core(Ctx c, double scale)
    {
        Shells(c, scale);
        c.Glow(Vector3.Zero, 0.42 * scale, Vector3.One * (float)(0.9 * c.Bright));
        c.Glow(Vector3.Zero, 0.24 * scale, Vector3.One * (float)c.Bright);
        // Two tumbling crystals (eight-sided), drawn as their edges.
        for (int k = 0; k < 2; k++)
        {
            double rad = scale * (k == 0 ? 0.62 : 0.88), spin = c.Time * 6.28 * (k == 0 ? 1 : -0.6) + k * 0.8;
            var rot = Matrix4x4.CreateFromYawPitchRoll((float)spin, (float)(spin * 0.7 + k), (float)(k * 1.1));
            var tips = new[] { V(rad, 0, 0), V(-rad, 0, 0), V(0, rad, 0), V(0, -rad, 0), V(0, 0, rad), V(0, 0, -rad) };
            for (int a = 0; a < 6; a++)
                for (int b = a + 1; b < 6; b++)
                {
                    if (a / 2 == b / 2) continue;   // opposite tips are not joined
                    Vector3 pa = Vector3.Transform(tips[a], rot), pb = Vector3.Transform(tips[b], rot);
                    int ia = a, ib = b;
                    c.Strand(t => Vector3.Lerp(pa, pb, (float)t), 6, _ => 0.016, t => c.Shift(c.Time + (ia + ib) * 0.07 + t * 0.2, 0.55));
                }
        }
    }

    /// <summary>Loops on tilted ovals. style 0 = comet-like streaks, 1 = braided ribbons, 2 = wide soft bands.</summary>
    static void Streams(Ctx c, int style, double scale)
    {
        int loops = style == 0 ? 10 : 6;
        for (int k = 0; k < loops; k++)
        {
            double size = scale * (0.55 + 0.42 * c.Rng.Next()), stretch = 0.15 + 0.45 * c.Rng.Next(), near = c.Rng.Next() * 6.28;
            var tilt = Matrix4x4.CreateFromYawPitchRoll((float)(c.Rng.Next() * 6.28), (float)(c.Rng.Next() * 3.14), (float)(c.Rng.Next() * 6.28));
            double offset = c.Rng.Next(), speed = 0.6 + 0.8 * c.Rng.Next(), hueOff = c.Rng.Next();
            Vector3 At(double ang)
            {
                double rad = size * (1 - stretch * stretch) / (1 + stretch * Math.Cos(ang - near));
                return Vector3.Transform(V(rad * Math.Cos(ang), 0, rad * Math.Sin(ang)), tilt);
            }
            if (style == 0)
            {
                double head = (offset + c.Time * speed) * 6.28;
                c.Strand(t => At(head - t * 1.5), 28, t => 0.030 * (1 - t) + 0.004, t => c.Shift(hueOff + c.Time + t * 0.3, 0.9 * (1 - t) * (1 - t)) + Vector3.One * (float)(0.5 * c.Bright * Math.Pow(1 - t, 6)));
                c.Glow(At(head), 0.07, Vector3.One * (float)(0.8 * c.Bright));
            }
            else
            {
                int strands = style == 1 ? 3 : 1;
                for (int j = 0; j < strands; j++)
                {
                    int jj = j;
                    Vector3 Braid(double t)
                    {
                        double ang = t * 6.2832;
                        var p = At(ang);
                        if (strands == 1) return p;
                        var n1 = Vector3.Normalize(p);
                        var n2 = Vector3.Normalize(Vector3.Cross(At(ang + 0.01) - p, n1));
                        double ph = ang * 6 + jj * 2.094;
                        return p + (n1 * (float)Math.Cos(ph) + n2 * (float)Math.Sin(ph)) * 0.035f;
                    }
                    Vector3 Colour(double t)
                    {
                        double run = Math.Pow(0.5 + 0.5 * Math.Sin(t * 6.2832 * 2 - c.Time * 6.2832 * speed + offset * 6.28), 3);
                        return c.Shift(hueOff + c.Time + t * 0.5, 0.16 + 0.6 * run) + Vector3.One * (float)(run * run * 0.45 * c.Bright);
                    }
                    c.Strand(Braid, 48, _ => style == 1 ? 0.014 : 0.07, Colour);
                }
            }
        }
        c.Sparks(14, scale, 0.035, 0.8);
    }

    /// <summary>A twisted one-sided band (three half-turns), made of five strands.</summary>
    static void Continuum(Ctx c, double scale)
    {
        for (int s = 0; s < 5; s++)
        {
            double off = (s - 2) / 2.0 * 0.26;
            int ss = s;
            Vector3 Path(double t)
            {
                double a = t * 6.2832, roll = 1.5 * a + c.Time * 6.2832;
                double ct = Math.Cos(a), st = Math.Sin(a), cr = Math.Cos(roll), sr = Math.Sin(roll);
                return V((ct * 0.78 + ct * cr * off) * scale, (st * 0.78 + st * cr * off) * scale, sr * off * scale);
            }
            Vector3 Colour(double t)
            {
                double run = Math.Pow(0.5 + 0.5 * Math.Sin(t * 6.2832 * 3 + c.Time * 6.2832 * 2 + ss), 3);
                return c.Shift(c.Time + t + ss * 0.08, 0.2 + 0.6 * run) + Vector3.One * (float)(run * run * 0.4 * c.Bright);
            }
            c.Strand(Path, 72, _ => 0.02 * scale, Colour);
        }
        c.Glow(Vector3.Zero, 0.9 * scale, c.Shift(c.Time, 0.07));
        c.Sparks(18, 0.95 * scale, 0.03, 0.8);
    }

    /// <summary>A three-lobed knot bent into a pyramid.</summary>
    static void Triad(Ctx c)
    {
        Vector3 Knot(double t)
        {
            double x = (Math.Sin(t) + 2 * Math.Sin(2 * t)) / 3, z = (Math.Cos(t) - 2 * Math.Cos(2 * t)) / 3;
            double y = 0.85 - 1.45 * Math.Sqrt(x * x + z * z) - Math.Sin(3 * t) * 0.09;
            return V(x, y + 0.15, z);
        }
        for (int s = 0; s < 9; s++)
        {
            int ss = s;
            Vector3 Path(double t)
            {
                double a = t * 6.2832;
                var p = Knot(a);
                var tan = Vector3.Normalize(Knot(a + 0.01) - p);
                var n1 = Vector3.Normalize(Vector3.Cross(tan, Vector3.UnitY + V(0.01, 0, 0.02)));
                var n2 = Vector3.Cross(tan, n1);
                double ph = a * 4 + ss * 0.698 + c.Time * 6.2832;
                return p + (n1 * (float)Math.Cos(ph) + n2 * (float)Math.Sin(ph)) * 0.045f;
            }
            Vector3 Colour(double t)
            {
                double run = Math.Pow(0.5 + 0.5 * Math.Sin(t * 6.2832 * 3 - c.Time * 6.2832 * 2 + ss * 0.7), 3);
                return c.Shift(c.Time + t + ss * 0.05, 0.14 + 0.55 * run) + Vector3.One * (float)(run * run * 0.35 * c.Bright);
            }
            c.Strand(Path, 96, _ => 0.012, Colour);
        }
        c.Glow(V(0, 0.1, 0), 0.95, c.Shift(c.Time + 0.3, 0.08));
        c.Sparks(18, 0.9, 0.03, 0.8);
    }

    static void Pulsar(Ctx c)
    {
        c.Glow(Vector3.Zero, 0.34, Vector3.One * (float)c.Bright);
        c.Glow(Vector3.Zero, 0.6, c.Shift(c.Time, 0.35));
        for (int k = 0; k < 6; k++)   // magnetic field loops
        {
            double phi = k * Math.PI / 3 + c.Time * 6.2832, L = 0.95;
            int kk = k;
            c.Strand(t =>
            {
                double th = 0.12 + t * (Math.PI - 0.24), rad = L * Math.Sin(th) * Math.Sin(th);
                return V(rad * Math.Sin(th) * Math.Cos(phi), rad * Math.Cos(th), rad * Math.Sin(th) * Math.Sin(phi));
            }, 36, _ => 0.012, t => c.Shift(c.Time + kk * 0.1 + t * 0.3, 0.45 * Math.Sin(t * Math.PI)));
        }
        var axis = V(Math.Sin(0.6), Math.Cos(0.6), 0);   // the beams lean away from the field axis
        foreach (int sign in new[] { 1, -1 })
            c.Strand(t => axis * (float)(sign * (0.15 + 1.5 * t)), 16, t => 0.05 + 0.10 * t,
                t => c.Shift(c.Time + 0.5, 0.9 * (1 - t) * (1 - t)) + Vector3.One * (float)(0.5 * c.Bright * Math.Pow(1 - t, 4)));
    }

    static void Comet(Ctx c)
    {
        var head = V(0.75, -0.1, 0);
        c.Glow(head, 0.22, Vector3.One * (float)c.Bright);
        c.Glow(head, 0.45, c.Shift(c.Time, 0.5));
        // Curved dust tail and a thin straight gas tail.
        c.Strand(t => head + V(-1.55 * t, 0.55 * t * t, 0), 32, t => 0.05 + 0.20 * t, t => c.Shift(c.Time + 0.1 + t * 0.2, 0.75 * (1 - t) * (1 - t)));
        c.Strand(t => head + V(-1.7 * t, -0.12 * t, 0), 24, t => 0.025 + 0.03 * t, t => c.Shift(c.Time + 0.45, 0.8 * (1 - t)));
        for (int i = 0; i < 12; i++)
        {
            double t = c.Rng.Next();
            c.Glow(head + V(-1.4 * t, 0.5 * t * t + (c.Rng.Next() - 0.5) * 0.3 * t, (c.Rng.Next() - 0.5) * 0.2 * t), 0.03, c.Shift(c.Rng.Next(), 0.7 * (1 - t)));
        }
    }

    static void Binary(Ctx c)
    {
        var big = V(-0.42, 0, 0); var small = V(0.72, 0, 0);
        c.Glow(big, 0.68, c.Shift(c.Time, 0.55));
        c.Glow(big, 0.40, Vector3.Lerp(c.A, Vector3.One, 0.5f) * (float)c.Bright);
        c.Glow(small, 0.26, Vector3.One * (float)c.Bright);
        // Gas pulled from the big star, curling into a disc round the small one.
        Vector3 p0 = V(-0.1, 0, 0), p1 = V(0.3, 0.05, 0.35), p2 = V(0.72 + 0.4, 0, 0.1);
        c.Strand(t => Vector3.Lerp(Vector3.Lerp(p0, p1, (float)t), Vector3.Lerp(p1, p2, (float)t), (float)t), 20, t => 0.08 * (1 - 0.6 * t),
            t => c.Shift(c.Time + 0.2 + t * 0.2, 0.5));
        c.Strand(t =>
        {
            double a = t * 6.2832 * 3 + c.Time * 6.2832, rad = 0.46 * (1 - 0.8 * t);
            return small + V(rad * Math.Cos(a), 0, rad * Math.Sin(a));
        }, 84, t => 0.03, t => c.Shift(c.Time + 0.35 + t * 0.4, 0.25 + 0.6 * t));
    }

    static void Ringworld(Ctx c)
    {
        c.Glow(Vector3.Zero, 0.40, Vector3.One * (float)c.Bright);
        c.Glow(Vector3.Zero, 0.75, c.Shift(c.Time, 0.3));
        const double rad = 0.85;
        // The band: a hoop with its flat side toward the star. Half is lit (day), half dim (night).
        c.Strand(t => V(rad * Math.Cos(t * 6.2832), 0, rad * Math.Sin(t * 6.2832)), 64, _ => 0.13,
            t => c.Shift(c.Time + 0.6, 0.10 + 0.22 * (0.5 + 0.5 * Math.Sin(t * 6.2832 * 6 + c.Time * 6.2832))), _ => Vector3.UnitY, 0.75f);
        for (int i = 0; i < 40; i++)   // city lights
        {
            double a = c.Rng.Next() * 6.2832, y = (c.Rng.Next() - 0.5) * 0.2;
            c.Glow(V(rad * Math.Cos(a), y, rad * Math.Sin(a)), 0.018 + 0.014 * c.Rng.Next(), c.Shift(c.Rng.Next(), 0.9));
        }
    }
}

/// <summary>The "Random look" button: new colours and styles, keeping where things are.</summary>
public static class Randomiser
{
    public static void Apply(SkyPreset p, Random rnd)
    {
        double baseHue = rnd.NextDouble() * 360;
        double[] offsets = rnd.Next(3) switch { 0 => new[] { 0.0, 30, -30, 15 }, 1 => new[] { 0.0, 180, 30, 200 }, _ => new[] { 0.0, 120, 240, 60 } };
        string Pal(double s, double v) => Col.FromHsv(baseHue + offsets[rnd.Next(offsets.Length)] + (rnd.NextDouble() - 0.5) * 20, s, v);
        double R(double a, double b) => Math.Round(a + (b - a) * rnd.NextDouble(), 2);

        var bg = p.Background;
        bg.Top = Pal(0.6, R(0.02, 0.08)); bg.Bottom = Pal(0.6, R(0.05, 0.18)); bg.Sharpness = R(1, 4);
        bg.UseMiddle = rnd.Next(3) == 0; bg.Middle = Pal(0.6, R(0.05, 0.2));
        bg.HorizonGlow = rnd.Next(3) == 0 ? R(0.1, 0.5) : 0; bg.HorizonColor = Pal(0.6, R(0.3, 0.8));

        var st = p.Stars;
        st.Count = rnd.Next(1500, 16000); st.MaxSize = R(2, 5); st.BrightnessSpread = R(0.4, 0.9);
        st.ColorMin = R(-1, -0.2); st.ColorMax = R(0.2, 1); st.ColorStrength = R(0.3, 0.9);
        st.Clustering = rnd.Next(2) == 0 ? R(0.2, 0.7) : 0; st.BandYaw = R(-180, 180); st.BandPitch = R(20, 80);
        st.Sparkle = rnd.Next(3) == 0 ? R(0.2, 0.8) : 0;

        int nebs = rnd.Next(1, 4);
        for (int i = 0; i < p.Nebulae.Count; i++)
        {
            var n = p.Nebulae[i];
            n.Enabled = i < nebs;
            n.Color1 = Pal(R(0.5, 0.9), R(0.35, 0.8)); n.Color2 = Pal(R(0.5, 0.9), R(0.35, 0.8)); n.Color3 = Pal(0.2, 1.0);
            n.UseThirdColor = rnd.Next(2) == 0;
            n.Density = R(0.35, 0.65); n.Scale = R(1, 4.5); n.Softness = R(0.3, 0.9); n.Detail = rnd.Next(4, 7);
            n.Fluidity = R(0, 0.9); n.Strength = R(0.35, 0.95); n.Style = rnd.Next(5) switch { 0 => 1, 1 => 2, _ => 0 };
            n.Contrast = R(0, 0.5);
            n.BandEnabled = rnd.Next(4) == 0; n.BandYaw = st.BandYaw; n.BandPitch = st.BandPitch; n.BandWidth = R(10, 30);
        }

        var sun = p.Sun;
        sun.Color = Col.FromHsv(baseHue + offsets[1], R(0.1, 0.5), 1.0);
        sun.GlowSize = R(8, 30); sun.GlowStrength = R(0.4, 1.1); sun.Rays = rnd.Next(3) == 0 ? rnd.Next(4, 13) : 0; sun.RayLength = R(0.8, 2.5);

        foreach (var b in p.Planets.Bodies)
        {
            double h = rnd.NextDouble() * 360;
            b.Style = rnd.Next(PlanetSettings.StyleNames.Length);
            b.ColorA = Col.FromHsv(h, R(0.25, 0.8), R(0.5, 0.95));
            b.ColorB = Col.FromHsv(h + R(15, 90), R(0.3, 0.8), R(0.25, 0.9));
            if (b.Style == 4) { b.ColorA = Col.FromHsv(h, 0.3, 0.18); b.ColorB = Col.FromHsv(R(5, 45), 0.95, 1.0); }
            b.RimColor = Col.FromHsv(h + 180, R(0.2, 0.6), 1.0); b.RimStrength = R(0, 0.9);
            b.RingColor = Col.FromHsv(h + R(-20, 20), R(0.1, 0.4), R(0.7, 0.95));
        }

        foreach (var s in p.Shapes.Items)
        {
            s.Fill = rnd.Next(1, SkyShape.FillNames.Length);
            s.Border = rnd.Next(SkyShape.BorderNames.Length);
            s.FillColorA = Pal(R(0.5, 1), R(0.6, 1)); s.FillColorB = Pal(R(0.5, 1), R(0.3, 1));
            s.BorderColorA = Pal(R(0.2, 0.9), 1.0); s.BorderColorB = Pal(R(0.5, 1), 1.0);
            s.FillScale = R(0.5, 2.5); s.BorderWidth = R(0.03, 0.14); s.Glow = R(0, 0.9);
            s.Wobble = rnd.Next(3) == 0 ? R(0.1, 0.6) : 0; s.Phase = R(0, 1);
        }

        foreach (var m in p.Models.Items)
        {
            m.ColorA = Pal(R(0, 0.4), 1.0); m.ColorB = Pal(R(0.6, 1), 1.0); m.ColorC = Pal(R(0.6, 1), 1.0);
            m.Moment = R(0, 1); m.RotX = R(-60, 60); m.RotY = R(-180, 180); m.RotZ = R(-40, 40); m.Variant = rnd.Next(3);
        }
    }
}
