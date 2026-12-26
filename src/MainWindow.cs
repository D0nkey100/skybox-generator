using System.Diagnostics;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace SkyboxGenerator;

/// <summary>The window: top bar, preview with mouse handling, and (in MainWindow.Panel.cs) the settings panel.</summary>
internal sealed partial class MainWindow : Window
{
    SkyPreset _p = Examples.RingedPlanet();
    readonly AppSettings _settings = AppSettings.Load();
    readonly SkyControl _sky = new();
    readonly Panel _host = new() { Background = Brushes.Black };
    readonly Canvas _overlay = new() { IsHitTestVisible = false };
    readonly Ellipse _selRing = new() { Stroke = Brushes.White, StrokeThickness = 1.5, StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 4 }, IsVisible = false };
    readonly Polyline _strokeLine = new() { Stroke = Brushes.White, StrokeThickness = 2, IsVisible = false };
    readonly StackPanel _side = new() { Spacing = 6, Margin = new Thickness(8) };
    readonly TextBox _name = new() { Width = 160, VerticalAlignment = VerticalAlignment.Center };
    readonly NumericUpDown _seed = new()
    {
        Minimum = 0, Maximum = 999999999, Increment = 1, FormatString = "0", Width = 140,
        VerticalAlignment = VerticalAlignment.Center,
    };
    readonly ComboBox _size = new() { ItemsSource = new[] { "1024 px", "2048 px" }, VerticalAlignment = VerticalAlignment.Center };
    readonly ToggleButton _draw = new() { Content = "Draw a shape" };
    readonly Button _folder = new() { Content = "Export folder" };
    readonly TextBlock _status = new() { VerticalAlignment = VerticalAlignment.Center, Opacity = 0.8, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly TextBlock _hint = new()
    {
        Margin = new Thickness(10), IsHitTestVisible = false, Opacity = 0.8, Foreground = Brushes.White, FontSize = 12,
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, TextWrapping = TextWrapping.Wrap,
    };
    readonly Dictionary<string, bool> _expanded = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    bool _loading, _spin, _motion;
    readonly bool _expandAll;
    DateTime _lastTick;
    string? _selected;   // key of the selected sky object, e.g. "Planet 2"
    Action<Point>? _press, _move;
    Action? _release;
    Action<double, bool, bool>? _wheel;

    // ---- used by the self-test to act like a mouse
    internal SkyPreset Current => _p;
    internal string? SelectedKey => _selected;
    internal Size PreviewSize => _host.Bounds.Size;
    internal void TestLoad(SkyPreset p) { _sky.Yaw = 0; _sky.Pitch = 0; _sky.Fov = 70; SetPreset(p); }
    internal void TestPress(Point p) => _press!(p);
    internal void TestMove(Point p) => _move!(p);
    internal void TestRelease() => _release!();
    internal void TestWheel(double delta, bool ctrl, bool shift) => _wheel!(delta, ctrl, shift);
    internal void TestDrawMode(bool on) => _draw.IsChecked = on;
    internal Point? TestScreenAt(Vector3 d) => ScreenAt(d);
    internal Vector3 TestDirAt(Point p) => DirAt(p);
    internal double TestCameraYaw => _sky.Yaw;

    public MainWindow(string[] args)
    {
        _expandAll = args.Contains("--expand-all");   // opens every section at start (handy for checking the layout)
        Title = "Skybox Generator";
        Width = 1560;
        Height = 920;
        MinWidth = 900;
        MinHeight = 500;

        var root = new DockPanel();
        var top = BuildTopBar();
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);

        var scroll = new ScrollViewer
        {
            Content = _side, Width = 400,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        DockPanel.SetDock(scroll, Dock.Right);
        root.Children.Add(scroll);

        _overlay.Children.Add(_selRing);
        _overlay.Children.Add(_strokeLine);
        _host.Children.Add(_sky);
        _host.Children.Add(_overlay);
        _host.Children.Add(_hint);
        root.Children.Add(_host);
        Content = root;

        HookMouse();
        if (args.Contains("--picker"))   // shows only the colour picker (handy for checking it)
        {
            Content = new Border { Background = new SolidColorBrush(Color.Parse("#2b2b2b")), Child = ColorPicker.Build(Color.Parse("#40c8ff"), _ => { }) };
            Width = 300; Height = 520; MinWidth = 100; MinHeight = 100;
            return;
        }
        _host.SizeChanged += (_, _) => UpdateOverlay();
        _sky.InitFailed += () => _hint.Text = "OpenGL could not start: " + _sky.InitError;
        _timer.Tick += (_, _) =>
        {
            var now = DateTime.UtcNow;
            double dt = (now - _lastTick).TotalSeconds;
            _lastTick = now;
            if (_spin) _sky.Spin = (_sky.Spin + dt * 3.0) % 360;   // 3 degrees per second
            if (_motion) _sky.Time += dt;
            UpdateOverlay();
            _sky.Redraw();
        };

        SetPreset(_p);

        int st = Array.IndexOf(args, "--selftest");
        if (st >= 0)
        {
            string outDir = st + 1 < args.Length ? args[st + 1] : System.IO.Path.Combine(AppContext.BaseDirectory, "selftest");
            Opened += async (_, _) =>
            {
                await Task.Delay(800);
                bool ok = await SelfTest.Run(_sky, outDir, this);
                Program.ExitCode = ok ? 0 : 1;
                Close();
            };
        }
    }

    // ------------------------------------------------------------------ top bar

    Control BuildTopBar()
    {
        var bar = new WrapPanel { Margin = new Thickness(8, 6), Orientation = Orientation.Horizontal };
        void Add(Control c, string? tip = null)
        {
            c.Margin = new Thickness(0, 2, 8, 2);
            if (tip != null) ToolTip.SetTip(c, tip);
            bar.Children.Add(c);
        }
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
        var random = new Button { Content = "Random seed" };
        random.Click += (_, _) => _seed.Value = Random.Shared.Next(1, 1000000000);
        Add(random, "New star positions and cloud patterns");

        var look = new Button { Content = "Random look", FontWeight = FontWeight.SemiBold };
        look.Click += (_, _) =>
        {
            Randomiser.Apply(_p, Random.Shared);
            RebuildSide();
            Changed();
        };
        Add(look, "New colours and styles for every layer. Positions and sizes stay.");

        var examples = new ComboBox { PlaceholderText = "Examples", ItemsSource = Examples.All.Select(e => e.Name).ToArray(), MinWidth = 120 };
        examples.SelectionChanged += (_, _) =>
        {
            int i = examples.SelectedIndex;
            if (i < 0) return;
            SetPreset(Examples.All[i].Make());
            examples.SelectedIndex = -1;
        };
        Add(examples);

        _draw.IsCheckedChanged += (_, _) =>
        {
            _host.Cursor = new Cursor(_draw.IsChecked == true ? StandardCursorType.Cross : StandardCursorType.Arrow);
            UpdateHint();
        };
        Add(_draw, "Switch on, then drag an outline on the sky. It becomes a shape you can fill and move.");

        var save = new Button { Content = "Save preset" };
        save.Click += async (_, _) => await SavePreset();
        Add(save, "Writes sky.json only (no pictures)");
        var load = new Button { Content = "Load preset" };
        load.Click += async (_, _) => await LoadPreset();
        Add(load);

        _size.SelectionChanged += (_, _) => { if (!_loading) _p.ExportSize = _size.SelectedIndex == 1 ? 2048 : 1024; };
        Add(_size);
        var export = new Button { Content = "Export", FontWeight = FontWeight.SemiBold };
        export.Click += async (_, _) => await Export();
        Add(export, "Writes the six pictures, sky.json and the test set into a folder named after the sky");
        _folder.Click += async (_, _) => await ChooseExportFolder();
        Add(_folder);
        var open = new Button { Content = "Open folder" };
        open.Click += (_, _) => OpenExportFolder();
        Add(open, "Shows the export folder in the file manager");
        UpdateFolderTip();

        var spin = new ToggleSwitch { OnContent = "Preview spin", OffContent = "Preview spin", VerticalAlignment = VerticalAlignment.Center };
        spin.IsCheckedChanged += (_, _) =>
        {
            _spin = spin.IsChecked == true;
            if (!_spin) _sky.Spin = 0;
            UpdateTimer();
        };
        Add(spin, "Slowly turns the sky. Never exported.");
        var motion = new ToggleSwitch { OnContent = "Preview motion", OffContent = "Preview motion", VerticalAlignment = VerticalAlignment.Center };
        motion.IsCheckedChanged += (_, _) =>
        {
            _motion = motion.IsChecked == true;
            if (!_motion) _sky.Time = 0;
            UpdateTimer();
        };
        Add(motion, "Plays the moving borders, fills and glowing objects. The export is a still: it uses each one's Moment slider.");

        Add(_status);
        return bar;
    }

    void UpdateTimer()
    {
        if (_spin || _motion) { _lastTick = DateTime.UtcNow; _timer.Start(); }
        else _timer.Stop();
        UpdateOverlay();
        _sky.Redraw();
    }

    // ------------------------------------------------------------------ mouse: look, pick, move, draw

    /// <summary>Something in the sky that can be clicked and dragged.</summary>
    sealed record Handle(string Key, string Parent, Func<double> Yaw, Func<double> Pitch, Func<double> Size,
        Action<double, double> Move, Action<double> Resize, Action<double>? Turn);

    List<Handle> Handles()
    {
        var list = new List<Handle>();
        void Shapes(bool behind)
        {
            if (!_p.Shapes.Enabled) return;
            for (int i = _p.Shapes.Items.Count - 1; i >= 0; i--)
            {
                var s = _p.Shapes.Items[i];
                if (s.BehindPlanets != behind) continue;
                list.Add(new Handle("Shape " + (i + 1), "Shapes", () => s.Yaw, () => s.Pitch, () => s.Size,
                    (y, p) => { s.Yaw = y; s.Pitch = p; }, v => s.Size = Math.Clamp(v, 0.5, 70), d => s.Rotation = Wrap(s.Rotation + d)));
            }
        }
        Shapes(false);   // topmost things first
        if (_p.Planets.Enabled)
            for (int i = _p.Planets.Bodies.Count - 1; i >= 0; i--)
            {
                var b = _p.Planets.Bodies[i];
                list.Add(new Handle("Planet " + (i + 1), "Planets", () => b.Yaw, () => b.Pitch, () => b.Size,
                    (y, p) => { b.Yaw = y; b.Pitch = p; }, v => b.Size = Math.Clamp(v, 0.5, 40), d => b.RingTilt = Math.Clamp(b.RingTilt + d, -90, 90)));
            }
        if (_p.Sun.Enabled)
            list.Add(new Handle("Sun", "Sun", () => _p.Sun.Yaw, () => _p.Sun.Pitch, () => Math.Max(_p.Sun.Size, 2),
                (y, p) => { _p.Sun.Yaw = y; _p.Sun.Pitch = p; }, v => _p.Sun.Size = Math.Clamp(v, 0.5, 15), null));
        Shapes(true);
        if (_p.Models.Enabled)
            for (int i = _p.Models.Items.Count - 1; i >= 0; i--)
            {
                var m = _p.Models.Items[i];
                list.Add(new Handle("Object " + (i + 1), "Objects", () => m.Yaw, () => m.Pitch, () => m.Size,
                    (y, p) => { m.Yaw = y; m.Pitch = p; }, v => m.Size = Math.Clamp(v, 0.5, 60), d => m.RotZ = Wrap(m.RotZ + d)));
            }
        return list;
    }

    static double Wrap(double deg) => ((deg + 180) % 360 + 360) % 360 - 180;

    Handle? Selected() => _selected == null ? null : Handles().FirstOrDefault(h => h.Key == _selected);

    void ViewBasis(out Vector3 f, out Vector3 r, out Vector3 u, out double tanH, out double tanV)
    {
        Camera.Basis(_sky.Yaw + _sky.Spin, _sky.Pitch, out f, out r, out u);
        tanV = Math.Tan(_sky.Fov * Math.PI / 360);
        tanH = tanV * _host.Bounds.Width / Math.Max(1, _host.Bounds.Height);
    }

    /// <summary>Sky direction under a point of the preview.</summary>
    Vector3 DirAt(Point pos)
    {
        ViewBasis(out var f, out var r, out var u, out double tanH, out double tanV);
        double s = pos.X / Math.Max(1, _host.Bounds.Width) * 2 - 1, t = 1 - pos.Y / Math.Max(1, _host.Bounds.Height) * 2;
        return Vector3.Normalize(f + (float)(s * tanH) * r + (float)(t * tanV) * u);
    }

    /// <summary>Where a sky direction lands in the preview (null when behind the viewer).</summary>
    Point? ScreenAt(Vector3 d)
    {
        ViewBasis(out var f, out var r, out var u, out double tanH, out double tanV);
        float z = Vector3.Dot(d, f);
        if (z < 0.05f) return null;
        double x = Vector3.Dot(d, r) / z / tanH, y = Vector3.Dot(d, u) / z / tanV;
        return new Point((x + 1) / 2 * _host.Bounds.Width, (1 - y) / 2 * _host.Bounds.Height);
    }

    void HookMouse()
    {
        Point last = default;
        int mode = 0;   // 0 nothing, 1 looking, 2 moving an object, 3 drawing
        Handle? moving = null;
        Vector3 grabOffset = default;
        var stroke = new List<Vector3>();
        var strokePts = new List<Point>();

        _host.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(_host).Properties.IsLeftButtonPressed) return;
            e.Pointer.Capture(_host);
            _press!(e.GetPosition(_host));
        };
        _host.PointerReleased += (_, e) => { e.Pointer.Capture(null); _release!(); };
        _host.PointerMoved += (_, e) => _move!(e.GetPosition(_host));
        _host.PointerWheelChanged += (_, e) =>
        {
            // Shift can turn the wheel sideways, so take whichever direction moved.
            double delta = Math.Abs(e.Delta.Y) > Math.Abs(e.Delta.X) ? e.Delta.Y : e.Delta.X;
            _wheel!(delta, e.KeyModifiers.HasFlag(KeyModifiers.Control), e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        };

        _press = pos =>
        {
            last = pos;
            var dir = DirAt(pos);

            if (_draw.IsChecked == true)
            {
                mode = 3;
                stroke.Clear(); strokePts.Clear();
                stroke.Add(dir); strokePts.Add(pos);
                _strokeLine.Points = new List<Point>(strokePts);
                _strokeLine.IsVisible = true;
                return;
            }

            moving = null;
            foreach (var h in Handles())
            {
                var hd = Camera.Dir(h.Yaw(), h.Pitch());
                double ang = Math.Acos(Math.Clamp(Vector3.Dot(hd, dir), -1f, 1f)) * 180 / Math.PI;
                if (ang <= Math.Max(h.Size(), 1.5)) { moving = h; grabOffset = hd - dir; break; }
            }
            if (moving != null)
            {
                mode = 2;
                Select(moving.Key, moving.Parent);
            }
            else
            {
                mode = 1;
                if (_selected != null) { _selected = null; UpdateOverlay(); UpdateHint(); }
            }
        };

        _release = () =>
        {
            if (mode == 3)
            {
                _strokeLine.IsVisible = false;
                _draw.IsChecked = false;
                var shape = _p.Shapes.Items.Count < ShapeLayer.Max ? ShapeFactory.FromStroke(stroke) : null;
                if (shape != null)
                {
                    _p.Shapes.Enabled = true;
                    _p.Shapes.Items.Add(shape);
                    Select("Shape " + _p.Shapes.Items.Count, "Shapes");
                    _status.Text = "Shape added. Pick its fill and border on the right.";
                }
                else _status.Text = _p.Shapes.Items.Count >= ShapeLayer.Max ? $"There are already {ShapeLayer.Max} shapes." : "That was too small to be a shape. Drag a bigger outline.";
                RebuildSide();
                Changed();
            }
            else if (mode == 2) RebuildSide();   // the sliders now show the new position
            mode = 0;
        };

        _move = pos =>
        {
            if (mode == 0) return;
            if (mode == 3)
            {
                if (Math.Abs(pos.X - last.X) + Math.Abs(pos.Y - last.Y) < 3) return;
                last = pos;
                stroke.Add(DirAt(pos)); strokePts.Add(pos);
                _strokeLine.Points = new List<Point>(strokePts);
                return;
            }
            if (mode == 2 && moving != null)
            {
                var (yaw, pitch) = Camera.ToYawPitch(Vector3.Normalize(DirAt(pos) + grabOffset));
                moving.Move(Math.Round(yaw, 2), Math.Round(pitch, 2));
                Changed();
                return;
            }
            double degPerPixel = _sky.Fov / Math.Max(1, _host.Bounds.Height);
            _sky.Yaw = (_sky.Yaw - (pos.X - last.X) * degPerPixel) % 360;   // the sky follows the mouse
            _sky.Pitch = Math.Clamp(_sky.Pitch + (pos.Y - last.Y) * degPerPixel, -90, 90);
            last = pos;
            UpdateHint();
            UpdateOverlay();
            _sky.Redraw();
        };

        _wheel = (delta, ctrl, shift) =>
        {
            var sel = Selected();
            if (sel != null && ctrl)
            {
                sel.Resize(Math.Round(sel.Size() * (1 + 0.08 * delta), 2));
                RebuildSide();
                Changed();
            }
            else if (sel?.Turn != null && shift)
            {
                sel.Turn(5 * delta);
                RebuildSide();
                Changed();
            }
            else
            {
                _sky.Fov = Math.Clamp(_sky.Fov - delta * 4, 20, 120);
                UpdateHint();
                UpdateOverlay();
                _sky.Redraw();
            }
        };

        _host.DoubleTapped += (_, e) =>
        {
            if (_selected != null || _draw.IsChecked == true) return;
            _sky.Fov = 70;
            UpdateHint();
            UpdateOverlay();
            _sky.Redraw();
        };
    }

    void Select(string key, string parent)
    {
        _selected = key;
        _expanded[parent] = true;
        _expanded[key] = true;
        UpdateOverlay();
        UpdateHint();
    }

    void UpdateOverlay()
    {
        var sel = Selected();
        Point? at = sel == null ? null : ScreenAt(Camera.Dir(sel.Yaw(), sel.Pitch()));
        if (sel == null || at == null) { _selRing.IsVisible = false; return; }
        double tanV = Math.Tan(_sky.Fov * Math.PI / 360);
        double radius = Math.Max(8, Math.Tan(Math.Min(sel.Size(), 80) * Math.PI / 180) / tanV * _host.Bounds.Height / 2 * 1.15);
        _selRing.Width = _selRing.Height = radius * 2;
        Canvas.SetLeft(_selRing, at.Value.X - radius);
        Canvas.SetTop(_selRing, at.Value.Y - radius);
        _selRing.IsVisible = true;
    }

    void UpdateHint()
    {
        if (_sky.InitError != null) return;
        if (_draw.IsChecked == true) { _hint.Text = "Drawing: drag an outline on the sky and let go."; return; }
        string[] compass = { "south", "south-west", "west", "north-west", "north", "north-east", "east", "south-east" };
        double yaw = ((_sky.Yaw % 360) + 360) % 360;
        string facing = compass[(int)Math.Round(yaw / 45) % 8];
        string sel = _selected == null
            ? "Click the sun, a planet, a shape or an object to drag it."
            : $"{_selected} selected: drag to move, Ctrl+scroll to resize, Shift+scroll to turn.";
        _hint.Text = $"Drag empty sky to look, scroll to zoom, double-click for 70\u00B0.  {sel}\nField of view {_sky.Fov:0}\u00B0, facing {facing}, pitch {_sky.Pitch:0}\u00B0";
    }

    // ------------------------------------------------------------------ preset handling

    void Changed()
    {
        _sky.Preset = _p;
        UpdateOverlay();
        _sky.Redraw();
    }

    void SetPreset(SkyPreset p)
    {
        _p = p;
        _selected = null;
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

    string? HomeFolder() => !string.IsNullOrWhiteSpace(_settings.ExportFolder) && Directory.Exists(_settings.ExportFolder) ? _settings.ExportFolder : null;

    void UpdateFolderTip() =>
        ToolTip.SetTip(_folder, HomeFolder() is { } home
            ? $"Skies are saved in:\n{home}\nEach sky gets its own folder inside. Click to change."
            : "Pick one folder to keep all your skies in. Export and Save preset then stop asking where to save.");

    async Task<bool> ChooseExportFolder()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose the folder to keep your skies in", AllowMultiple = false,
        });
        string? path = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        if (path == null) return false;
        _settings.ExportFolder = path;
        _settings.Save();
        UpdateFolderTip();
        _status.Text = "Skies will be saved in " + path;
        return true;
    }

    void OpenExportFolder()
    {
        if (HomeFolder() is not { } home) { _status.Text = "No export folder chosen yet."; return; }
        string sky = System.IO.Path.Combine(home, PresetIO.SafeFolderName(_p.Name));
        try { Process.Start(new ProcessStartInfo { FileName = Directory.Exists(sky) ? sky : home, UseShellExecute = true }); }
        catch (Exception ex) { _status.Text = "Could not open the folder: " + ex.Message; }
    }

    async Task SavePreset()
    {
        string? path;
        if (HomeFolder() is { } home)
        {
            string dir = System.IO.Path.Combine(home, PresetIO.SafeFolderName(_p.Name));
            Directory.CreateDirectory(dir);
            path = System.IO.Path.Combine(dir, "sky.json");
        }
        else
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save preset", SuggestedFileName = PresetIO.SafeFolderName(_p.Name) + ".json",
                DefaultExtension = "json", FileTypeChoices = new[] { JsonType },
            });
            path = file?.TryGetLocalPath();
        }
        if (path == null) return;
        try
        {
            await File.WriteAllTextAsync(path, PresetIO.ToJson(_p));
            _status.Text = "Saved " + path;
        }
        catch (Exception ex) { _status.Text = "Save failed: " + ex.Message; }
    }

    async Task LoadPreset()
    {
        var options = new FilePickerOpenOptions { Title = "Load preset (sky.json)", AllowMultiple = false, FileTypeFilter = new[] { JsonType } };
        if (HomeFolder() is { } home) options.SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(home);
        var files = await StorageProvider.OpenFilePickerAsync(options);
        string? path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (path == null) return;
        try
        {
            SetPreset(PresetIO.FromJson(await File.ReadAllTextAsync(path)));
            _status.Text = "Loaded " + System.IO.Path.GetFileName(path);
        }
        catch (Exception ex) { _status.Text = "Load failed: " + ex.Message; }
    }

    async Task Export()
    {
        if (HomeFolder() == null && !await ChooseExportFolder()) return;
        string parent = HomeFolder()!;
        _status.Text = "Exporting...";
        try
        {
            string dir = await Exporter.Export(_p, _sky, parent);
            _status.Text = "Exported to " + dir;
        }
        catch (Exception ex) { _status.Text = "Export failed: " + ex.Message; }
    }
}
