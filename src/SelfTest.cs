using System.Globalization;
using System.Numerics;
using System.Text;

namespace SkyboxGenerator;

/// <summary>
/// Automated checks for every build step. Run with:  SkyboxGenerator --selftest [output folder]
/// Writes report.txt and some pictures into the folder; exit code 0 means every check passed.
/// </summary>
internal static class SelfTest
{
    public static async Task<bool> Run(SkyControl sky, string outDir, MainWindow win)
    {
        Directory.CreateDirectory(outDir);
        var log = new StringBuilder();
        bool all = true;
        void Check(string name, bool ok, string detail)
        {
            all &= ok;
            log.AppendLine($"[{(ok ? "PASS" : "FAIL")}] {name}: {detail}");
        }
        string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        async Task<T> Gl<T>(Func<SkyRenderer, T> job)
        {
            var t = sky.RunGl(job);
            if (await Task.WhenAny(t, Task.Delay(120000)) != t)
                throw new TimeoutException("OpenGL did not draw within 2 minutes (is the window visible?).");
            return await t;
        }

        Task<byte[]> Shot(SkyPreset p, double yaw, double pitch, double fov, int w, int h)
        {
            var copy = p.Clone();
            return Gl(r =>
            {
                Camera.Basis(yaw, pitch, out var f, out var rt, out var up);
                return r.RenderToPixels(copy, f, rt, up, fov, w, h);
            });
        }

        try
        {
            log.AppendLine("Drawing with: " + await Gl(r => r.RendererName));
            // ---------------------------------------------------------------- step 1: shell, background, renderView
            foreach (var face in Faces.Table)
            {
                bool ortho = Math.Abs(Vector3.Dot(face.Forward, face.Right)) < 1e-6 && Math.Abs(Vector3.Dot(face.Forward, face.Up)) < 1e-6
                             && (Vector3.Cross(face.Right, face.Up) + face.Forward).Length() < 1e-6;
                Check($"1 face table {face.File}", ortho, "forward/right/up are square to each other and not mirrored");
            }
            {
                var p = Blank();
                p.Sun = new SunSettings { Enabled = true, Yaw = 0, Pitch = 0, Size = 5, Color = "#ffffff", GlowSize = 1, GlowStrength = 0 };
                foreach (double fov in new[] { 70.0, 40.0 })
                {
                    const int W = 1280, H = 720;
                    var img = await Shot(p, 0, 0, fov, W, H);
                    int minX = W, maxX = -1, minY = H, maxY = -1;
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                            if (img[(y * W + x) * 4] > 128) { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); }
                    int bw = maxX - minX + 1, bh = maxY - minY + 1;
                    double expect = Math.Tan(5 * Math.PI / 180) / Math.Tan(fov * Math.PI / 360) * H;
                    Check($"1 no stretching, fov {fov:0}", Math.Abs(bw - bh) <= 2 && Math.Abs(bw - expect) <= 3,
                        $"a 5 degree disc at the centre of a 1280x720 view is {bw} x {bh} px, expected {F(expect)}");
                }
            }

            // ---------------------------------------------------------------- step 2: stars
            {
                var s = new StarSettings { Count = 20000, Clustering = 0.4 };
                var a = Stars.Generate(s, 1234);
                var b = Stars.Generate(s, 1234);
                var c = Stars.Generate(s, 1235);
                Check("2 same seed, same stars", a.AsSpan().SequenceEqual(b), "two generations with seed 1234 are identical");
                Check("2 other seed, other stars", !a.AsSpan().SequenceEqual(c), "seed 1235 gives a different list");
                var small = Stars.Generate(new StarSettings { Count = 500, Clustering = 0.4 }, 1234);
                Check("2 raising the count keeps the old stars", a.AsSpan(0, small.Length).SequenceEqual(small), "the first 500 of 20,000 equal a 500-star sky");
                double minRad = double.MaxValue;
                for (int i = 3; i < a.Length; i += Stars.FloatsPerStar) minRad = Math.Min(minRad, a[i]);
                Check("2 star size floor", minRad >= Stars.PixelAt1024 * 0.999, $"smallest star radius is {F(minRad / Stars.PixelAt1024)} px at 1024 px per face");

                var p = Examples.ColdStarfield();
                p.Stars.Count = 20000;
                var i1 = await Shot(p, 10, 5, 70, 960, 540);
                var other = Examples.RingedPlanet();
                await Shot(other, 0, 0, 70, 960, 540);            // something else in between, like a reload
                var i2 = await Shot(p, 10, 5, 70, 960, 540);
                Check("2 identical picture after reload", i1.AsSpan().SequenceEqual(i2), "same seed and settings give the same pixels");
                ImageIO.WritePng(Path.Combine(outDir, "step2_stars_20000.png"), i1, 960, 540);

                {
                    var blank = Blank();
                    var st0 = Blank(); st0.Stars = new StarSettings { Count = 20000 };
                    var neb1 = Blank(); neb1.Nebulae[0].Enabled = true;
                    log.AppendLine($"       timing blank 1080p: {F(await Gl(r => r.TimeFrames(blank, 1920, 1080, 20)))} ms");
                    log.AppendLine($"       timing stars 20000 1080p: {F(await Gl(r => r.TimeFrames(st0, 1920, 1080, 20)))} ms");
                    log.AppendLine($"       timing stars 20000 480x270: {F(await Gl(r => r.TimeFrames(st0, 480, 270, 20)))} ms");
                    log.AppendLine($"       timing 1 nebula 1080p: {F(await Gl(r => r.TimeFrames(neb1, 1920, 1080, 20)))} ms");
                    log.AppendLine($"       timing 1 nebula 480x270: {F(await Gl(r => r.TimeFrames(neb1, 480, 270, 20)))} ms");
                }
                var heavy = Examples.ColourfulNebula();
                heavy.Stars.Count = 20000;
                double msStars = await Gl(r => r.TimeFrames(p, 1920, 1080, 120));
                double msHeavy = await Gl(r => r.TimeFrames(heavy, 1920, 1080, 120));
                Check("2 redraw speed, 20,000 stars", msStars < 16.7, $"{F(msStars)} ms per frame at 1920x1080 (stars only)");
                Check("2 redraw speed, 20,000 stars + 3 nebulae", msHeavy < 33.4, $"{F(msHeavy)} ms per frame at 1920x1080");
            }

            // ---------------------------------------------------------------- step 3: nebula fluidity
            {
                var p = Blank();
                p.Seed = 5;
                p.Nebulae[0] = new NebulaSettings { Enabled = true, Color1 = "#8a2fa0", Color2 = "#2a6fd0", Density = 0.6, Scale = 2.2, Softness = 0.5, Detail = 6, Strength = 1.0 };
                double worst = 0, least = double.MaxValue;
                byte[]? prev = null;
                for (int k = 0; k <= 50; k++)
                {
                    p.Nebulae[0].Fluidity = k / 50.0;
                    var img = await Shot(p, 0, 10, 70, 480, 270);
                    if (k % 25 == 0) ImageIO.WritePng(Path.Combine(outDir, $"step3_fluidity_{k * 2:000}.png"), await Shot(p, 0, 10, 70, 960, 540), 960, 540);
                    if (prev != null) { double d = MeanDiff(prev, img); worst = Math.Max(worst, d); least = Math.Min(least, d); }
                    prev = img;
                }
                Check("3 fluidity is smooth", worst < 8 && least > 0.01,
                    $"moving the slider in 50 small steps changes the picture by {F(least)} to {F(worst)} (of 255) per step: no jumps, no dead zone");
            }

            // ---------------------------------------------------------------- step 4: sun and planets
            {
                int n = 0, good = 0;
                double worstCos = 1;
                var suns = new (double Yaw, double Pitch)[] { (60, 20), (-70, -30), (10, 75), (150, 10), (-120, 40), (200, -60) };
                var spots = new (double Yaw, double Pitch)[] { (0, 0), (90, 30), (-45, -50), (180, 70) };
                foreach (var spot in spots)
                    foreach (var sun in suns)
                    {
                        var p = Blank();
                        p.Sun = new SunSettings { Enabled = false, Yaw = sun.Yaw, Pitch = sun.Pitch };
                        p.Planets.Bodies.Add(new PlanetBody { Yaw = spot.Yaw, Pitch = spot.Pitch, Size = 10, ColorA = "#ffffff", ColorB = "#ffffff", RimStrength = 0 });
                        const int N = 256;
                        var img = await Shot(p, spot.Yaw, spot.Pitch, 40, N, N);
                        double sx = 0, sy = 0, sw = 0;
                        for (int y = 0; y < N; y++)
                            for (int x = 0; x < N; x++)
                            {
                                double l = img[(y * N + x) * 4];
                                sx += l * (x + 0.5 - N / 2.0); sy += l * (N / 2.0 - (y + 0.5)); sw += l;
                            }
                        Camera.Basis(spot.Yaw, spot.Pitch, out var f, out var rt, out var up);
                        var S = Camera.Dir(sun.Yaw, sun.Pitch);
                        double ex = Vector3.Dot(S, rt), ey = Vector3.Dot(S, up), el = Math.Sqrt(ex * ex + ey * ey);
                        if (el < 0.25 || sw < 1) continue;   // sun almost straight ahead or behind: no sideways lit side to measure
                        double cl = Math.Sqrt(sx * sx + sy * sy);
                        double cos = cl < 1e-9 ? -1 : (sx * ex + sy * ey) / (cl * el);
                        n++;
                        if (cos > 0.97) good++;
                        worstCos = Math.Min(worstCos, cos);
                    }
                Check("4 lit side faces the sun", n > 10 && good == n, $"{good} of {n} planet/sun pairs; worst match {F(worstCos)} (1 = exactly toward the sun)");
            }
            {
                // Rings: compare a picture with and without the ring against an independent CPU calculation of what hides what.
                var p = Blank();
                p.Sun = new SunSettings { Enabled = false, Yaw = 170, Pitch = 20 };   // light from behind the viewer
                var body = new PlanetBody { Yaw = 20, Pitch = 10, Size = 8, ColorA = "#3060c0", ColorB = "#3060c0", RimStrength = 0, Ring = true, RingColor = "#ffd040", RingTilt = 25, RingOpening = 22, RingWidth = 0.9 };
                p.Planets.Bodies.Add(body);
                const int N = 512;
                const double fov = 40;
                var withRing = await Shot(p, 20, 10, fov, N, N);
                ImageIO.WritePng(Path.Combine(outDir, "step4_ring.png"), withRing, N, N);
                body.Ring = false;
                var noRing = await Shot(p, 20, 10, fov, N, N);
                body.Ring = true;

                Camera.Basis(20, 10, out var f, out var rt, out var up);
                var c = Camera.Dir(body.Yaw, body.Pitch);
                var ax = Planets.Axis(body);
                var e1 = Vector3.Normalize(Vector3.Cross(ax, f));
                var e2 = Vector3.Cross(ax, e1);
                double al = body.Size * Math.PI / 180, R = Math.Sin(al), tan = Math.Tan(fov * Math.PI / 360);
                int front = 0, frontOk = 0, hidden = 0, hiddenOk = 0;
                foreach (double rho in new[] { 1.55, 1.8, 2.05 })
                    for (int k = 0; k < 180; k++)
                    {
                        double th = k * 2 * Math.PI / 180;
                        var q = c + (float)(R * rho) * ((float)Math.Cos(th) * e1 + (float)Math.Sin(th) * e2);
                        var dq = Vector3.Normalize(q);
                        double ang = Math.Acos(Math.Clamp(Vector3.Dot(dq, c), -1, 1));
                        if (Math.Abs(ang - al) < al * 0.08) continue;   // too close to the planet's edge to call
                        double b = Vector3.Dot(dq, c), disc = b * b - (1 - R * R);
                        bool behind = disc > 0 && b - Math.Sqrt(disc) < q.Length();
                        double z = Vector3.Dot(q, f);
                        int x = (int)Math.Floor((Vector3.Dot(q, rt) / z / tan + 1) / 2 * N);
                        int y = (int)Math.Floor((1 - Vector3.Dot(q, up) / z / tan) / 2 * N);
                        if (x < 0 || y < 0 || x >= N || y >= N) continue;
                        int o = (y * N + x) * 4;
                        int diff = Math.Abs(withRing[o] - noRing[o]) + Math.Abs(withRing[o + 1] - noRing[o + 1]) + Math.Abs(withRing[o + 2] - noRing[o + 2]);
                        if (behind) { hidden++; if (diff <= 2) hiddenOk++; }
                        else { front++; if (diff > 12) frontOk++; }
                    }
                Check("4 ring passes behind the planet", hidden > 20 && hiddenOk == hidden, $"{hiddenOk} of {hidden} ring points behind the planet are hidden");
                Check("4 ring passes in front of the planet", front > 100 && frontOk >= front * 0.97, $"{frontOk} of {front} ring points in front (or beside) are drawn");
            }

            // ---------------------------------------------------------------- step 5: export
            {
                var p = Examples.RingedPlanet();
                p.Name = "SelfTest Sky";
                p.Nebulae[1] = new NebulaSettings { Enabled = true, Color1 = "#a03a1f", Color2 = "#d0a040", Density = 0.55, Scale = 2.6, Fluidity = 0.6, Strength = 0.7 };
                p.Planets.Bodies[0].Yaw = 45; p.Planets.Bodies[0].Pitch = 34;     // the ringed planet sits on a cube corner (3 faces meet)
                p.Planets.Bodies[1].Yaw = 0; p.Planets.Bodies[1].Pitch = 45;      // a moon across the south/up edge
                p.Sun.Yaw = -90; p.Sun.Pitch = 0;                                 // the sun in the middle of the east face...
                p.Sun.Yaw = -45;                                                  // ...moved onto the south/east edge

                var star = ShapeFactory.Make("Star (5 points)", 1);
                star.Yaw = 135; star.Pitch = 35; star.Size = 14; star.Fill = 5; star.Border = 4; star.Glow = 0.6;   // on the west/north/up corner
                var hole = ShapeFactory.Make("Circle", 1);
                hole.Yaw = 90; hole.Pitch = -45; hole.Size = 16; hole.Fill = 10; hole.Border = 0; hole.Glow = 0;     // across the west/down edge
                var hex = ShapeFactory.Make("Hexagon", 1);
                hex.Yaw = 180; hex.Pitch = 0; hex.Size = 12; hex.Fill = 4; hex.Border = 7; hex.Wobble = 0.4; hex.BehindPlanets = true;
                p.Shapes.Items.AddRange(new[] { star, hole, hex });
                p.Models.Items.Add(new SkyModel { Kind = "Triad", Yaw = -135, Pitch = -35, Size = 14 });           // on the east/north/down corner
                p.Models.Items.Add(new SkyModel { Kind = "Convergence", Yaw = -90, Pitch = 45, Size = 12 });       // across the east/up edge
                p.Stars.Sparkle = 0.6; p.Sun.Rays = 8; p.Background.HorizonGlow = 0.3; p.Nebulae[0].Style = 1;

                string dir = await Exporter.Export(p, sky, outDir);
                var faces = new byte[6][];
                int N = 0;
                bool filesOk = true;
                for (int i = 0; i < 6; i++)
                {
                    string path = Path.Combine(dir, $"panorama_{i}.png");
                    var (rgba, w, h, opaque) = ImageIO.ReadPng(path);
                    faces[i] = rgba; N = w;
                    filesOk &= w == 1024 && h == 1024 && opaque && File.Exists(Path.Combine(dir, "test", $"panorama_{i}.png"));
                }
                filesOk &= File.Exists(Path.Combine(dir, "sky.json"));
                Check("5 export files", filesOk, "six 1024 x 1024 opaque PNGs, sky.json and the test set are on disk");
                Check("5 sky.json reloads", PresetIO.ToJson(PresetIO.FromJson(File.ReadAllText(Path.Combine(dir, "sky.json")))) == PresetIO.ToJson(p), "the exported preset equals the one that was exported");

                // 5a: put the six files back on a cube and compare with the live preview camera.
                foreach (var (yaw, pitch, label) in new[] { (35.0, 25.0, "corner"), (-45.0, 5.0, "sun"), (120.0, -60.0, "down"), (10.0, 80.0, "up"), (135.0, 30.0, "shapes"), (-110.0, 0.0, "objects") })
                {
                    const int W = 1600, H = 900;
                    const double fov = 70;
                    var live = await Shot(p, yaw, pitch, fov, W, H);
                    var cube = new byte[W * H * 4];
                    Camera.Basis(yaw, pitch, out var f, out var rt, out var up);
                    double tanV = Math.Tan(fov * Math.PI / 360), tanH = tanV * W / H;
                    Parallel.For(0, H, y =>
                    {
                        Span<double> px = stackalloc double[3];
                        for (int x = 0; x < W; x++)
                        {
                            double s = (x + 0.5) / W * 2 - 1, t = 1 - (y + 0.5) / H * 2;
                            var d = Vector3.Normalize(f + (float)(s * tanH) * rt + (float)(t * tanV) * up);
                            Sample(faces, N, d, px);
                            int o = (y * W + x) * 4;
                            cube[o] = (byte)Math.Round(px[0]); cube[o + 1] = (byte)Math.Round(px[1]); cube[o + 2] = (byte)Math.Round(px[2]); cube[o + 3] = 255;
                        }
                    });
                    double mean = MeanDiff(live, cube);
                    double far = FractionOver(live, cube, 40);
                    ImageIO.WritePng(Path.Combine(outDir, $"step5_live_{label}.png"), live, W, H);
                    ImageIO.WritePng(Path.Combine(outDir, $"step5_cube_{label}.png"), cube, W, H);
                    Check($"5 exported cube matches the preview ({label})", mean < 2.0 && far < 0.004,
                        $"average difference {F(mean)} of 255; {F(far * 100)}% of pixels differ clearly (star and edge resampling)");
                }

                // 5b: seams. Step one pixel across every face edge and compare with ordinary neighbours inside the face.
                double inside = 0; long insideN = 0;
                for (int i = 0; i < 6; i++)
                    for (int y = 0; y < N; y += 3)
                        for (int x = 0; x < N - 1; x += 3)
                        {
                            int o = (y * N + x) * 4;
                            inside += Math.Abs(faces[i][o] - faces[i][o + 4]) + Math.Abs(faces[i][o + 1] - faces[i][o + 5]) + Math.Abs(faces[i][o + 2] - faces[i][o + 6]);
                            insideN += 3;
                        }
                inside /= insideN;
                double worstSeam = 0;
                string worstName = "";
                Span<double> smp = stackalloc double[3];
                for (int i = 0; i < 6; i++)
                    for (int edge = 0; edge < 4; edge++)
                    {
                        double sum = 0; int other = -1;
                        for (int k = 0; k < N; k++)
                        {
                            double along = (k + 0.5) / N * 2 - 1, inP = 1 - 1.0 / N, outP = 1 + 1.0 / N;
                            (double s, double t, double so, double to) = edge switch
                            {
                                0 => (inP, along, outP, along),      // right edge
                                1 => (-inP, along, -outP, along),    // left edge
                                2 => (along, inP, along, outP),      // top edge
                                _ => (along, -inP, along, -outP),    // bottom edge
                            };
                            int x = (int)((s + 1) / 2 * N), y = (int)((1 - t) / 2 * N);
                            int o = (y * N + x) * 4;
                            var dOut = Faces.Direction(Faces.Table[i], so, to);
                            other = Faces.Lookup(dOut).Face;
                            Sample(faces, N, dOut, smp);
                            sum += Math.Abs(faces[i][o] - smp[0]) + Math.Abs(faces[i][o + 1] - smp[1]) + Math.Abs(faces[i][o + 2] - smp[2]);
                        }
                        double seam = sum / (N * 3);
                        if (seam > worstSeam) { worstSeam = seam; worstName = $"{Faces.Table[i].Label} to {Faces.Table[other].Label}"; }
                        log.AppendLine($"       seam {Faces.Table[i].Label,-5} edge {edge} -> {Faces.Table[other].Label,-5}: {F(seam)}");
                    }
                Check("5 no visible seams", worstSeam <= inside * 1.5 + 0.5,
                    $"worst edge ({worstName}) differs by {F(worstSeam)} across the seam; neighbouring pixels inside faces differ by {F(inside)}");
            }

            // ---------------------------------------------------------------- step 6: presets
            {
                var p = Examples.StrangeSky();
                p.Nebulae[1] = Examples.ColourfulNebula().Nebulae[0];
                p.Planets.Bodies.Add(Planets.RandomBody(p, 0));
                p.Stars.MinSize = 1.2345678901234; p.Nebulae[0].Fluidity = 1.0 / 3.0;
                string path = Path.Combine(outDir, "preset_roundtrip.json");
                string saved = PresetIO.ToJson(p);
                File.WriteAllText(path, saved);
                var before = await Shot(p, 30, 20, 70, 640, 360);

                p.Seed++; p.Stars.Count = 10; p.Nebulae[0].Color1 = "#ffffff"; p.Background.Top = "#ff0000"; p.Planets.Bodies.Clear(); p.Shapes.Items.RemoveAt(0); p.Models.Items[0].Kind = "Comet";
                var changed = await Shot(p, 30, 20, 70, 640, 360);

                var loaded = PresetIO.FromJson(File.ReadAllText(path));
                var after = await Shot(loaded, 30, 20, 70, 640, 360);
                Check("6 load restores every setting", PresetIO.ToJson(loaded) == saved, "saved and reloaded presets are identical, value for value");
                Check("6 the sky returns exactly", before.AsSpan().SequenceEqual(after) && !before.AsSpan().SequenceEqual(changed),
                    "the picture after loading is pixel-identical to the one saved (and the changed one was different)");

                for (int i = 0; i < Examples.All.Length; i++)
                {
                    var ex = Examples.All[i].Make();
                    var img = await Shot(ex, i == 2 ? 14 : i == 3 ? 5 : 20, 12, i == 3 ? 100 : 70, 1280, 720);
                    ImageIO.WritePng(Path.Combine(outDir, $"step6_example_{i + 1}.png"), img, 1280, 720);
                    bool round = PresetIO.ToJson(PresetIO.FromJson(PresetIO.ToJson(ex))) == PresetIO.ToJson(ex);
                    Check($"6 example preset \"{Examples.All[i].Name}\"", round && MeanDiff(img, new byte[img.Length]) > 1, "loads and draws something");
                }
            }

            // ---------------------------------------------------------------- step 7: mouse (acts through the same code the real mouse uses)
            {
                await Task.Delay(300);
                var size = win.PreviewSize;
                double Ang(Vector3 a, Vector3 b) => Math.Acos(Math.Clamp(Vector3.Dot(a, b), -1f, 1f)) * 180 / Math.PI;

                win.TestLoad(Examples.RingedPlanet());
                var body = win.Current.Planets.Bodies[0];
                var at = win.TestScreenAt(Camera.Dir(body.Yaw, body.Pitch))!.Value;
                var to = new Avalonia.Point(at.X - 260, at.Y + 150);
                win.TestPress(at);
                for (int k = 1; k <= 10; k++) win.TestMove(new Avalonia.Point(at.X + (to.X - at.X) * k / 10, at.Y + (to.Y - at.Y) * k / 10));
                win.TestRelease();
                double miss = Ang(Camera.Dir(body.Yaw, body.Pitch), win.TestDirAt(to));
                Check("7 dragging a planet moves it", win.SelectedKey == "Planet 1" && miss < 0.3 && win.TestCameraYaw == 0,
                    $"the planet followed the mouse to within {F(miss)} degrees; the view did not turn");

                double before = body.Size;
                win.TestWheel(1, true, false);
                Check("7 Ctrl+scroll resizes the selected planet", Math.Abs(win.Current.Planets.Bodies[0].Size - before * 1.08) < 0.02, $"size {F(before)} -> {F(win.Current.Planets.Bodies[0].Size)}");

                var sunDir = Camera.Dir(win.Current.Sun.Yaw, win.Current.Sun.Pitch);
                var sunAt = win.TestScreenAt(sunDir);
                if (sunAt != null)
                {
                    win.TestPress(sunAt.Value); win.TestMove(new Avalonia.Point(sunAt.Value.X + 90, sunAt.Value.Y + 40)); win.TestRelease();
                    Check("7 dragging the sun moves it", win.SelectedKey == "Sun" && Ang(sunDir, Camera.Dir(win.Current.Sun.Yaw, win.Current.Sun.Pitch)) > 2, "the sun moved and is selected");
                }

                var (py, pp) = (win.Current.Planets.Bodies[0].Yaw, win.Current.Planets.Bodies[0].Pitch);
                var empty = new Avalonia.Point(size.Width * 0.5, size.Height * 0.93);
                win.TestPress(empty); win.TestMove(new Avalonia.Point(empty.X + 150, empty.Y)); win.TestRelease();
                Check("7 dragging empty sky looks around", win.SelectedKey == null && Math.Abs(win.TestCameraYaw) > 3 && win.Current.Planets.Bodies[0].Yaw == py && win.Current.Planets.Bodies[0].Pitch == pp,
                    $"the view turned {F(Math.Abs(win.TestCameraYaw))} degrees, nothing moved, nothing selected");

                win.TestLoad(Examples.ColdStarfield());
                win.TestDrawMode(true);
                double cx = size.Width / 2, cy = size.Height / 2, rad = Math.Min(size.Width, size.Height) * 0.2;
                win.TestPress(new Avalonia.Point(cx + rad, cy));
                for (int k = 1; k < 60; k++) win.TestMove(new Avalonia.Point(cx + rad * Math.Cos(k * 6.2832 / 60), cy + rad * Math.Sin(k * 6.2832 / 60)));
                win.TestRelease();
                var shapes = win.Current.Shapes.Items;
                double expect = Math.Atan(rad / (size.Height / 2) * Math.Tan(35 * Math.PI / 180)) * 180 / Math.PI;
                bool drawn = shapes.Count == 1 && shapes[0].Kind == "Drawn" && shapes[0].Points.Count == 64
                             && Math.Abs(shapes[0].Size - expect) < expect * 0.08 && Ang(Camera.Dir(shapes[0].Yaw, shapes[0].Pitch), Camera.Dir(0, 0)) < 1.5;
                Check("7 drawing an outline makes a shape", drawn && win.SelectedKey == "Shape 1",
                    shapes.Count == 1 ? $"a drawn circle became a 32-corner shape, size {F(shapes[0].Size)} degrees (expected about {F(expect)}), where it was drawn" : $"{shapes.Count} shapes");
                ImageIO.WritePng(Path.Combine(outDir, "step7_drawn_shape.png"), await Shot(win.Current, 0, 0, 70, 960, 540), 960, 540);

                var strange = Examples.StrangeSky();
                win.TestLoad(strange);
                string look0 = PresetIO.ToJson(win.Current);
                var places = win.Current.Shapes.Items.Select(x => (x.Yaw, x.Pitch, x.Size)).Concat(win.Current.Planets.Bodies.Select(x => (x.Yaw, x.Pitch, x.Size))).ToArray();
                Randomiser.Apply(win.Current, new Random(5));
                var places2 = win.Current.Shapes.Items.Select(x => (x.Yaw, x.Pitch, x.Size)).Concat(win.Current.Planets.Bodies.Select(x => (x.Yaw, x.Pitch, x.Size))).ToArray();
                Check("7 Random look changes colours, keeps places", PresetIO.ToJson(win.Current) != look0 && places.SequenceEqual(places2), "settings changed; every position and size stayed");
                ImageIO.WritePng(Path.Combine(outDir, "step7_random_look.png"), await Shot(win.Current, 5, 12, 100, 1280, 720), 1280, 720);
            }
        }
        catch (Exception ex)
        {
            all = false;
            log.AppendLine("[FAIL] stopped by an error: " + ex);
        }

        try { log.AppendLine().Append(await Gl(r => r.BuildLog.ToString())); } catch { }
        log.Insert(0, (all ? "ALL CHECKS PASSED" : "SOME CHECKS FAILED") + Environment.NewLine + Environment.NewLine);
        File.WriteAllText(Path.Combine(outDir, "report.txt"), log.ToString());
        return all;
    }

    static SkyPreset Blank()
    {
        var p = new SkyPreset { Seed = 3 };
        p.Background = new BackgroundSettings { Top = "#000000", Bottom = "#000000" };
        p.Stars.Enabled = false;
        return p;
    }

    /// <summary>Average absolute difference per colour channel, 0..255.</summary>
    static double MeanDiff(byte[] a, byte[] b)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i += 4)
            sum += Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]);
        return sum / (a.Length / 4 * 3.0);
    }

    static double FractionOver(byte[] a, byte[] b, int limit)
    {
        long n = 0;
        for (int i = 0; i < a.Length; i += 4)
            if (Math.Max(Math.Abs(a[i] - b[i]), Math.Max(Math.Abs(a[i + 1] - b[i + 1]), Math.Abs(a[i + 2] - b[i + 2]))) > limit) n++;
        return n / (a.Length / 4.0);
    }

    /// <summary>Looks a direction up on the exported cube (smooth blend of the four nearest pixels of that face).</summary>
    static void Sample(byte[][] faces, int n, Vector3 d, Span<double> rgb)
    {
        var (fi, s, t) = Faces.Lookup(d);
        double fx = Math.Clamp((s + 1) / 2 * n - 0.5, 0, n - 1), fy = Math.Clamp((1 - t) / 2 * n - 0.5, 0, n - 1);
        int x0 = (int)fx, y0 = (int)fy, x1 = Math.Min(x0 + 1, n - 1), y1 = Math.Min(y0 + 1, n - 1);
        double ax = fx - x0, ay = fy - y0;
        var img = faces[fi];
        for (int c = 0; c < 3; c++)
        {
            double top = img[(y0 * n + x0) * 4 + c] * (1 - ax) + img[(y0 * n + x1) * 4 + c] * ax;
            double bot = img[(y1 * n + x0) * 4 + c] * (1 - ax) + img[(y1 * n + x1) * 4 + c] * ax;
            rgb[c] = top * (1 - ay) + bot * ay;
        }
    }
}
