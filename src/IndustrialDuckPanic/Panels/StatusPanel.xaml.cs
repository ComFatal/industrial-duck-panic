using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IndustrialDuckPanic.Core.Logs;
using IndustrialDuckPanic.Services;
using IndustrialDuckPanic.ViewModels;
using Microsoft.Win32;

namespace IndustrialDuckPanic.Panels;

public partial class StatusPanel : UserControl
{
    private readonly MainViewModel _vm;

    public StatusPanel(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        DataContext = vm;
        Loaded += (_, _) =>
        {
            Sound.IsChecked = _vm.Settings.SoundEnabled;
            Flash.IsChecked = _vm.Settings.FlashTaskbar;
            HotkeysOn.IsChecked = _vm.Settings.HotkeysEnabled;
            PanicKey.Text = _vm.Settings.PanicHotkey ?? "";
            OkKey.Text = _vm.Settings.ImOkHotkey ?? "";
            ReapplyHotkeys();
            ShowFolder();
            UpdateText.Text = $"Version {UpdateService.CurrentVersion}";
        };
    }

    private void ShowFolder() =>
        FolderText.Text = _vm.Settings.GamelogFolder ?? GameLogWatcher.DefaultFolder;

    private void Attention_Click(object sender, RoutedEventArgs e)
    {
        _vm.Settings.SoundEnabled = Sound.IsChecked == true;
        _vm.Settings.FlashTaskbar = Flash.IsChecked == true;
        _vm.SaveSettings();
    }

    // ------------------------------------------------------------ hotkeys

    private MainWindow? Main => Window.GetWindow(this) as MainWindow;

    private void ReapplyHotkeys() => HotkeyStatus.Text = Main?.ApplyHotkeys() ?? "";

    private void Hotkeys_Click(object sender, RoutedEventArgs e)
    {
        _vm.Settings.HotkeysEnabled = HotkeysOn.IsChecked == true;
        _vm.SaveSettings();
        ReapplyHotkeys();
    }

    // While a box is being edited, the hotkeys are released, or typing the current combination would fire it.
    private void HotkeyBox_GotFocus(object sender, KeyboardFocusChangedEventArgs e) => Main?.SuspendHotkeys();

    private void HotkeyBox_LostFocus(object sender, KeyboardFocusChangedEventArgs e) => ReapplyHotkeys();

    private void HotkeyBox_KeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;
        if (key == Key.Tab && modifiers is ModifierKeys.None or ModifierKeys.Shift) return; // let Tab move the focus
        e.Handled = true;

        var box = (TextBox)sender;
        string? text;
        if (modifiers == ModifierKeys.None && key is Key.Back or Key.Delete) text = null;
        else if (HotkeyService.FromKeyPress(key, modifiers) is { } gesture) text = HotkeyService.Format(gesture);
        else return;

        box.Text = text ?? "";
        if ((string)box.Tag == "panic") _vm.Settings.PanicHotkey = text;
        else _vm.Settings.ImOkHotkey = text;
        _vm.SaveSettings();
    }

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "EVE Gamelogs folder", InitialDirectory = FolderText.Text };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        _vm.SetGamelogFolder(dialog.FolderName);
        ShowFolder();
    }

    private void FolderDefault_Click(object sender, RoutedEventArgs e)
    {
        _vm.SetGamelogFolder(null);
        ShowFolder();
    }

    private void Simulate_Click(object sender, RoutedEventArgs e) => _vm.SimulateTackle();

    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.IsEnabled = false;
        try { UpdateText.Text = await UpdateService.CheckAndApplyAsync(status => UpdateText.Text = status); }
        finally { button.IsEnabled = true; }
    }
}
