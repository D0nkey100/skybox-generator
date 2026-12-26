using System.Numerics;

namespace SkyboxGenerator;

public static class Stars
{
    /// <summary>Radius in radians of one pixel at 1024 px per face (at the face centre).</summary>
    public const double PixelAt1024 = 2.0 / 1024.0;

    public const int FloatsPerStar = 7; // direction xyz, radius, colour rgb (already times brightness)

    /// <summary>Seeded star list. Star i only depends on the seed and i, so raising the count keeps the old stars.</summary>
    public static float[] Generate(StarSettings s, int seed)
    {
        int count = Math.Clamp(s.Count, 0, 20000);
        var data = new float[count * FloatsPerStar];
        var rng = new Rng(seed, 1);

        var axis = Camera.Dir(s.BandYaw, s.BandPitch);
        var e1 = Vector3.Normalize(Vector3.Cross(Math.Abs(axis.Y) < 0.99f ? Vector3.UnitY : Vector3.UnitX, axis));
        var e2 = Vector3.Cross(axis, e1);
        double widthRad = Math.Max(s.BandWidth, 0.5) * Math.PI / 180;
        double minSize = Math.Max(1.0, Math.Min(s.MinSize, s.MaxSize));
        double maxSize = Math.Max(minSize, Math.Max(s.MinSize, s.MaxSize));
        double tMin = Math.Min(s.ColorMin, s.ColorMax), tMax = Math.Max(s.ColorMin, s.ColorMax);
        var cool = new Vector3(0.55f, 0.72f, 1.0f);
        var warm = new Vector3(1.0f, 0.68f, 0.40f);

        for (int i = 0; i < count; i++)
        {
            // Always take the same number of random values per star.
            double u1 = rng.Next(), u2 = rng.Next(), uPick = rng.Next(), g1 = rng.Next(), g2 = rng.Next();
            double uB = rng.Next(), uS = rng.Next(), uC = rng.Next();

            double z = 2 * u1 - 1;                    // even over the sphere
            if (uPick < s.Clustering)                  // pulled toward the galaxy band
            {
                double gauss = Math.Sqrt(-2 * Math.Log(1 - g1)) * Math.Cos(2 * Math.PI * g2);
                z = Math.Sin(Math.Clamp(gauss * widthRad, -Math.PI / 2, Math.PI / 2));
            }
            double phi = 2 * Math.PI * u2, rxy = Math.Sqrt(Math.Max(0, 1 - z * z));
            var dir = Vector3.Normalize(axis * (float)z + e1 * (float)(rxy * Math.Cos(phi)) + e2 * (float)(rxy * Math.Sin(phi)));

            double b = Math.Pow(uB, 1 + 9 * Math.Clamp(s.BrightnessSpread, 0, 1));
            double size = minSize + (maxSize - minSize) * b * (0.5 + 0.5 * uS);
            double bright = (0.16 + 0.84 * b) * s.Brightness;

            double t = tMin + (tMax - tMin) * uC;
            var tint = Vector3.Lerp(Vector3.One, t < 0 ? cool : warm, (float)(Math.Abs(t) * Math.Clamp(s.ColorStrength, 0, 1)));

            int o = i * FloatsPerStar;
            data[o] = dir.X; data[o + 1] = dir.Y; data[o + 2] = dir.Z;
            data[o + 3] = (float)(size * PixelAt1024);
            data[o + 4] = tint.X * (float)bright; data[o + 5] = tint.Y * (float)bright; data[o + 6] = tint.Z * (float)bright;
        }
        return data;
    }
}

public static class Planets
{
    /// <summary>Ring / band axis of a body, from its tilt (roll) and ring opening (lean toward the viewer).</summary>
    public static Vector3 Axis(PlanetBody b)
    {
        Camera.Basis(b.Yaw, b.Pitch, out var f, out var r, out var u);
        double roll = b.RingTilt * Math.PI / 180, open = b.RingOpening * Math.PI / 180;
        var a1 = (float)Math.Cos(roll) * u + (float)Math.Sin(roll) * r;
        return Vector3.Normalize((float)Math.Cos(open) * a1 - (float)Math.Sin(open) * f);
    }

    /// <summary>Places every body from the seed (and layout number), keeping them at least MinSpacing degrees apart.</summary>
    public static void Randomise(SkyPreset p)
    {
        var rng = new Rng(p.Seed, 300 + p.Planets.Layout);
        var placed = new List<Vector3>();
        if (p.Sun.Enabled) placed.Add(Camera.Dir(p.Sun.Yaw, p.Sun.Pitch));
        foreach (var body in p.Planets.Bodies)
        {
            var d = Place(ref rng, placed, p.Planets.MinSpacing);
            placed.Add(d);
            (body.Yaw, body.Pitch) = Camera.ToYawPitch(d);
            body.Yaw = Math.Round(body.Yaw, 1);
            body.Pitch = Math.Round(body.Pitch, 1);
        }
    }

    static Vector3 Place(ref Rng rng, List<Vector3> placed, double spacingDeg)
    {
        double spacing = spacingDeg;
        while (true)
        {
            for (int tries = 0; tries < 400; tries++)
            {
                double z = 2 * rng.Next() - 1, phi = 2 * Math.PI * rng.Next(), r = Math.Sqrt(1 - z * z);
                var d = new Vector3((float)(r * Math.Cos(phi)), (float)z, (float)(r * Math.Sin(phi)));
                double cosMin = Math.Cos(spacing * Math.PI / 180);
                if (placed.All(o => Vector3.Dot(o, d) <= cosMin)) return d;
            }
            spacing *= 0.85; // could not fit: relax a little and try again
        }
    }

    /// <summary>A new body with a seeded random look.</summary>
    public static PlanetBody RandomBody(SkyPreset p, int index)
    {
        var rng = new Rng(p.Seed, 400 + index * 31 + p.Planets.Layout);
        double hue = rng.Next() * 360;
        var b = new PlanetBody
        {
            Size = Math.Round(2 + rng.Next() * 8, 1),
            ColorA = Col.FromHsv(hue, 0.25 + rng.Next() * 0.45, 0.6 + rng.Next() * 0.35),
            ColorB = Col.FromHsv(hue + 20 + rng.Next() * 60, 0.3 + rng.Next() * 0.4, 0.3 + rng.Next() * 0.4),
            Style = (int)(rng.Next() * 4) % 4,
            RimColor = Col.FromHsv(hue + 180, 0.4, 1.0),
            RimStrength = Math.Round(0.2 + rng.Next() * 0.5, 2),
            Ring = rng.Next() < 0.3,
            RingColor = Col.FromHsv(hue + 10, 0.2, 0.85),
            RingTilt = Math.Round(rng.Next() * 60 - 30, 0),
            RingOpening = Math.Round(10 + rng.Next() * 25, 0),
            RingWidth = Math.Round(0.4 + rng.Next() * 0.8, 2),
        };
        var placed = p.Planets.Bodies.Select(o => Camera.Dir(o.Yaw, o.Pitch)).ToList();
        if (p.Sun.Enabled) placed.Add(Camera.Dir(p.Sun.Yaw, p.Sun.Pitch));
        var d = Place(ref rng, placed, p.Planets.MinSpacing);
        (b.Yaw, b.Pitch) = Camera.ToYawPitch(d);
        b.Yaw = Math.Round(b.Yaw, 1);
        b.Pitch = Math.Round(b.Pitch, 1);
        return b;
    }
}

public static class Examples
{
    public static readonly (string Name, Func<SkyPreset> Make)[] All =
    {
        ("Sparse cold starfield", ColdStarfield),
        ("Dense colourful nebula", ColourfulNebula),
        ("Ringed planet with a sun", RingedPlanet),
        ("Strange sky (shapes and objects)", StrangeSky),
    };

    public static SkyPreset StrangeSky()
    {
        var p = new SkyPreset
        {
            Name = "Strange Sky",
            Seed = 99,
            Background = new() { Top = "#030210", Bottom = "#0d0520", Sharpness = 1.5, HorizonGlow = 0.25, HorizonColor = "#5a2a9a" },
            Stars = new() { Count = 9000, MaxSize = 4.0, BrightnessSpread = 0.7, Sparkle = 0.6, ColorStrength = 0.7 },
            Sun = new() { Enabled = true, Yaw = -70, Pitch = 30, Size = 2.2, Color = "#ffd9a0", GlowSize = 18, GlowStrength = 0.8, Rays = 8, RayLength = 1.6 },
        };
        p.Nebulae[0] = new() { Enabled = true, Color1 = "#3b1a7a", Color2 = "#0f5f8a", Style = 1, Density = 0.55, Scale = 2.4, Fluidity = 0.5, Strength = 0.7 };
        p.Planets.Bodies.Add(new() { Yaw = 62, Pitch = 18, Size = 8, Style = 4, ColorA = "#2a1a16", ColorB = "#ff7a1a", RimColor = "#ff8040", RimStrength = 0.5 });
        p.Planets.Bodies.Add(new() { Yaw = -28, Pitch = -12, Size = 6, Style = 6, ColorA = "#4f8a3a", ColorB = "#1f4fa8", RimColor = "#80c0ff", RimStrength = 0.8 });

        SkyShape Shape(string kind, double yaw, double pitch, double size, int fill, int border, string a, string b, string ba, string bb)
        {
            var s = ShapeFactory.Make(kind, p.Seed);
            s.Yaw = yaw; s.Pitch = pitch; s.Size = size; s.Fill = fill; s.Border = border;
            s.FillColorA = a; s.FillColorB = b; s.BorderColorA = ba; s.BorderColorB = bb;
            return s;
        }
        p.Shapes.Items.Add(Shape("Circle", 0, 28, 13, 10, 0, "#ffd9a0", "#ff5a1a", "#ffffff", "#ffffff"));        // black hole
        p.Shapes.Items.Add(Shape("Circle", 28, 40, 9, 8, 0, "#fff0d0", "#6a8cff", "#ffffff", "#ffffff"));         // spiral galaxy
        p.Shapes.Items.Add(Shape("Star (5 points)", -30, 22, 8, 5, 4, "#30e0ff", "#a030ff", "#80e0ff", "#ffffff")); // plasma star, electric edge
        p.Shapes.Items.Add(Shape("Hexagon", 34, -6, 7, 9, 5, "#20ffb0", "#1040ff", "#ffffff", "#ffffff"));        // portal, rainbow edge
        p.Shapes.Items.Add(Shape("Heart", -8, -24, 6, 12, 8, "#ff3070", "#ffb0d0", "#ff9030", "#ff2010"));        // glitter heart on fire
        p.Shapes.Items[2].Glow = 0.6; p.Shapes.Items[0].Glow = 0.0; p.Shapes.Items[1].Glow = 0.0;

        p.Models.Items.Add(new() { Kind = "Triad", Yaw = -52, Pitch = -6, Size = 9, RotX = 15, RotY = 20 });
        p.Models.Items.Add(new() { Kind = "Continuum", Yaw = 58, Pitch = -22, Size = 8, RotX = 55, RotY = 10, ColorB = "#30ffd0", ColorC = "#ff40c0" });
        p.Models.Items.Add(new() { Kind = "Pulsar", Yaw = -14, Pitch = 48, Size = 7, RotZ = 25 });
        return p;
    }


    public static SkyPreset ColdStarfield() => new()
    {
        Name = "Cold Starfield",
        Seed = 7,
        Background = new() { Top = "#01020a", Bottom = "#050b1c", Sharpness = 1.0 },
        Stars = new()
        {
            Count = 2500, MinSize = 1.0, MaxSize = 3.2, Brightness = 1.0, BrightnessSpread = 0.8,
            ColorMin = -1.0, ColorMax = 0.0, ColorStrength = 0.75, Clustering = 0.0,
        },
    };

    public static SkyPreset ColourfulNebula() => new()
    {
        Name = "Colourful Nebula",
        Seed = 2026,
        Background = new() { Top = "#06030f", Bottom = "#0a0618", Sharpness = 1.0 },
        Stars = new()
        {
            Count = 14000, MinSize = 1.0, MaxSize = 2.8, Brightness = 1.0, BrightnessSpread = 0.7,
            ColorMin = -0.8, ColorMax = 0.9, ColorStrength = 0.6, Clustering = 0.55,
            BandYaw = 30, BandPitch = 50, BandWidth = 14,
        },
        Nebulae = new()
        {
            new()
            {
                Enabled = true, Color1 = "#7a1f8f", Color2 = "#1c4fb8", Color3 = "#ffd0ec", UseThirdColor = true,
                Density = 0.62, Scale = 2.0, Softness = 0.6, Detail = 6, Fluidity = 0.55, Strength = 0.9,
            },
            new()
            {
                Enabled = true, Color1 = "#c2541d", Color2 = "#d9a441", Color3 = "#fff2c9", UseThirdColor = true,
                Density = 0.6, Scale = 3.2, Softness = 0.5, Detail = 6, Fluidity = 0.35, Strength = 0.75,
                BandEnabled = true, BandYaw = 30, BandPitch = 50, BandWidth = 16,
            },
            new()
            {
                Enabled = true, Color1 = "#0f6f78", Color2 = "#1fa37c", Density = 0.42, Scale = 1.3,
                Softness = 0.8, Detail = 4, Fluidity = 0.8, Strength = 0.45,
            },
        },
    };

    public static SkyPreset RingedPlanet() => new()
    {
        Name = "Ringed Planet",
        Seed = 42,
        Background = new() { Top = "#02030b", Bottom = "#0b0f26", Sharpness = 1.0 },
        Stars = new()
        {
            Count = 6000, MinSize = 1.0, MaxSize = 3.0, Brightness = 1.0, BrightnessSpread = 0.65,
            ColorMin = -0.7, ColorMax = 0.7, ColorStrength = 0.55, Clustering = 0.25,
        },
        Nebulae = new()
        {
            new()
            {
                Enabled = true, Color1 = "#123a6b", Color2 = "#3a1f6b", Density = 0.45, Scale = 1.6,
                Softness = 0.8, Detail = 5, Fluidity = 0.4, Strength = 0.5,
            },
            new(),
            new(),
        },
        Sun = new() { Enabled = true, Yaw = -55, Pitch = 22, Size = 2.5, Color = "#ffe6b0", GlowSize = 16, GlowStrength = 0.7 },
        Planets = new()
        {
            MinSpacing = 30,
            Bodies = new()
            {
                new()
                {
                    Yaw = 14, Pitch = 12, Size = 13, ColorA = "#d9b98a", ColorB = "#9a6a45", Style = 1,
                    RimColor = "#ffd9a8", RimStrength = 0.35, Ring = true, RingColor = "#e2d2b0",
                    RingTilt = 18, RingOpening = 16, RingWidth = 0.9,
                },
                new()
                {
                    Yaw = 48, Pitch = 30, Size = 2.6, ColorA = "#b9b6b0", ColorB = "#6f6a66", Style = 2,
                    RimColor = "#ffffff", RimStrength = 0.0,
                },
                new()
                {
                    Yaw = 150, Pitch = -18, Size = 7, ColorA = "#2f6fb5", ColorB = "#f2f6fa", Style = 3,
                    RimColor = "#7fc0ff", RimStrength = 0.7,
                },
            },
        },
    };
}
