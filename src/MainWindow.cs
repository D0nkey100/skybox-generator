using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace SkyboxGenerator;

internal sealed class MainWindow : Window
{
    SkyPreset _p = Examples.RingedPlanet();
    readonly SkyControl _sky = new();
    readonly StackPanel _side = new() { Spacing = 6, Margin = new Thickness(8) };
    readonly TextBox _name = new() { Width = 170, VerticalAlignment = VerticalAlignment.Center };
    readonly NumericUpDown _seed = new()
    {
        Minimum = 0, Maximum = 999999999, Increment = 1, FormatString = "0", Width = 150,
        VerticalAlignment = VerticalAlignment.Center,
    };
    readonly ComboBox _size = new() { ItemsSource = new[] { "1024 px", "2048 px" }, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _status = new() { VerticalAlignment = VerticalAlignment.Center, Opacity = 0.8, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly TextBlock _hint = new()
    {
        Margin = new Thickness(10), IsHitTestVisible = false, Opacity = 0.75, Foreground = Brushes.White,
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
    };
    readonly Dictionary<string, bool> _expanded = new();
    readonly DispatcherTimer _spinTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    bool _loading;
    readonly bool _expandAll;
    DateTime _lastSpin;

    public MainWindow(string[] args)
    {
        _expandAll = args.Contains("--expand-all");   // opens every section at start (handy for checking the layout)
        Title = "Skybox Generator";
        Width = 1500;
        Height = 900;
        MinWidth = 900;
        MinHeight = 500;

        var root = new DockPanel();
        var top = BuildTopBar();
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);

        var scroll = new ScrollViewer
        {
            Content = _side, Width = 390,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        DockPanel.SetDock(scroll, Dock.Right);
        root.Children.Add(scroll);

        var host = new Panel { Background = Brushes.Black, Cursor = new Cursor(StandardCursorType.SizeAll) };
        host.Children.Add(_sky);
        host.Children.Add(_hint);
        root.Children.Add(host);
        Content = root;

        HookLookAround(host);
        _sky.InitFailed += () => _hint.Text = "OpenGL could not start: " + _sky.InitError;
        _spinTimer.Tick += (_, _) =>
        {
            var now = DateTime.UtcNow;
            _sky.Spin = (_sky.Spin + (now - _lastSpin).TotalSeconds * 3.0) % 360;   // 3 degrees per second
            _lastSpin = now;
            _sky.Redraw();
        };

        SetPreset(_p);

        int st = Array.IndexOf(args, "--selftest");
        if (st >= 0)
        {
            string outDir = st + 1 < args.Length ? args[st + 1] : Path.Combine(AppContext.BaseDirectory, "selftest");
            Opened += async (_, _) =>
            {
                await Task.Delay(800);
                bool ok = await SelfTest.Run(_sky, outDir);
                Program.ExitCode = ok ? 0 : 1;
                Close();
            };
        }
    }

    // ------------------------------------------------------------------ top bar

    Control BuildTopBar()
    {
        var bar = new WrapPanel { Margin = new Thickness(8, 6), Orientation = Orientation.Horizontal };
        void Add(Control c) { c.Margin = new Thickness(0, 2, 8, 2); bar.Children.Add(c); }
        TextBlock Label(string t) => new() { Text = t, VerticalAlignment = VerticalAlignment.Center };

        Add(Label("Sky name"));
        _name.TextChanged += (_, _) => { if (!_loading) _p.Name = _name.Text ?? ""; };
        Add(_name);

        Add(Label("Seed"));
        _seed.ValueChanged += (_, e) =>
        {
            if (_loading) return;
            _p.Seed = (int)(e.NewValue ?? 0);
            Changed();
        };
        Add(_seed);
        var random = new Button { Content = "Random" };
        random.Click += (_, _) => _seed.Value = Random.Shared.Next(1, 1000000000);
        Add(random);

        var examples = new ComboBox { PlaceholderText = "Examples", ItemsSource = Examples.All.Select(e => e.Name).ToArray(), MinWidth = 120 };
        examples.SelectionChanged += (_, _) =>
        {
            int i = examples.SelectedIndex;
            if (i < 0) return;
            SetPreset(Examples.All[i].Make());
            examples.SelectedIndex = -1;
        };
        Add(examples);

        var save = new Button { Content = "Save preset" };
        save.Click += async (_, _) => await SavePreset();
        Add(save);
        var load = new Button { Content = "Load preset" };
        load.Click += async (_, _) => await LoadPreset();
        Add(load);

        _size.SelectionChanged += (_, _) => { if (!_loading) _p.ExportSize = _size.SelectedIndex == 1 ? 2048 : 1024; };
        Add(_size);
        var export = new Button { Content = "Export", FontWeight = FontWeight.SemiBold };
        export.Click += async (_, _) => await Export();
        Add(export);

        var spin = new ToggleSwitch { OnContent = "Preview spin", OffContent = "Preview spin", VerticalAlignment = VerticalAlignment.Center };
        spin.IsCheckedChanged += (_, _) =>
        {
            if (spin.IsChecked == true) { _lastSpin = DateTime.UtcNow; _spinTimer.Start(); }
            else { _spinTimer.Stop(); _sky.Spin = 0; _sky.Redraw(); }
        };
        Add(spin);

        Add(_status);
        return bar;
    }

    void HookLookAround(Panel host)
    {
        Point last = default;
        bool dragging = false;
        host.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(host).Properties.IsLeftButtonPressed) return;
            dragging = true;
            last = e.GetPosition(host);
            e.Pointer.Capture(host);
        };
        host.PointerReleased += (_, e) => { dragging = false; e.Pointer.Capture(null); };
        host.PointerMoved += (_, e) =>
        {
            if (!dragging) return;
            var pos = e.GetPosition(host);
            double degPerPixel = _sky.Fov / Math.Max(1, host.Bounds.Height);
            _sky.Yaw = (_sky.Yaw - (pos.X - last.X) * degPerPixel) % 360;   // the sky follows the mouse
            _sky.Pitch = Math.Clamp(_sky.Pitch + (pos.Y - last.Y) * degPerPixel, -90, 90);
            last = pos;
            UpdateHint();
            _sky.Redraw();
        };
        host.PointerWheelChanged += (_, e) =>
        {
            _sky.Fov = Math.Clamp(_sky.Fov - e.Delta.Y * 4, 20, 120);
            UpdateHint();
            _sky.Redraw();
        };
        host.DoubleTapped += (_, _) => { _sky.Fov = 70; UpdateHint(); _sky.Redraw(); };
    }

    void UpdateHint()
    {
        if (_sky.InitError != null) return;
        string[] compass = { "south", "south-west", "west", "north-west", "north", "north-east", "east", "south-east" };
        double yaw = ((_sky.Yaw % 360) + 360) % 360;
        string facing = compass[(int)Math.Round(yaw / 45) % 8];
        _hint.Text = $"Drag to look, scroll to zoom, double-click for 70\u00B0.   Field of view {_sky.Fov:0}\u00B0, facing {facing}, pitch {_sky.Pitch:0}\u00B0";
    }

    // ------------------------------------------------------------------ preset handling

    void Changed()
    {
        _sky.Preset = _p;
        _sky.Redraw();
    }

    void SetPreset(SkyPreset p)
    {
        _p = p;
        _loading = true;
        _name.Text = p.Name;
        _seed.Value = p.Seed;
        _size.SelectedIndex = p.ExportSize == 2048 ? 1 : 0;
        _loading = false;
        RebuildSide();
        UpdateHint();
        Changed();
    }

    static readonly FilePickerFileType JsonType = new("Sky preset") { Patterns = new[] { "*.json" } };

    async Task SavePreset()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save preset", SuggestedFileName = PresetIO.SafeFolderName(_p.Name) + ".json",
            DefaultExtension = "json", FileTypeChoices = new[] { JsonType },
        });
        string? path = file?.TryGetLocalPath();
        if (path == null) return;
        try
        {
            await File.WriteAllTextAsync(path, PresetIO.ToJson(_p));
            _status.Text = "Saved " + Path.GetFileName(path);
        }
        catch (Exception ex) { _status.Text = "Save failed: " + ex.Message; }
    }

    async Task LoadPreset()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Load preset (sky.json)", AllowMultiple = false, FileTypeFilter = new[] { JsonType },
        });
        string? path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (path == null) return;
        try
        {
            SetPreset(PresetIO.FromJson(await File.ReadAllTextAsync(path)));
            _status.Text = "Loaded " + Path.GetFileName(path);
        }
        catch (Exception ex) { _status.Text = "Load failed: " + ex.Message; }
    }

    async Task Export()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose where the sky folder goes", AllowMultiple = false,
        });
        string? parent = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        if (parent == null) return;
        _status.Text = "Exporting...";
        try
        {
            string dir = await Exporter.Export(_p, _sky, parent);
            _status.Text = "Exported to " + dir;
        }
        catch (Exception ex) { _status.Text = "Export failed: " + ex.Message; }
    }

    // ------------------------------------------------------------------ side panel

    void RebuildSide()
    {
        _side.Children.Clear();

        _side.Children.Add(Section("Background", () => _p.Background.Enabled, v => _p.Background.Enabled = v, b =>
        {
            ColorRow(b, "Top colour", () => _p.Background.Top, v => _p.Background.Top = v);
            ColorRow(b, "Bottom colour", () => _p.Background.Bottom, v => _p.Background.Bottom = v);
            SliderRow(b, "Blend sharpness", 1, 12, () => _p.Background.Sharpness, v => _p.Background.Sharpness = v);
        }));

        var s = _p.Stars;
        _side.Children.Add(Section("Stars", () => s.Enabled, v => s.Enabled = v, b =>
        {
            SliderRow(b, "Count", 0, 20000, () => s.Count, v => s.Count = (int)v, "0", true);
            SliderRow(b, "Smallest size", 1, 4, () => s.MinSize, v => s.MinSize = v);
            SliderRow(b, "Largest size", 1, 8, () => s.MaxSize, v => s.MaxSize = v);
            SliderRow(b, "Brightness", 0, 2, () => s.Brightness, v => s.Brightness = v);
            SliderRow(b, "Dim vs bright", 0, 1, () => s.BrightnessSpread, v => s.BrightnessSpread = v);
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
                ColorRow(b, "Colour 1", () => n.Color1, v => n.Color1 = v);
                ColorRow(b, "Colour 2", () => n.Color2, v => n.Color2 = v);
                CheckRow(b, "Use a third colour (bright cores)", () => n.UseThirdColor, v => n.UseThirdColor = v);
                ColorRow(b, "Colour 3", () => n.Color3, v => n.Color3 = v);
                SliderRow(b, "Density", 0, 1, () => n.Density, v => n.Density = v);
                SliderRow(b, "Scale", 0.5, 8, () => n.Scale, v => n.Scale = v);
                SliderRow(b, "Softness", 0, 1, () => n.Softness, v => n.Softness = v);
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
            b.Children.Add(new TextBlock { Text = "The sun direction lights the planets, even when the sun is off.", Opacity = 0.6, FontSize = 11, TextWrapping = TextWrapping.Wrap });
        }));

        var pl = _p.Planets;
        _side.Children.Add(Section($"Planets and moons ({pl.Bodies.Count} of {PlanetSettings.MaxBodies})", () => pl.Enabled, v => pl.Enabled = v, b =>
        {
            SliderRow(b, "Minimum spacing", 5, 90, () => pl.MinSpacing, v => pl.MinSpacing = v, "0");
            var row = new WrapPanel();
            var rand = new Button { Content = "Randomise planets", Margin = new Thickness(0, 0, 6, 4) };
            rand.Click += (_, _) =>
            {
                if (pl.Bodies.Count == 0)
                    for (int k = 0; k < 3; k++) pl.Bodies.Add(Planets.RandomBody(_p, k));
                pl.Layout++;
                Planets.Randomise(_p);
                RebuildSide();
                Changed();
            };
            row.Children.Add(rand);
            var add = new Button { Content = "Add planet", IsEnabled = pl.Bodies.Count < PlanetSettings.MaxBodies, Margin = new Thickness(0, 0, 6, 4) };
            add.Click += (_, _) =>
            {
                pl.Bodies.Add(Planets.RandomBody(_p, pl.Bodies.Count));
                _expanded["Planet " + pl.Bodies.Count] = true;
                RebuildSide();
                Changed();
            };
            row.Children.Add(add);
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
                    var remove = new Button { Content = "Remove this planet" };
                    remove.Click += (_, _) => { pl.Bodies.Remove(body); RebuildSide(); Changed(); };
                    pb.Children.Add(remove);
                }));
            }
        }, key: "Planets"));
    }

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

    Control Group(string title, Action<StackPanel> build)
    {
        var body = new StackPanel { Spacing = 2 };
        build(body);
        return MakeExpander(title, title, body, false);
    }

    static Grid Row(string label, Control editor, Control? right = null)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("118,*,46"), MinHeight = 30 };
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        grid.Children.Add(text);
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

        var hsv = start.ToHsv();
        var hue = new Slider { Minimum = 0, Maximum = 360, Value = hsv.H, Width = 220 };
        var sat = new Slider { Minimum = 0, Maximum = 1, Value = hsv.S, Width = 220 };
        var val = new Slider { Minimum = 0, Maximum = 1, Value = hsv.V, Width = 220 };
        var hexBox = new TextBox { Text = get(), Width = 110 };
        bool busy = false;

        void Apply(Color c)
        {
            string hex = $"#{c.R:x2}{c.G:x2}{c.B:x2}";
            set(hex);
            swatch.Background = new SolidColorBrush(c);
            hexText.Text = hex;
            Changed();
        }

        void FromSliders()
        {
            if (busy) return;
            busy = true;
            var c = new HsvColor(1, hue.Value, sat.Value, val.Value).ToRgb();
            hexBox.Text = $"#{c.R:x2}{c.G:x2}{c.B:x2}";
            Apply(c);
            busy = false;
        }

        void FromHex()
        {
            if (busy) return;
            string t = (hexBox.Text ?? "").Trim();
            if (!t.StartsWith('#')) t = "#" + t;
            if (t.Length != 7 || !Color.TryParse(t, out var c)) return;
            busy = true;
            var h = c.ToHsv();
            hue.Value = h.H; sat.Value = h.S; val.Value = h.V;
            Apply(c);
            busy = false;
        }

        foreach (var sl in new[] { hue, sat, val })
            sl.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) FromSliders(); };
        hexBox.LostFocus += (_, _) => FromHex();
        hexBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) FromHex(); };

        var panel = new StackPanel { Spacing = 2, Margin = new Thickness(4) };
        panel.Children.Add(new TextBlock { Text = "Hue" });
        panel.Children.Add(hue);
        panel.Children.Add(new TextBlock { Text = "Saturation" });
        panel.Children.Add(sat);
        panel.Children.Add(new TextBlock { Text = "Brightness" });
        panel.Children.Add(val);
        panel.Children.Add(new TextBlock { Text = "Hex code (press Enter)" });
        panel.Children.Add(hexBox);
        button.Flyout = new Flyout { Content = panel, Placement = PlacementMode.LeftEdgeAlignedTop };

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("118,*,60"), MinHeight = 30 };
        grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        Grid.SetColumn(button, 1);
        grid.Children.Add(button);
        Grid.SetColumn(hexText, 2);
        grid.Children.Add(hexText);
        body.Children.Add(grid);
    }
}
