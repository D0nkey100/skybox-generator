using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace SkyboxGenerator;

/// <summary>The settings panel on the right: one section per layer.</summary>
internal sealed partial class MainWindow
{
    void RebuildSide()
    {
        _side.Children.Clear();

        var bg = _p.Background;
        _side.Children.Add(Section("Background", () => bg.Enabled, v => bg.Enabled = v, b =>
        {
            ColorRow(b, "Top colour", () => bg.Top, v => bg.Top = v);
            ColorRow(b, "Bottom colour", () => bg.Bottom, v => bg.Bottom = v);
            SliderRow(b, "Blend sharpness", 1, 12, () => bg.Sharpness, v => bg.Sharpness = v);
            CheckRow(b, "Use a middle colour", () => bg.UseMiddle, v => bg.UseMiddle = v);
            ColorRow(b, "Middle colour", () => bg.Middle, v => bg.Middle = v);
            SliderRow(b, "Horizon glow", 0, 1, () => bg.HorizonGlow, v => bg.HorizonGlow = v);
            ColorRow(b, "Horizon colour", () => bg.HorizonColor, v => bg.HorizonColor = v);
        }));

        var s = _p.Stars;
        _side.Children.Add(Section("Stars", () => s.Enabled, v => s.Enabled = v, b =>
        {
            SliderRow(b, "Count", 0, 20000, () => s.Count, v => s.Count = (int)v, "0", true);
            SliderRow(b, "Smallest size", 1, 4, () => s.MinSize, v => s.MinSize = v);
            SliderRow(b, "Largest size", 1, 8, () => s.MaxSize, v => s.MaxSize = v);
            SliderRow(b, "Brightness", 0, 2, () => s.Brightness, v => s.Brightness = v);
            SliderRow(b, "Dim vs bright", 0, 1, () => s.BrightnessSpread, v => s.BrightnessSpread = v);
            SliderRow(b, "Sparkle", 0, 1, () => s.Sparkle, v => s.Sparkle = v);
            SliderRow(b, "Coolest colour", -1, 1, () => s.ColorMin, v => s.ColorMin = v);
            SliderRow(b, "Warmest colour", -1, 1, () => s.ColorMax, v => s.ColorMax = v);
            SliderRow(b, "Colour strength", 0, 1, () => s.ColorStrength, v => s.ColorStrength = v);
            SliderRow(b, "Clustering", 0, 1, () => s.Clustering, v => s.Clustering = v);
            SliderRow(b, "Band axis yaw", -180, 180, () => s.BandYaw, v => s.BandYaw = v, "0");
            SliderRow(b, "Band axis pitch", -90, 90, () => s.BandPitch, v => s.BandPitch = v, "0");
            SliderRow(b, "Band width", 2, 45, () => s.BandWidth, v => s.BandWidth = v, "0.0");
        }));

        for (int i = 0; i < _p.Nebulae.Count; i++)
        {
            var n = _p.Nebulae[i];
            _side.Children.Add(Section("Nebula " + (i + 1), () => n.Enabled, v => n.Enabled = v, b =>
            {
                ChoiceRow(b, "Style", NebulaSettings.StyleNames, () => n.Style, v => n.Style = v);
                ColorRow(b, "Colour 1", () => n.Color1, v => n.Color1 = v);
                ColorRow(b, "Colour 2", () => n.Color2, v => n.Color2 = v);
                CheckRow(b, "Use a third colour (bright cores)", () => n.UseThirdColor, v => n.UseThirdColor = v);
                ColorRow(b, "Colour 3", () => n.Color3, v => n.Color3 = v);
                SliderRow(b, "Density", 0, 1, () => n.Density, v => n.Density = v);
                SliderRow(b, "Scale", 0.5, 8, () => n.Scale, v => n.Scale = v);
                SliderRow(b, "Softness", 0, 1, () => n.Softness, v => n.Softness = v);
                SliderRow(b, "Contrast", 0, 1, () => n.Contrast, v => n.Contrast = v);
                SliderRow(b, "Detail", 1, 8, () => n.Detail, v => n.Detail = (int)v, "0", true);
                SliderRow(b, "Fluidity", 0, 1, () => n.Fluidity, v => n.Fluidity = v);
                SliderRow(b, "Strength", 0, 1.5, () => n.Strength, v => n.Strength = v);
                CheckRow(b, "Confine to a band", () => n.BandEnabled, v => n.BandEnabled = v);
                SliderRow(b, "Band axis yaw", -180, 180, () => n.BandYaw, v => n.BandYaw = v, "0");
                SliderRow(b, "Band axis pitch", -90, 90, () => n.BandPitch, v => n.BandPitch = v, "0");
                SliderRow(b, "Band width", 3, 60, () => n.BandWidth, v => n.BandWidth = v, "0.0");
            }));
        }

        var sun = _p.Sun;
        _side.Children.Add(Section("Sun", () => sun.Enabled, v => sun.Enabled = v, b =>
        {
            SliderRow(b, "Yaw", -180, 180, () => sun.Yaw, v => sun.Yaw = v, "0.0");
            SliderRow(b, "Pitch", -90, 90, () => sun.Pitch, v => sun.Pitch = v, "0.0");
            SliderRow(b, "Size", 0.5, 15, () => sun.Size, v => sun.Size = v, "0.0");
            ColorRow(b, "Colour", () => sun.Color, v => sun.Color = v);
            SliderRow(b, "Glow size", 1, 60, () => sun.GlowSize, v => sun.GlowSize = v, "0.0");
            SliderRow(b, "Glow strength", 0, 2, () => sun.GlowStrength, v => sun.GlowStrength = v);
            SliderRow(b, "Rays", 0, 24, () => sun.Rays, v => sun.Rays = (int)v, "0", true);
            SliderRow(b, "Ray length", 0.2, 4, () => sun.RayLength, v => sun.RayLength = v);
            Note(b, "The sun direction lights the planets, even when the sun is off.");
        }));

        var pl = _p.Planets;
        _side.Children.Add(Section($"Planets and moons ({pl.Bodies.Count} of {PlanetSettings.MaxBodies})", () => pl.Enabled, v => pl.Enabled = v, b =>
        {
            SliderRow(b, "Minimum spacing", 5, 90, () => pl.MinSpacing, v => pl.MinSpacing = v, "0");
            var row = new WrapPanel();
            row.Children.Add(Btn("Randomise planets", true, () =>
            {
                if (pl.Bodies.Count == 0)
                    for (int k = 0; k < 3; k++) pl.Bodies.Add(Planets.RandomBody(_p, k));
                pl.Layout++;
                Planets.Randomise(_p);
            }));
            row.Children.Add(Btn("Add planet", pl.Bodies.Count < PlanetSettings.MaxBodies, () =>
            {
                pl.Bodies.Add(Planets.RandomBody(_p, pl.Bodies.Count));
                _expanded["Planet " + pl.Bodies.Count] = true;
            }));
            b.Children.Add(row);

            for (int i = 0; i < pl.Bodies.Count; i++)
            {
                var body = pl.Bodies[i];
                b.Children.Add(Group("Planet " + (i + 1), pb =>
                {
                    SliderRow(pb, "Yaw", -180, 180, () => body.Yaw, v => body.Yaw = v, "0.0");
                    SliderRow(pb, "Pitch", -90, 90, () => body.Pitch, v => body.Pitch = v, "0.0");
                    SliderRow(pb, "Size", 0.5, 40, () => body.Size, v => body.Size = v, "0.0");
                    ChoiceRow(pb, "Surface", PlanetSettings.StyleNames, () => body.Style, v => body.Style = v);
                    ColorRow(pb, "Colour A", () => body.ColorA, v => body.ColorA = v);
                    ColorRow(pb, "Colour B", () => body.ColorB, v => body.ColorB = v);
                    ColorRow(pb, "Rim glow colour", () => body.RimColor, v => body.RimColor = v);
                    SliderRow(pb, "Rim glow strength", 0, 2, () => body.RimStrength, v => body.RimStrength = v);
                    CheckRow(pb, "Ring", () => body.Ring, v => body.Ring = v);
                    ColorRow(pb, "Ring colour", () => body.RingColor, v => body.RingColor = v);
                    SliderRow(pb, "Tilt", -90, 90, () => body.RingTilt, v => body.RingTilt = v, "0");
                    SliderRow(pb, "Ring opening", -90, 90, () => body.RingOpening, v => body.RingOpening = v, "0");
                    SliderRow(pb, "Ring width", 0.1, 1.5, () => body.RingWidth, v => body.RingWidth = v);
                    pb.Children.Add(Btn("Remove this planet", true, () => { pl.Bodies.Remove(body); _selected = null; }));
                }));
            }
        }, key: "Planets"));

        var sh = _p.Shapes;
        _side.Children.Add(Section($"Shapes ({sh.Items.Count} of {ShapeLayer.Max})", () => sh.Enabled, v => sh.Enabled = v, b =>
        {
            Note(b, "Add a ready-made shape here, or press \"Draw a shape\" at the top and drag an outline on the sky.");
            AddRow(b, "Add a shape", ShapeFactory.Kinds, sh.Items.Count < ShapeLayer.Max, kind =>
            {
                var shape = ShapeFactory.Make(kind, _p.Seed + sh.Items.Count);
                (shape.Yaw, shape.Pitch) = (Math.Round(Wrap(_sky.Yaw + _sky.Spin), 1), Math.Round(_sky.Pitch, 1));   // where you are looking
                sh.Enabled = true;
                sh.Items.Add(shape);
                Select("Shape " + sh.Items.Count, "Shapes");
            });

            for (int i = 0; i < sh.Items.Count; i++)
            {
                var x = sh.Items[i];
                b.Children.Add(Group("Shape " + (i + 1), x.Kind, sb =>
                {
                    SliderRow(sb, "Yaw", -180, 180, () => x.Yaw, v => x.Yaw = v, "0.0");
                    SliderRow(sb, "Pitch", -90, 90, () => x.Pitch, v => x.Pitch = v, "0.0");
                    SliderRow(sb, "Size", 0.5, 70, () => x.Size, v => x.Size = v, "0.0");
                    SliderRow(sb, "Turn", -180, 180, () => x.Rotation, v => x.Rotation = v, "0");
                    ChoiceRow(sb, "Fill", SkyShape.FillNames, () => x.Fill, v => x.Fill = v);
                    ColorRow(sb, "Fill colour A", () => x.FillColorA, v => x.FillColorA = v);
                    ColorRow(sb, "Fill colour B", () => x.FillColorB, v => x.FillColorB = v);
                    SliderRow(sb, "Fill scale", 0.2, 4, () => x.FillScale, v => x.FillScale = v);
                    ChoiceRow(sb, "Border", SkyShape.BorderNames, () => x.Border, v => x.Border = v);
                    ColorRow(sb, "Border colour A", () => x.BorderColorA, v => x.BorderColorA = v);
                    ColorRow(sb, "Border colour B", () => x.BorderColorB, v => x.BorderColorB = v);
                    SliderRow(sb, "Border width", 0.01, 0.3, () => x.BorderWidth, v => x.BorderWidth = v);
                    SliderRow(sb, "Glow", 0, 1.5, () => x.Glow, v => x.Glow = v);
                    SliderRow(sb, "Wobble", 0, 1, () => x.Wobble, v => x.Wobble = v);
                    SliderRow(sb, "Moment", 0, 1, () => x.Phase, v => x.Phase = v);
                    SliderRow(sb, "See-through", 0, 1, () => 1 - x.Opacity, v => x.Opacity = 1 - v);
                    CheckRow(sb, "Add light instead of covering", () => x.Additive, v => x.Additive = v);
                    CheckRow(sb, "Behind the sun and planets", () => x.BehindPlanets, v => x.BehindPlanets = v);
                    var row = new WrapPanel();
                    row.Children.Add(Btn("Copy", sh.Items.Count < ShapeLayer.Max, () =>
                    {
                        var copy = System.Text.Json.JsonSerializer.Deserialize<SkyShape>(System.Text.Json.JsonSerializer.Serialize(x))!;
                        copy.Yaw = Wrap(copy.Yaw + copy.Size * 1.5);
                        sh.Items.Add(copy);
                        Select("Shape " + sh.Items.Count, "Shapes");
                    }));
                    row.Children.Add(Btn("Remove", true, () => { sh.Items.Remove(x); _selected = null; }));
                    sb.Children.Add(row);
                }));
            }
        }, key: "Shapes"));

        var mo = _p.Models;
        _side.Children.Add(Section($"Glowing 3D objects ({mo.Items.Count} of {ModelLayer.Max})", () => mo.Enabled, v => mo.Enabled = v, b =>
        {
            Note(b, "Knots, ribbons, pulsars and more, built from strands of light. They are solid 3D, so turning them changes the view.");
            AddRow(b, "Add an object", SkyModel.Kinds, mo.Items.Count < ModelLayer.Max, kind =>
            {
                mo.Enabled = true;
                mo.Items.Add(new SkyModel { Kind = kind, Yaw = Math.Round(Wrap(_sky.Yaw + _sky.Spin), 1), Pitch = Math.Round(_sky.Pitch, 1) });
                Select("Object " + mo.Items.Count, "Objects");
            });

            for (int i = 0; i < mo.Items.Count; i++)
            {
                var m = mo.Items[i];
                b.Children.Add(Group("Object " + (i + 1), m.Kind, mb =>
                {
                    ChoiceRow(mb, "Kind", SkyModel.Kinds, () => Math.Max(0, Array.IndexOf(SkyModel.Kinds, m.Kind)), v => m.Kind = SkyModel.Kinds[v]);
                    SliderRow(mb, "Yaw", -180, 180, () => m.Yaw, v => m.Yaw = v, "0.0");
                    SliderRow(mb, "Pitch", -90, 90, () => m.Pitch, v => m.Pitch = v, "0.0");
                    SliderRow(mb, "Size", 0.5, 60, () => m.Size, v => m.Size = v, "0.0");
                    SliderRow(mb, "Tip forward", -180, 180, () => m.RotX, v => m.RotX = v, "0");
                    SliderRow(mb, "Spin round", -180, 180, () => m.RotY, v => m.RotY = v, "0");
                    SliderRow(mb, "Roll", -180, 180, () => m.RotZ, v => m.RotZ = v, "0");
                    ColorRow(mb, "Colour 1", () => m.ColorA, v => m.ColorA = v);
                    ColorRow(mb, "Colour 2", () => m.ColorB, v => m.ColorB = v);
                    ColorRow(mb, "Colour 3", () => m.ColorC, v => m.ColorC = v);
                    SliderRow(mb, "Brightness", 0, 3, () => m.Brightness, v => m.Brightness = v);
                    SliderRow(mb, "Moment", 0, 1, () => m.Moment, v => m.Moment = v);
                    ChoiceRow(mb, "Stream style", SkyModel.VariantNames, () => m.Variant, v => m.Variant = v);
                    mb.Children.Add(Btn("Remove", true, () => { mo.Items.Remove(m); _selected = null; }));
                }));
            }
        }, key: "Objects"));
    }

    // ------------------------------------------------------------------ building blocks

    Expander MakeExpander(string key, object header, Control body, bool defaultOpen)
    {
        var ex = new Expander
        {
            Header = header, Content = body,
            IsExpanded = _expanded.TryGetValue(key, out bool open) ? open : defaultOpen || _expandAll,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        ex.PropertyChanged += (_, e) => { if (e.Property == Expander.IsExpandedProperty) _expanded[key] = ex.IsExpanded; };
        return ex;
    }

    /// <summary>A layer: on/off switch in the header, settings inside.</summary>
    Control Section(string title, Func<bool> get, Action<bool> set, Action<StackPanel> build, string? key = null)
    {
        var body = new StackPanel { Spacing = 2 };
        build(body);
        var sw = new CheckBox { IsChecked = get(), Content = title, FontWeight = FontWeight.SemiBold };
        ToolTip.SetTip(sw, "Switch this layer on or off");
        sw.IsCheckedChanged += (_, _) => { set(sw.IsChecked == true); Changed(); };
        return MakeExpander(key ?? title, sw, body, false);
    }

    Control Group(string key, Action<StackPanel> build) => Group(key, null, build);

    Control Group(string key, string? kind, Action<StackPanel> build)
    {
        var body = new StackPanel { Spacing = 2 };
        build(body);
        return MakeExpander(key, kind == null ? key : $"{key}  ({kind})", body, false);
    }

    /// <summary>A button that changes the list of things, so the panel is rebuilt afterwards.</summary>
    Button Btn(string text, bool enabled, Action act)
    {
        var b = new Button { Content = text, IsEnabled = enabled, Margin = new Thickness(0, 2, 6, 4) };
        b.Click += (_, _) => { act(); RebuildSide(); Changed(); };
        return b;
    }

    static void Note(StackPanel body, string text) =>
        body.Children.Add(new TextBlock { Text = text, Opacity = 0.6, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 4) });

    /// <summary>A drop-down that adds one of the listed kinds.</summary>
    void AddRow(StackPanel body, string placeholder, string[] kinds, bool enabled, Action<string> add)
    {
        var box = new ComboBox { PlaceholderText = placeholder, ItemsSource = kinds, IsEnabled = enabled, MinWidth = 180, Margin = new Thickness(0, 0, 0, 4) };
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex < 0) return;
            add(kinds[box.SelectedIndex]);
            RebuildSide();
            Changed();
        };
        body.Children.Add(box);
    }

    static Grid Row(string label, Control editor, Control? right = null)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("118,*,46"), MinHeight = 30 };
        grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        Grid.SetColumn(editor, 1);
        grid.Children.Add(editor);
        if (right != null) { Grid.SetColumn(right, 2); grid.Children.Add(right); }
        return grid;
    }

    void SliderRow(StackPanel body, string label, double min, double max, Func<double> get, Action<double> set,
        string format = "0.00", bool whole = false)
    {
        var value = new TextBlock
        {
            Text = get().ToString(format, CultureInfo.InvariantCulture), FontSize = 12,
            TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
        };
        var slider = new Slider { Minimum = min, Maximum = max, Value = Math.Clamp(get(), min, max), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, -8) };
        slider.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty) return;
            double v = whole ? Math.Round(slider.Value) : Math.Round(slider.Value, 4);
            set(v);
            value.Text = v.ToString(format, CultureInfo.InvariantCulture);
            Changed();
        };
        body.Children.Add(Row(label, slider, value));
    }

    void CheckRow(StackPanel body, string label, Func<bool> get, Action<bool> set)
    {
        var cb = new CheckBox { IsChecked = get(), Content = label, FontSize = 12 };
        cb.IsCheckedChanged += (_, _) => { set(cb.IsChecked == true); Changed(); };
        body.Children.Add(cb);
    }

    void ChoiceRow(StackPanel body, string label, string[] names, Func<int> get, Action<int> set)
    {
        var box = new ComboBox { ItemsSource = names, SelectedIndex = Math.Clamp(get(), 0, names.Length - 1), HorizontalAlignment = HorizontalAlignment.Stretch };
        box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0) { set(box.SelectedIndex); Changed(); } };
        body.Children.Add(Row(label, box));
    }

    void ColorRow(StackPanel body, string label, Func<string> get, Action<string> set)
    {
        Color start = Color.TryParse(get(), out var parsed) ? parsed : Colors.Magenta;
        var swatch = new Border { Height = 18, MinWidth = 120, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(start) };
        var button = new Button { Content = swatch, Padding = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var hexText = new TextBlock { Text = get(), FontSize = 11, Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };

        var flyout = new Flyout { Placement = PlacementMode.LeftEdgeAlignedTop };
        // The wheel is only built when the pop-up opens, so a panel full of colours stays quick to rebuild.
        flyout.Opening += (_, _) =>
        {
            Color now = Color.TryParse(get(), out var c0) ? c0 : Colors.Magenta;
            flyout.Content = ColorPicker.Build(now, c =>
            {
                string hex = $"#{c.R:x2}{c.G:x2}{c.B:x2}";
                set(hex);
                swatch.Background = new SolidColorBrush(c);
                hexText.Text = hex;
                Changed();
            });
        };
        button.Flyout = flyout;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("118,*,60"), MinHeight = 30 };
        grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        Grid.SetColumn(button, 1);
        grid.Children.Add(button);
        Grid.SetColumn(hexText, 2);
        grid.Children.Add(hexText);
        body.Children.Add(grid);
    }
}
