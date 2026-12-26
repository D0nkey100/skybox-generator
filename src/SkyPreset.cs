using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace SkyboxGenerator;

// Every setting of a sky. This whole object is what sky.json holds.

public sealed class SkyPreset
{
    public int FormatVersion { get; set; } = PresetIO.CurrentVersion;
    public string Name { get; set; } = "My Sky";
    public int Seed { get; set; } = 1;
    public int ExportSize { get; set; } = 1024;
    public BackgroundSettings Background { get; set; } = new();
    public StarSettings Stars { get; set; } = new();
    public List<NebulaSettings> Nebulae { get; set; } = new() { new(), new(), new() };
    public SunSettings Sun { get; set; } = new();
    public PlanetSettings Planets { get; set; } = new();
    public ShapeLayer Shapes { get; set; } = new();
    public ModelLayer Models { get; set; } = new();

    public SkyPreset Clone() => PresetIO.FromJson(PresetIO.ToJson(this));
}

public sealed class BackgroundSettings
{
    public bool Enabled { get; set; } = true;
    public string Top { get; set; } = "#03040c";
    public string Bottom { get; set; } = "#0a1024";
    public double Sharpness { get; set; } = 1.0;
    public bool UseMiddle { get; set; } = false;
    public string Middle { get; set; } = "#1a1040";
    public double HorizonGlow { get; set; } = 0.0;
    public string HorizonColor { get; set; } = "#3a5fb0";
}

public sealed class StarSettings
{
    public bool Enabled { get; set; } = true;
    public int Count { get; set; } = 6000;
    /// <summary>Sizes are in pixels at 1024 px per face (radius of the soft dot).</summary>
    public double MinSize { get; set; } = 1.0;
    public double MaxSize { get; set; } = 3.0;
    public double Brightness { get; set; } = 1.0;
    public double BrightnessSpread { get; set; } = 0.6;
    /// <summary>-1 = coolest (blue), +1 = warmest (orange).</summary>
    public double ColorMin { get; set; } = -0.7;
    public double ColorMax { get; set; } = 0.7;
    public double ColorStrength { get; set; } = 0.6;
    public double Clustering { get; set; } = 0.0;
    public double BandYaw { get; set; } = 30;
    public double BandPitch { get; set; } = 50;
    public double BandWidth { get; set; } = 12;
    /// <summary>Cross-shaped glints on the bigger stars.</summary>
    public double Sparkle { get; set; } = 0.0;
}

public sealed class NebulaSettings
{
    public bool Enabled { get; set; } = false;
    public string Color1 { get; set; } = "#5a2a8a";
    public string Color2 { get; set; } = "#1f5fae";
    public string Color3 { get; set; } = "#ffd9f0";
    public bool UseThirdColor { get; set; } = false;
    public double Density { get; set; } = 0.5;
    public double Scale { get; set; } = 2.0;
    public double Softness { get; set; } = 0.5;
    public int Detail { get; set; } = 5;
    public double Fluidity { get; set; } = 0.3;
    public double Strength { get; set; } = 0.8;
    public bool BandEnabled { get; set; } = false;
    public double BandYaw { get; set; } = 30;
    public double BandPitch { get; set; } = 50;
    public double BandWidth { get; set; } = 20;
    /// <summary>0 clouds, 1 filaments, 2 cells.</summary>
    public int Style { get; set; } = 0;
    public double Contrast { get; set; } = 0.0;

    public static readonly string[] StyleNames = { "Clouds", "Filaments", "Cells" };
}

public sealed class SunSettings
{
    public bool Enabled { get; set; } = false;
    public double Yaw { get; set; } = -40;
    public double Pitch { get; set; } = 25;
    public double Size { get; set; } = 3;
    public string Color { get; set; } = "#ffe9b8";
    public double GlowSize { get; set; } = 14;
    public double GlowStrength { get; set; } = 0.6;
    public int Rays { get; set; } = 0;
    public double RayLength { get; set; } = 1.0;
}

public sealed class PlanetBody
{
    public double Yaw { get; set; }
    public double Pitch { get; set; }
    public double Size { get; set; } = 6;
    public string ColorA { get; set; } = "#b98a5e";
    public string ColorB { get; set; } = "#6e4a34";
    /// <summary>Index into PlanetSettings.StyleNames.</summary>
    public int Style { get; set; } = 0;
    public string RimColor { get; set; } = "#7fb4ff";
    public double RimStrength { get; set; } = 0.4;
    public bool Ring { get; set; } = false;
    public string RingColor { get; set; } = "#d8c9a8";
    public double RingTilt { get; set; } = 15;
    public double RingOpening { get; set; } = 20;
    public double RingWidth { get; set; } = 0.8;
}

public sealed class PlanetSettings
{
    public bool Enabled { get; set; } = true;
    public double MinSpacing { get; set; } = 30;
    public int Layout { get; set; } = 0;
    public List<PlanetBody> Bodies { get; set; } = new();

    public const int MaxBodies = 8;
    public static readonly string[] StyleNames = { "Plain", "Banded", "Cratered", "Cloudy", "Lava", "Ice", "Earth-like", "Storm gas" };
}

/// <summary>A flat shape on the sky (drawn by hand or picked from a list) with a shader fill and border.</summary>
public sealed class SkyShape
{
    public string Kind { get; set; } = "Circle";
    public double Yaw { get; set; }
    public double Pitch { get; set; }
    /// <summary>Half-size in degrees.</summary>
    public double Size { get; set; } = 10;
    public double Rotation { get; set; } = 0;
    /// <summary>Outline as x0, y0, x1, y1 ... in -1..1 (at most 32 corners).</summary>
    public List<double> Points { get; set; } = new();
    public int Fill { get; set; } = 4;
    public string FillColorA { get; set; } = "#40c8ff";
    public string FillColorB { get; set; } = "#7a2cff";
    public double FillScale { get; set; } = 1.0;
    public double Opacity { get; set; } = 1.0;
    public int Border { get; set; } = 2;
    public string BorderColorA { get; set; } = "#ffffff";
    public string BorderColorB { get; set; } = "#ff60d0";
    public double BorderWidth { get; set; } = 0.06;
    public double Glow { get; set; } = 0.4;
    public double Wobble { get; set; } = 0.0;
    /// <summary>Which moment of the moving patterns is frozen into the export (0..1).</summary>
    public double Phase { get; set; } = 0.0;
    public bool Additive { get; set; } = false;
    public bool BehindPlanets { get; set; } = false;

    public const int MaxCorners = 32;
    public static readonly string[] FillNames =
    {
        "None", "Solid", "Gradient", "Edge fade", "Nebula", "Plasma", "Stripes", "Contour rings", "Spiral galaxy",
        "Vortex", "Black hole", "Cells", "Glitter", "Checker", "Rainbow",
    };
    public static readonly string[] BorderNames =
    {
        "None", "Line", "Neon", "Dashes", "Electric", "Rainbow flow", "Double", "Beads", "Flames", "Two-colour sweep",
    };
}

public sealed class ShapeLayer
{
    public bool Enabled { get; set; } = true;
    public List<SkyShape> Items { get; set; } = new();
    public const int Max = 12;
}

/// <summary>A glowing 3D object made of light strands (knots, ribbons, pulsars ...), built by maths.</summary>
public sealed class SkyModel
{
    public string Kind { get; set; } = "Core";
    public double Yaw { get; set; }
    public double Pitch { get; set; }
    public double Size { get; set; } = 8;
    public double RotX { get; set; } = 20;
    public double RotY { get; set; } = 30;
    public double RotZ { get; set; } = 0;
    public string ColorA { get; set; } = "#ffffff";
    public string ColorB { get; set; } = "#3894ff";
    public string ColorC { get; set; } = "#9e47ff";
    public double Brightness { get; set; } = 1.0;
    /// <summary>Which moment of its motion is frozen into the export (0..1).</summary>
    public double Moment { get; set; } = 0.0;
    /// <summary>For Nexus and Convergence: 0 streaks, 1 ribbons, 2 wide ribbons.</summary>
    public int Variant { get; set; } = 0;

    public static readonly string[] Kinds =
    {
        "Core", "Streaks", "Ribbons", "Wide ribbons", "Nexus", "Continuum", "Triad", "Convergence",
        "Pulsar", "Comet", "Binary star", "Ringworld",
    };
    public static readonly string[] VariantNames = { "Streaks", "Ribbons", "Wide ribbons" };
}

public sealed class ModelLayer
{
    public bool Enabled { get; set; } = true;
    public List<SkyModel> Items { get; set; } = new();
    public const int Max = 12;
}

public static class PresetIO
{
    public const int CurrentVersion = 2;

    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string ToJson(SkyPreset p) => JsonSerializer.Serialize(p, Options);

    public static SkyPreset FromJson(string json)
    {
        var p = JsonSerializer.Deserialize<SkyPreset>(json, Options) ?? throw new InvalidDataException("Empty preset file.");
        p.Background ??= new();
        p.Stars ??= new();
        p.Sun ??= new();
        p.Planets ??= new();
        p.Planets.Bodies ??= new();
        p.Shapes ??= new();
        p.Shapes.Items ??= new();
        p.Models ??= new();
        p.Models.Items ??= new();
        foreach (var sh in p.Shapes.Items) sh.Points ??= new();
        if (p.Shapes.Items.Count > ShapeLayer.Max) p.Shapes.Items.RemoveRange(ShapeLayer.Max, p.Shapes.Items.Count - ShapeLayer.Max);
        if (p.Models.Items.Count > ModelLayer.Max) p.Models.Items.RemoveRange(ModelLayer.Max, p.Models.Items.Count - ModelLayer.Max);
        p.FormatVersion = CurrentVersion;
        p.Nebulae ??= new();
        while (p.Nebulae.Count < 3) p.Nebulae.Add(new NebulaSettings());
        if (p.Nebulae.Count > 3) p.Nebulae.RemoveRange(3, p.Nebulae.Count - 3);
        if (p.Planets.Bodies.Count > PlanetSettings.MaxBodies)
            p.Planets.Bodies.RemoveRange(PlanetSettings.MaxBodies, p.Planets.Bodies.Count - PlanetSettings.MaxBodies);
        if (p.ExportSize != 2048) p.ExportSize = 1024;
        p.Name ??= "My Sky";
        return p;
    }

    public static string SafeFolderName(string name)
    {
        var bad = Path.GetInvalidFileNameChars();
        var s = new string(name.Select(c => bad.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
        return s.Length == 0 ? "sky" : s;
    }
}

public static class Col
{
    public static Vector3 Parse(string? hex)
    {
        if (hex != null && hex.Length == 7 && hex[0] == '#' &&
            int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v))
            return new Vector3(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);
        return new Vector3(1, 0, 1);
    }

    public static string FromHsv(double h, double s, double v)
    {
        h = ((h % 360) + 360) % 360;
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        (double r, double g, double b) = ((int)(h / 60)) switch
        {
            0 => (c, x, 0.0),
            1 => (x, c, 0.0),
            2 => (0.0, c, x),
            3 => (0.0, x, c),
            4 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };
        int R = (int)Math.Round((r + m) * 255), G = (int)Math.Round((g + m) * 255), B = (int)Math.Round((b + m) * 255);
        return $"#{R:x2}{G:x2}{B:x2}";
    }
}

/// <summary>Small fixed random generator so a seed gives the same sky on every computer.</summary>
public struct Rng
{
    ulong _s;

    public Rng(int seed, int stream)
    {
        _s = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL + (ulong)(uint)stream * 0xD1B54A32D192ED03UL + 0x2545F4914F6CDD1DUL;
        NextU();
    }

    public ulong NextU()
    {
        ulong z = _s += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>0 (inclusive) to 1 (exclusive).</summary>
    public double Next() => (NextU() >> 11) * (1.0 / 9007199254740992.0);
}
