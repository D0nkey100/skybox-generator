using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Rendering;

namespace SkyboxGenerator;

/// <summary>
/// Colour wheel: hue around the circle, white at the centre, full colour at the rim.
/// The strip beside it runs from the chosen colour down to black.
/// </summary>
internal sealed class ColorWheel : Control, ICustomHitTest
{
    const int Wheel = 190, Gap = 12, Strip = 24;
    static WriteableBitmap? _disc;

    public double Hue, Sat, Val = 1;
    public event Action? Picked;
    int _dragging;   // 0 none, 1 wheel, 2 strip

    public ColorWheel()
    {
        Width = Wheel + Gap + Strip;
        Height = Wheel;
        Cursor = new Cursor(StandardCursorType.Cross);
    }

    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    static unsafe WriteableBitmap Disc()
    {
        if (_disc != null) return _disc;
        var bmp = new WriteableBitmap(new PixelSize(Wheel, Wheel), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var fb = bmp.Lock())
        {
            double c = (Wheel - 1) / 2.0, rad = Wheel / 2.0 - 1;
            for (int y = 0; y < Wheel; y++)
            {
                byte* row = (byte*)fb.Address + y * fb.RowBytes;
                for (int x = 0; x < Wheel; x++)
                {
                    double dx = x - c, dy = y - c, d = Math.Sqrt(dx * dx + dy * dy);
                    double a = Math.Clamp(rad - d + 0.5, 0, 1);   // soft rim
                    double h = (Math.Atan2(-dy, dx) * 180 / Math.PI + 360) % 360;
                    var rgb = new HsvColor(1, h, Math.Min(d / rad, 1), 1).ToRgb();
                    row[x * 4] = (byte)(rgb.B * a); row[x * 4 + 1] = (byte)(rgb.G * a); row[x * 4 + 2] = (byte)(rgb.R * a); row[x * 4 + 3] = (byte)(255 * a);
                }
            }
        }
        return _disc = bmp;
    }

    public override void Render(DrawingContext ctx)
    {
        var wheel = new Rect(0, 0, Wheel, Wheel);
        ctx.DrawImage(Disc(), wheel);
        // Darken the whole wheel as brightness drops, so it always shows the colours you can reach.
        ctx.DrawEllipse(new SolidColorBrush(Colors.Black, 1 - Val), null, wheel.Center, Wheel / 2.0 - 1, Wheel / 2.0 - 1);

        double ang = Hue * Math.PI / 180, r = Sat * (Wheel / 2.0 - 1);
        var mark = new Point(wheel.Center.X + r * Math.Cos(ang), wheel.Center.Y - r * Math.Sin(ang));
        ctx.DrawEllipse(null, new Pen(Brushes.Black, 3), mark, 6, 6);
        ctx.DrawEllipse(null, new Pen(Brushes.White, 1.5), mark, 6, 6);

        var strip = new Rect(Wheel + Gap, 0, Strip, Wheel);
        var full = new HsvColor(1, Hue, Sat, 1).ToRgb();
        var grad = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(full, 0), new GradientStop(Colors.Black, 1) },
        };
        ctx.DrawRectangle(grad, new Pen(Brushes.Gray, 1), strip, 4, 4);
        double y = (1 - Val) * Wheel;
        ctx.DrawRectangle(null, new Pen(Brushes.White, 2), new Rect(strip.X - 2, Math.Clamp(y - 3, 0, Wheel - 6), Strip + 4, 6), 2, 2);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var p = e.GetPosition(this);
        _dragging = p.X > Wheel + Gap / 2.0 ? 2 : 1;
        e.Pointer.Capture(this);
        Pick(p);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (_dragging != 0) Pick(e.GetPosition(this));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        _dragging = 0;
        e.Pointer.Capture(null);
    }

    void Pick(Point p)
    {
        if (_dragging == 2) Val = Math.Clamp(1 - p.Y / Wheel, 0, 1);
        else
        {
            double c = Wheel / 2.0, dx = p.X - c, dy = p.Y - c;
            Hue = (Math.Atan2(-dy, dx) * 180 / Math.PI + 360) % 360;
            Sat = Math.Clamp(Math.Sqrt(dx * dx + dy * dy) / (c - 1), 0, 1);
        }
        InvalidateVisual();
        Picked?.Invoke();
    }
}

internal static class ColorPicker
{
    /// <summary>The pop-up for one colour: wheel, then hue/saturation/brightness and red/green/blue sliders, then the hex code.</summary>
    public static Control Build(Color start, Action<Color> apply)
    {
        var wheel = new ColorWheel();
        var preview = new Border { Height = 22, CornerRadius = new CornerRadius(4), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
        var hexBox = new TextBox { Width = 110 };
        Slider S(double max) => new() { Minimum = 0, Maximum = max, Width = 170, Margin = new Thickness(4, -8) };
        Slider hue = S(360), sat = S(1), val = S(1), red = S(255), green = S(255), blue = S(255);
        bool busy = false;

        void Show(Color c, HsvColor hsv, bool fromHsv)
        {
            busy = true;
            wheel.Hue = hsv.H; wheel.Sat = hsv.S; wheel.Val = hsv.V;
            wheel.InvalidateVisual();
            hue.Value = hsv.H; sat.Value = hsv.S; val.Value = hsv.V;
            red.Value = c.R; green.Value = c.G; blue.Value = c.B;
            hexBox.Text = $"#{c.R:x2}{c.G:x2}{c.B:x2}";
            preview.Background = new SolidColorBrush(c);
            busy = false;
        }

        void FromHsv(double h, double s, double v)
        {
            var hsv = new HsvColor(1, h, s, v);
            var c = hsv.ToRgb();
            Show(c, hsv, true);
            apply(c);
        }

        void FromRgb(Color c)
        {
            var hsv = c.ToHsv();
            // Grey and black have no hue of their own: keep the one already chosen.
            if (hsv.S < 0.001 || hsv.V < 0.001) hsv = new HsvColor(1, wheel.Hue, hsv.V < 0.001 ? wheel.Sat : hsv.S, hsv.V);
            Show(c, hsv, false);
            apply(c);
        }

        wheel.Picked += () => { if (!busy) FromHsv(wheel.Hue, wheel.Sat, wheel.Val); };
        foreach (var sl in new[] { hue, sat, val })
            sl.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty && !busy) FromHsv(hue.Value, sat.Value, val.Value); };
        foreach (var sl in new[] { red, green, blue })
            sl.PropertyChanged += (_, e) =>
            {
                if (e.Property == RangeBase.ValueProperty && !busy)
                    FromRgb(Color.FromRgb((byte)Math.Round(red.Value), (byte)Math.Round(green.Value), (byte)Math.Round(blue.Value)));
            };
        void Hex()
        {
            string t = (hexBox.Text ?? "").Trim();
            if (!t.StartsWith('#')) t = "#" + t;
            if (t.Length == 7 && Color.TryParse(t, out var c)) FromRgb(c);
        }
        hexBox.LostFocus += (_, _) => Hex();
        hexBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) Hex(); };

        var panel = new StackPanel { Spacing = 4, Margin = new Thickness(6) };
        panel.Children.Add(wheel);
        panel.Children.Add(preview);
        Control Line(string label, Slider s)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("78,*"), MinHeight = 26 };
            g.Children.Add(new TextBlock { Text = label, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(s, 1);
            g.Children.Add(s);
            return g;
        }
        panel.Children.Add(Line("Hue", hue));
        panel.Children.Add(Line("Saturation", sat));
        panel.Children.Add(Line("Brightness", val));
        panel.Children.Add(Line("Red", red));
        panel.Children.Add(Line("Green", green));
        panel.Children.Add(Line("Blue", blue));
        var hexRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        hexRow.Children.Add(new TextBlock { Text = "Hex code", FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        hexRow.Children.Add(hexBox);
        panel.Children.Add(hexRow);

        Show(start, start.ToHsv(), false);
        return panel;
    }
}

/// <summary>Things the program remembers between runs (not part of a sky).</summary>
internal sealed class AppSettings
{
    public string? ExportFolder { get; set; }

    static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SkyboxGenerator", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return System.Text.Json.JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch { /* a broken settings file just means starting fresh */ }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, System.Text.Json.JsonSerializer.Serialize(this, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* not being able to remember the folder is not worth stopping for */ }
    }
}
