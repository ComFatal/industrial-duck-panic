using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace IndustrialDuckPanic.Services;

public enum AttentionKind { Tackled, ShipLost, SendFailed, HotkeyArmed }

/// <summary>
/// Gets the pilot's attention when the app is not looked at: a short sound and a blinking taskbar button.
/// The sounds are generated in memory, so no audio file ships with the app.
/// </summary>
public static class AttentionService
{
    private static readonly Dictionary<AttentionKind, byte[]> Sounds = new()
    {
        // two-tone alarm, like a klaxon
        [AttentionKind.Tackled] = Wav((880, 0.14), (0, 0.04), (660, 0.14), (0, 0.04), (880, 0.14), (0, 0.04), (660, 0.14)),
        // long low falling tones
        [AttentionKind.ShipLost] = Wav((440, 0.25), (0, 0.05), (330, 0.25), (0, 0.05), (220, 0.5)),
        // short low buzz, twice
        [AttentionKind.SendFailed] = Wav((196, 0.18), (0, 0.08), (196, 0.18)),
        // short rising blip: "press again to confirm"
        [AttentionKind.HotkeyArmed] = Wav((990, 0.07), (1320, 0.09)),
    };

    private static SoundPlayer? _player; // kept alive while the sound plays

    public static void PlaySound(AttentionKind kind)
    {
        try
        {
            _player?.Stop();
            _player = new SoundPlayer(new MemoryStream(Sounds[kind]));
            _player.Play();
        }
        catch { /* no audio device: the light and the taskbar still work */ }
    }

    /// <summary>Blinks the taskbar button until the window is brought to the front.</summary>
    public static void FlashTaskbar(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero || window.IsActive) return;
        var info = new FLASHWINFO
        {
            cbSize = (uint)Marshal.SizeOf<FLASHWINFO>(),
            hwnd = hwnd,
            dwFlags = FLASHW_ALL | FLASHW_TIMERNOFG,
            uCount = uint.MaxValue,
            dwTimeout = 0,
        };
        FlashWindowEx(ref info);
    }

    /// <summary>16-bit mono PCM WAV made of (frequency Hz, seconds) segments; frequency 0 is silence.</summary>
    private static byte[] Wav(params (double Freq, double Seconds)[] segments)
    {
        const int rate = 22050;
        var samples = new List<short>();
        foreach (var (freq, seconds) in segments)
        {
            var n = (int)(rate * seconds);
            for (var i = 0; i < n; i++)
            {
                // short fade in/out avoids clicks
                var env = Math.Min(1.0, Math.Min(i, n - i) / (rate * 0.01));
                var v = freq <= 0 ? 0 : Math.Sin(2 * Math.PI * freq * i / rate) * 0.45 * env;
                samples.Add((short)(v * short.MaxValue));
            }
        }

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        var dataBytes = samples.Count * 2;
        w.Write("RIFF"u8); w.Write(36 + dataBytes); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(dataBytes);
        foreach (var s in samples) w.Write(s);
        w.Flush();
        return ms.ToArray();
    }

    private const uint FLASHW_ALL = 3, FLASHW_TIMERNOFG = 12;

    [StructLayout(LayoutKind.Sequential)]
    private struct FLASHWINFO
    {
        public uint cbSize;
        public IntPtr hwnd;
        public uint dwFlags;
        public uint uCount;
        public uint dwTimeout;
    }

    [DllImport("user32.dll")]
    private static extern bool FlashWindowEx(ref FLASHWINFO info);
}
