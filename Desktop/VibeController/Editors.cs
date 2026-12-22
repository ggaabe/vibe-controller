using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Vibe;

static class Editors
{
    static Window Dialog(string title, StackPanel content) => new()
    {
        Title = title, Width = 440, SizeToContent = SizeToContent.Height, CanResize = false,
        WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content
    };

    static Button Option(string text, Action selected, bool primary = false)
    {
        var button = new Button { Content = text, MinHeight = 40 };
        if (primary) button.Classes.Add("accent");
        button.Click += (_, _) => selected();
        return button;
    }

    public static Task<Profile?> Edit(Window owner, Profile profile, Pad key, Pad layer, string app, string name)
    {
        var panel = new StackPanel { Margin = new Thickness(22), Spacing = 16 };
        var dialog = Dialog($"Edit {name}", panel);
        string scope = app == "" ? "All apps" : app;
        panel.Children.Add(new TextBlock { Text = $"{name}   ·   {scope}   ·   {(layer == 0 ? "Default" : layer + " held")}",
            FontSize = 17, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        var initial = profile.Resolve(key, layer, app);
        var types = Enum.GetValues<ActionKind>();
        var actions = new ComboBox
        {
            ItemsSource = types.Select(t => t == ActionKind.Shortcut ? "Keyboard shortcut" : new Binding(t).Label).ToArray(),
            SelectedIndex = Array.IndexOf(types, initial.Action), HorizontalAlignment = HorizontalAlignment.Stretch
        };
        panel.Children.Add(actions);
        var modifiers = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        var chord = initial.Keys.Split('+');
        var checks = KeyCodes.Modifiers.Select(m => new CheckBox
        {
            Content = m == "Super" && OperatingSystem.IsWindows() ? "Win" : m,
            IsChecked = chord.Contains(m)
        }).ToArray();
        foreach (var check in checks) modifiers.Children.Add(check);
        panel.Children.Add(modifiers);
        var keys = new ComboBox
        {
            ItemsSource = KeyCodes.All.Keys.Except(KeyCodes.Modifiers).ToList(),
            SelectedItem = initial.Keys.Length == 0 ? "Enter" : chord[^1],
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        panel.Children.Add(keys);
        var repeat = new CheckBox { Content = "Repeat while held", IsChecked = initial.Repeat };
        panel.Children.Add(repeat);
        void Changed()
        {
            var type = types[actions.SelectedIndex];
            keys.IsVisible = modifiers.IsVisible = type == ActionKind.Shortcut;
            repeat.IsVisible = type is not (ActionKind.None or ActionKind.Drag) && (key & Engine.Bumpers) == 0;
        }
        actions.SelectionChanged += (_, _) => Changed();
        Changed();

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        buttons.Children.Add(Option("Save", () =>
        {
            string combo = "";
            var kind = types[actions.SelectedIndex];
            if (kind == ActionKind.Shortcut)
            {
                var mods = KeyCodes.Modifiers.Where((_, i) => checks[i].IsChecked == true);
                combo = string.Join("+", mods.Append((string)keys.SelectedItem!));
                if (!KeyCodes.Valid(combo)) return;
            }
            dialog.Close(profile.Change(key, layer, app, new(kind, combo, repeat.IsVisible && repeat.IsChecked == true)));
        }, true));
        buttons.Children.Add(Option("Cancel", dialog.Close));
        buttons.Children.Add(Option(layer != 0 || app != "" ? "Remove override" : "Reset button", () =>
        {
            Binding? reset = layer == 0 && app == "" ? Profile.Defaults(OperatingSystem.IsWindows()).Resolve(key) : null;
            dialog.Close(profile.Change(key, layer, app, reset));
        }));
        panel.Children.Add(buttons);
        return dialog.ShowDialog<Profile?>(owner);
    }

    public static Task<string?> Scope(Window owner, Profile profile, string current, string recent)
    {
        var panel = new StackPanel { Margin = new Thickness(22), Spacing = 14 };
        var dialog = Dialog("App-specific mappings", panel);
        string identifier = OperatingSystem.IsWindows() ? "process name (without .exe)" : "window class (WM_CLASS)";
        panel.Children.Add(new TextBlock { Text = $"Enter the {identifier}. Unchanged buttons use All apps.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        var input = new TextBox { Text = current, Watermark = "Application name", MaxLength = 128 };
        var apps = profile.Bindings.Keys.Select(k => k.Split('/')[0]).Append(recent)
            .Where(s => s.Length > 0).Distinct().Order().ToList();
        if (apps.Count > 0)
        {
            var list = new ComboBox { ItemsSource = apps, PlaceholderText = "Saved or recent app",
                HorizontalAlignment = HorizontalAlignment.Stretch };
            list.SelectionChanged += (_, _) => input.Text = list.SelectedItem as string;
            panel.Children.Add(list);
        }
        panel.Children.Add(input);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        buttons.Children.Add(Option("Edit app", () =>
        {
            string id = (input.Text ?? "").Trim().ToLowerInvariant();
            if (OperatingSystem.IsWindows() && id.EndsWith(".exe")) id = id[..^4];
            if (id.Length > 0 && !id.Contains('/')) dialog.Close(id);
        }, true));
        buttons.Children.Add(Option("All apps", () => dialog.Close("")));
        buttons.Children.Add(Option("Cancel", dialog.Close));
        panel.Children.Add(buttons);
        return dialog.ShowDialog<string?>(owner);
    }

    public static Task<bool> Confirm(Window owner, string message)
    {
        var panel = new StackPanel { Margin = new Thickness(22), Spacing = 14 };
        var dialog = Dialog("Vibe Controller", panel);
        panel.Children.Add(new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        buttons.Children.Add(Option("Continue", () => dialog.Close(true), true));
        buttons.Children.Add(Option("Cancel", dialog.Close));
        panel.Children.Add(buttons);
        return dialog.ShowDialog<bool>(owner);
    }
}
