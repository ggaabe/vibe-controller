using Avalonia.Platform.Storage;

namespace Vibe;

public partial class MainWindow
{
    void ShowSettings()
    {
        syncing = true;
        Primary.Value = profile.Primary;
        Precision.Value = profile.Precision;
        Dead.Value = profile.DeadZone;
        Swap.IsChecked = profile.SwapSticks;
        Accel.IsChecked = profile.Acceleration;
        Rumble.IsChecked = profile.Vibration;
        Boost.IsChecked = profile.FlickBoost;
        syncing = false;
        UpdateSettings();
    }

    void UpdateSettings()
    {
        if (syncing) return;
        PrimaryLabel.Text = $"{Primary.Value:0} px/s";
        PrecisionLabel.Text = $"{Precision.Value:0} px/s";
        DeadLabel.Text = $"{Dead.Value:P0}";
        StickRoles.Text = Swap.IsChecked == true ? "Right: primary  ·  Left: precision" : "Left: primary  ·  Right: precision";
        var next = profile with
        {
            Primary = (float)Primary.Value, Precision = (float)Precision.Value, DeadZone = (float)Dead.Value,
            SwapSticks = Swap.IsChecked == true, Acceleration = Accel.IsChecked == true,
            Vibration = Rumble.IsChecked == true, FlickBoost = Boost.IsChecked == true
        };
        if (next != profile) Apply(next);
    }

    void Apply(Profile next)
    {
        profile = next;
        service?.Configure(next);
        pendingSave = true;
        saveTimer.Stop();
        saveTimer.Start();
    }

    void Replace(Profile next)
    {
        scope = "";
        BaseLayer.IsChecked = true;
        Apply(next);
        ShowSettings();
        RefreshLabels();
    }

    void Save()
    {
        saveTimer.Stop();
        if (!pendingSave) return;
        try
        {
            profile.Save(ConfigPath);
            pendingSave = false;
            notice = "";
            Status.Text = last.Error != "" ? last.Error : last.Backend;
        }
        catch (Exception e) { Status.Text = notice = $"Couldn't save settings: {e.Message}"; }
    }

    async Task ImportProfile()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import desktop profile", AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Vibe Controller profile") { Patterns = ["*.json"] }]
        });
        if (files.FirstOrDefault()?.TryGetLocalPath() is not string path) return;
        try
        {
            var imported = Profile.Load(path);
            if (await Editors.Confirm(this, "Replace all desktop mappings and cursor settings with this profile?"))
                Replace(imported);
        }
        catch (Exception e) { Status.Text = notice = $"Couldn't import: {e.Message}"; }
    }

    async Task ExportProfile()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export desktop profile", SuggestedFileName = "Vibe-Controller.json", DefaultExtension = "json"
        });
        if (file?.TryGetLocalPath() is not string path) return;
        try { profile.Save(path); }
        catch (Exception e) { Status.Text = notice = $"Couldn't export: {e.Message}"; }
    }
}
