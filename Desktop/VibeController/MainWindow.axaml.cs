using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Svg.Skia;
using Avalonia.Threading;

namespace Vibe;

public partial class MainWindow : Window
{
    static readonly string ConfigPath = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "VibeController", "desktop-v1.json");
    readonly DispatcherTimer live = new() { Interval = TimeSpan.FromMilliseconds(33) };
    readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    readonly PadOverlay overlay = new() { IsHitTestVisible = false };
    readonly Dictionary<Pad, (Button target, TextBlock label)> labels = [];
    ControllerService? service;
    Profile profile = Profile.Defaults(OperatingSystem.IsWindows());
    string scope = "", recent = "", notice = "";
    bool ps, syncing, pendingSave;
    Pad layer, hover, lit;
    LiveState last = new();

    public MainWindow()
    {
        InitializeComponent();
        // A wide SVG must not size the scroll viewer taller than the window.
        SizeChanged += (_, e) => MapArea.MaxHeight = Math.Max(394, e.NewSize.Height - 330);
        if (File.Exists(ConfigPath))
        {
            try { profile = Profile.Load(ConfigPath); }
            catch (Exception)
            {
                notice = "Saved profile could not be read. Using defaults until you save changes.";
            }
        }
        Drawing.Children.Add(overlay);
        SetLayout(false);
        ShowSettings();
        Drawing.PointerMoved += (_, e) => FocusButton(overlay.Hit(e.GetPosition(overlay)));
        Drawing.PointerExited += (_, _) => FocusButton(Pad.None);
        Drawing.PointerPressed += async (_, e) =>
        {
            var key = overlay.Hit(e.GetPosition(overlay));
            if (key != 0) await Remap(key);
        };
        foreach (var picker in new[] { BaseLayer, LeftLayer, RightLayer })
            picker.IsCheckedChanged += (_, _) => UpdateMap();
        Artwork.SelectionChanged += (_, _) => UpdateMap();
        EnabledSwitch.IsCheckedChanged += (_, _) =>
        {
            if (service != null) service.Enabled = EnabledSwitch.IsChecked == true;
        };
        Scope.IsVisible = !ControllerService.Wayland;
        Scope.Click += async (_, _) =>
        {
            if (await Editors.Scope(this, profile, scope, recent) is not string next) return;
            scope = next;
            RefreshLabels();
        };
        foreach (var slider in new[] { Primary, Precision, Dead })
            slider.ValueChanged += (_, _) => UpdateSettings();
        foreach (var toggle in new[] { Boost, Swap, Accel, Rumble })
            toggle.IsCheckedChanged += (_, _) => UpdateSettings();

        Reset.Click += async (_, _) =>
        {
            if (await Editors.Confirm(this, "Restore Gabe’s Defaults? This replaces all desktop mappings and cursor settings."))
                Replace(Profile.Defaults(OperatingSystem.IsWindows()));
        };
        Import.Click += async (_, _) => await ImportProfile();
        Export.Click += async (_, _) => await ExportProfile();
        saveTimer.Tick += (_, _) => Save();
        live.Tick += (_, _) => Refresh();
        Opened += (_, _) =>
        {
            try
            {
                service = new ControllerService(profile);
                live.Start();
                Refresh();
            }
            catch (Exception e)
            {
                EnabledSwitch.IsChecked = false;
                EnabledSwitch.IsEnabled = false;
                Connection.Text = "Input unavailable";
                Status.Text = e.Message;
            }
        };
        Closed += (_, _) =>
        {
            live.Stop();
            service?.Dispose();
            Save();
        };
    }

    void Refresh()
    {
        service!.PumpDevices();
        var state = service.State;
        var nextLit = state.Sample.Buttons | service.TakeFlashes();
        if (state == last && nextLit == lit && Status.Text != null && Status.Text.Length > 0) return;
        if (state.App != "" && !IsActive) recent = state.App;
        last = state;
        lit = nextLit;
        Connection.Text = state.Error != "" ? "Input unavailable" :
            state.Device == "" ? "Connect an Xbox or PlayStation controller" : state.Device;
        Status.Text = state.Error != "" ? state.Error : notice != "" ? notice :
            state.Backend + (state.App != "" ? $"    ·    {state.App}" : "");
        UpdateMap();
    }

    void UpdateMap()
    {
        bool sony = Artwork.SelectedIndex == 2 || (Artwork.SelectedIndex == 0 && last.PlayStation);
        if (sony != ps) SetLayout(sony);
        var next = Engine.Layer(last.Sample.Buttons);
        bool held = next != 0;
        foreach (var picker in new[] { BaseLayer, LeftLayer, RightLayer })
        {
            var id = picker == LeftLayer ? Pad.LB : picker == RightLayer ? Pad.RB : Pad.None;
            picker.Classes.Set("preview", held && id == next);
            picker.Classes.Set("temporary", held && id != next);
        }
        if (next == 0) next = LeftLayer.IsChecked == true ? Pad.LB : RightLayer.IsChecked == true ? Pad.RB : Pad.None;
        if (layer != next)
        {
            layer = next;
            RefreshLabels();
        }
        foreach (var (key, row) in labels)
            row.target.Classes.Set("active", (key & lit) != 0);
        overlay.Update(last.Sample, lit, hover);
    }

    void SetLayout(bool sony)
    {
        ps = sony;
        string file = ps ? "playstation" : "xbox";
        using var stream = AssetLoader.Open(new Uri($"avares://VibeController/Controllers/{file}.svg"));
        ArtworkImage.Source = new SvgImage { Source = SvgSource.LoadFromStream(stream) };
        LeftLayer.Content = ps ? "L1 held" : "LB held";
        RightLayer.Content = ps ? "R1 held" : "RB held";
        overlay.SetLayout(ps);
        LeftLabels.Children.Clear();
        RightLabels.Children.Clear();
        labels.Clear();
        AddLabels(LeftLabels, [Pad.LT, Pad.LB, Pad.Home, Pad.L3, Pad.View, Pad.Up, Pad.Left, Pad.Right, Pad.Down]);
        AddLabels(RightLabels, [Pad.RT, Pad.RB, Pad.Y, Pad.X, Pad.B, Pad.Menu,
            ps ? Pad.Touchpad : Pad.Share, Pad.A, Pad.R3]);
        RefreshLabels();
    }

    string Label(Pad key) => (key, ps) switch
    {
        (Pad.A, true) => "Cross", (Pad.B, true) => "Circle", (Pad.Y, true) => "Triangle",
        (Pad.X, true) => "Square", (Pad.LB, true) => "L1", (Pad.RB, true) => "R1",
        (Pad.LT, true) => "L2", (Pad.RT, true) => "R2", (Pad.Home, true) => "PS",
        (Pad.View, true) => "Create", (Pad.Menu, true) => "Options",
        (Pad.Up or Pad.Down or Pad.Left or Pad.Right, _) => $"D-pad {key}",
        _ => key.ToString()
    };

    void AddLabels(Panel panel, Pad[] controls)
    {
        foreach (var key in controls)
        {
            var text = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
            var heading = new TextBlock { Text = Label(key), FontSize = 11, FontWeight = FontWeight.SemiBold,
                Foreground = Brush.Parse("#B8C5D6") };
            var button = new Button { Content = new StackPanel { Children = { heading, text } } };
            button.Classes.Add("binding");
            button.Click += async (_, _) => await Remap(key);
            button.PointerEntered += (_, _) => FocusButton(key);
            button.PointerExited += (_, _) => FocusButton(Pad.None);
            labels.Add(key, (button, text));
            panel.Children.Add(button);
        }
    }

    void RefreshLabels()
    {
        Scope.Content = scope == "" ? "All apps" : scope;
        foreach (var (key, row) in labels)
        {
            var action = profile.Resolve(key, layer, scope).Label;
            if (layer == key) action = "Layer modifier";
            if (OperatingSystem.IsWindows()) action = action.Replace("Super+", "Win+");
            row.label.Text = action;
            row.target.IsHitTestVisible = key != layer;
            ToolTip.SetTip(row.target, $"{Label(key)}: {action}");
        }
        FocusButton(hover);
    }

    void FocusButton(Pad key)
    {
        hover = key;
        HoverHint.Text = labels.TryGetValue(key, out var item)
            ? $"{Label(key)}   ·   {item.label.Text}" : "Select a button to remap it";
        overlay.Update(last.Sample, lit, hover);
    }

    async Task Remap(Pad key)
    {
        if (key == layer) return;
        if (await Editors.Edit(this, profile, key, layer, scope, Label(key)) is not Profile next) return;
        Apply(next);
        RefreshLabels();
    }
}
