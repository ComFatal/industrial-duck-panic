using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using IndustrialDuckPanic.Panels;
using IndustrialDuckPanic.Services;
using IndustrialDuckPanic.ViewModels;
using Microsoft.Win32;

namespace IndustrialDuckPanic;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm = new();
    private readonly ToggleButton[] _tabs;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        _tabs = [TabCharacter, TabDiscord, TabUsage, TabLegal, TabStatus];

        var args = Environment.GetCommandLineArgs();
        var demoIndex = Array.IndexOf(args, "--demo");
        var demo = demoIndex < 0 ? null : demoIndex + 1 < args.Length ? args[demoIndex + 1] : "rorqual";
        _isDemo = demo is not null;

        if (demo is null)
        {
            ApplyCompact(_vm.Settings.Compact, resize: false);
            RestoreWindow();
        }
        else if (args.Contains("--compact"))
        {
            ApplyCompact(true, resize: false);
            (Width, Height) = (240, 560);
        }
        Loaded += async (_, _) =>
        {
            if (demo is not null)
            {
                _vm.StartDemo(demo);
                if (demo == "panic") Panic.PlayDemo();
            }
            else
            {
                await _vm.StartAsync();
            }
            if (Array.IndexOf(args, "--panel") is var p and >= 0 && p + 1 < args.Length) OpenPanel(args[p + 1]);
        };
        Closing += (_, _) =>
        {
            _hotkeys?.Dispose();
            if (demo is null) { SaveWindow(); _vm.Shutdown(); }
        };
        SourceInitialized += (_, _) =>
        {
            UseDarkTitleBar();
            ApplyHotkeys();
        };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) ClosePanel(); };

        _vm.AttentionRequested += kind =>
        {
            if (_vm.Settings.SoundEnabled) AttentionService.PlaySound(kind);
            if (_vm.Settings.FlashTaskbar) AttentionService.FlashTaskbar(this);
        };

        // Leaving the character: close panels that need one.
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.IsConnected) && !_vm.IsConnected && _openTab is "discord" or "usage" or "status")
                ClosePanel();
        };
    }

    // ------------------------------------------------------------ panels

    private string? _openTab;

    private void Tab_Click(object sender, RoutedEventArgs e)
    {
        var tab = (ToggleButton)sender;
        var key = (string)tab.Tag;
        if (_openTab == key) { ClosePanel(); return; }
        OpenPanel(key);
    }

    public void OpenPanel(string key)
    {
        _openTab = key;
        foreach (var t in _tabs) t.IsChecked = (string)t.Tag == key;
        (PanelTitle.Text, PanelContent.Content) = key switch
        {
            "character" => ("Character", (object)new CharacterPanel(_vm)),
            "discord" => ("Discord", new DiscordPanel(_vm)),
            "usage" => ("Usage", new UsagePanel(_vm)),
            "legal" => ("Legal", new LegalPanel()),
            _ => ("Status", new StatusPanel(_vm)),
        };
        PanelHost.Visibility = Visibility.Visible;
    }

    private void ClosePanel()
    {
        _openTab = null;
        foreach (var t in _tabs) t.IsChecked = false;
        PanelHost.Visibility = Visibility.Collapsed;
        PanelContent.Content = null;
    }

    private void ClosePanel_Click(object sender, RoutedEventArgs e) => ClosePanel();

    // ------------------------------------------------------------ actions

    private async void Login_Click(object sender, RoutedEventArgs e) => await _vm.LoginAsync();
    private void CancelLogin_Click(object sender, RoutedEventArgs e) => _vm.CancelLogin();
    private async void Panic_Pressed(object? sender, EventArgs e) => await _vm.PanicAsync();
    private async void ImOk_Click(object sender, RoutedEventArgs e) => await _vm.ImOkAsync();
    private void Silence_Click(object sender, RoutedEventArgs e) => _vm.SilenceTackle();
    private async void PanicStatus_Click(object sender, RoutedEventArgs e) => await _vm.RetryPanicAsync();
    private async void RetryAlert_Click(object sender, RoutedEventArgs e) => await _vm.RetryFailedAlertAsync();
    private void DismissAlert_Click(object sender, RoutedEventArgs e) => _vm.DismissFailedAlert();

    private void Pin_Click(object sender, RoutedEventArgs e)
    {
        _vm.Settings.Topmost = Topmost;
        _vm.TopmostAnswered();
    }

    private void TopmostYes_Click(object sender, RoutedEventArgs e) { Topmost = true; Pin_Click(sender, e); }
    private void TopmostNo_Click(object sender, RoutedEventArgs e) { Topmost = false; Pin_Click(sender, e); }

    // ------------------------------------------------------------ compact mode

    private readonly bool _isDemo;
    private bool _compact;

    private void Compact_Click(object sender, RoutedEventArgs e)
    {
        ApplyCompact(!_compact, resize: true);
        if (!_isDemo) _vm.SaveSettings();
    }

    /// <summary>
    /// Compact: only the alerts, PANIC, I'M OK and a short status, for players who keep one small window per account.
    /// Each mode keeps its own window size.
    /// </summary>
    private void ApplyCompact(bool compact, bool resize)
    {
        var s = _vm.Settings;
        if (resize && WindowState == WindowState.Normal)
        {
            if (compact) (s.WindowWidth, s.WindowHeight) = (Width, Height);
            else (s.CompactWidth, s.CompactHeight) = (Width, Height);
        }
        _compact = compact;
        if (!_isDemo) s.Compact = compact;

        var full = compact ? Visibility.Collapsed : Visibility.Visible;
        foreach (var tab in new[] { TabCharacter, TabDiscord, TabUsage, TabLegal }) tab.Visibility = full;
        StatusLabel.Visibility = full;
        Switch.Visibility = full;
        FooterCharacter.Visibility = full;
        TackleArea.Margin = compact ? new Thickness(8, 8, 8, 0) : new Thickness(14, 16, 14, 0);
        TackleRow.Height = compact ? 36 : 40;
        CompactButton.IsChecked = compact;
        CompactGlyph.Text = compact ? "" : "";
        CompactButton.ToolTip = compact ? "Full window: tabs and settings" : "Compact window: status, PANIC and I'M OK only";
        (MinWidth, MinHeight) = compact ? (200.0, 400.0) : (340.0, 560.0);
        if (compact && _openTab is not null and not "status") ClosePanel();

        if (resize && WindowState == WindowState.Normal)
        {
            Width = compact ? (s.CompactWidth is > 150 and < 4000 ? s.CompactWidth.Value : 240) : (s.WindowWidth is > 300 and < 4000 ? s.WindowWidth.Value : 430);
            Height = compact ? (s.CompactHeight is > 300 and < 4000 ? s.CompactHeight.Value : 560) : (s.WindowHeight is > 400 and < 4000 ? s.WindowHeight.Value : 720);
        }
    }

    // ------------------------------------------------------------ global hotkeys

    private HotkeyService? _hotkeys;
    private DateTime _panicHotkeyArmedUntil;

    /// <summary>(Re)registers the hotkeys from the settings. Returns one line per hotkey for the Status panel.</summary>
    public string ApplyHotkeys()
    {
        if (_isDemo) return "";
        _hotkeys ??= new HotkeyService(this);
        _hotkeys.UnregisterAll();
        var s = _vm.Settings;
        if (!s.HotkeysEnabled) return "Hotkeys are off.";
        return RegisterHotkey("PANIC (press twice)", s.PanicHotkey, OnPanicHotkey) + "\n" + RegisterHotkey("I'M OK", s.ImOkHotkey, OnImOkHotkey);
    }

    public void SuspendHotkeys() => _hotkeys?.UnregisterAll();

    private string RegisterHotkey(string label, string? text, Action action)
    {
        if (HotkeyService.Parse(text) is not { } gesture) return $"{label}: no hotkey set.";
        var keys = HotkeyService.Format(gesture);
        return _hotkeys!.Register(gesture, action)
            ? $"{label}: {keys} ✓"
            : $"{label}: {keys} is already used by another program or another window. Pick another one.";
    }

    /// <summary>First press lifts the cover and beeps; a second press within 2 seconds sends PANIC.</summary>
    private async void OnPanicHotkey()
    {
        if (!_vm.IsConnected) return;
        if (!_vm.IsRorqual)
        {
            _vm.ShowToast("PANIC hotkey: PANIC is only for the Rorqual.", error: true);
            if (_vm.Settings.SoundEnabled) AttentionService.PlaySound(AttentionKind.SendFailed);
            return;
        }
        var now = DateTime.UtcNow;
        if (now < _panicHotkeyArmedUntil)
        {
            _panicHotkeyArmedUntil = DateTime.MinValue;
            await _vm.PanicAsync();
            return;
        }
        _panicHotkeyArmedUntil = now.AddSeconds(2);
        Panic.LiftCover();
        if (_vm.Settings.SoundEnabled) AttentionService.PlaySound(AttentionKind.HotkeyArmed);
        _vm.ShowToast("PANIC hotkey: press it again within 2 seconds to send.");
    }

    private async void OnImOkHotkey()
    {
        if (_vm.IsConnected) await _vm.ImOkAsync();
    }

    private void LoadConfig_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            FileName = "IDP.config",
            Filter = "Industrial Duck Panic configuration (*.config;*.conf)|*.config;*.conf|All files (*.*)|*.*",
            Title = "Load the IDP.config file",
        };
        if (dialog.ShowDialog(this) != true) return;
        var (ok, message) = _vm.LoadConfigFile(dialog.FileName);
        _vm.ShowToast(message, error: !ok);
    }

    // ------------------------------------------------------------ window state

    private void RestoreWindow()
    {
        var s = _vm.Settings;
        if (_compact)
        {
            Width = s.CompactWidth is > 150 and < 4000 ? s.CompactWidth.Value : 240;
            Height = s.CompactHeight is > 300 and < 4000 ? s.CompactHeight.Value : 560;
        }
        else
        {
            if (s.WindowWidth is > 300 and < 4000) Width = s.WindowWidth.Value;
            if (s.WindowHeight is > 400 and < 4000) Height = s.WindowHeight.Value;
        }
        if (s.WindowLeft is { } l && s.WindowTop is { } t &&
            l >= SystemParameters.VirtualScreenLeft && l < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 100 &&
            t >= SystemParameters.VirtualScreenTop && t < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 100)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = l;
            Top = t;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        Topmost = s.Topmost;
    }

    private void SaveWindow()
    {
        var s = _vm.Settings;
        var b = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        s.WindowLeft = b.Left;
        s.WindowTop = b.Top;
        if (_compact) (s.CompactWidth, s.CompactHeight) = (b.Width, b.Height);
        else (s.WindowWidth, s.WindowHeight) = (b.Width, b.Height);
        s.Topmost = Topmost;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Dark title bar with the panel colour on Windows 10/11.</summary>
    private void UseDarkTitleBar()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var on = 1;
        DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));          // DWMWA_USE_IMMERSIVE_DARK_MODE
        var caption = 0x0016191B;                                       // COLORREF 0x00BBGGRR = #1B1916
        DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));     // DWMWA_CAPTION_COLOR (Win11)
    }
}
