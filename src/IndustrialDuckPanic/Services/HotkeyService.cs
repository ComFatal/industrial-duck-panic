using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace IndustrialDuckPanic.Services;

/// <summary>
/// System-wide hotkeys (RegisterHotKey): they work while the game has the focus. Nothing is sent to the game;
/// a hotkey only presses a button of this app.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;

    private readonly IntPtr _hwnd;
    private readonly HwndSource _source;
    private readonly Dictionary<int, Action> _actions = [];
    private int _nextId = 0x1D90;

    public HotkeyService(Window window)
    {
        _hwnd = new WindowInteropHelper(window).EnsureHandle();
        _source = HwndSource.FromHwnd(_hwnd);
        _source.AddHook(Hook);
    }

    /// <summary>Returns false when another program (or another window of this app) already uses the combination.</summary>
    public bool Register(KeyGesture gesture, Action action)
    {
        var id = _nextId++;
        var vk = (uint)KeyInterop.VirtualKeyFromKey(gesture.Key);
        if (!RegisterHotKey(_hwnd, id, ToNative(gesture.Modifiers) | MOD_NOREPEAT, vk)) return false;
        _actions[id] = action;
        return true;
    }

    public void UnregisterAll()
    {
        foreach (var id in _actions.Keys) UnregisterHotKey(_hwnd, id);
        _actions.Clear();
    }

    public void Dispose()
    {
        UnregisterAll();
        _source.RemoveHook(Hook);
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && _actions.TryGetValue(wParam.ToInt32(), out var action))
        {
            handled = true;
            action();
        }
        return IntPtr.Zero;
    }

    private static uint ToNative(ModifierKeys m) =>
        (m.HasFlag(ModifierKeys.Alt) ? MOD_ALT : 0) | (m.HasFlag(ModifierKeys.Control) ? MOD_CONTROL : 0) |
        (m.HasFlag(ModifierKeys.Shift) ? MOD_SHIFT : 0) | (m.HasFlag(ModifierKeys.Windows) ? MOD_WIN : 0);

    // ------------------------------------------------------------ text form ("Ctrl+Shift+F12")

    private static readonly KeyGestureConverter Converter = new();

    public static KeyGesture? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try { return Converter.ConvertFromInvariantString(text) as KeyGesture; }
        catch { return null; }
    }

    public static string Format(KeyGesture gesture) => Converter.ConvertToInvariantString(gesture) ?? "";

    /// <summary>
    /// Builds a hotkey from a key press in the settings. Needs at least one modifier, so a key used in game
    /// (F1, Q…) can't fire an alert by itself. Returns null for a lone modifier key or an invalid combination.
    /// </summary>
    public static KeyGesture? FromKeyPress(Key key, ModifierKeys modifiers)
    {
        if (modifiers == ModifierKeys.None) return null;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt
            or Key.LWin or Key.RWin or Key.System or Key.None) return null;
        try { return new KeyGesture(key, modifiers); }
        catch (NotSupportedException) { return null; }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
