using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IndustrialDuckPanic.Core.Config;

/// <summary>Per-user settings stored in %AppData%\IndustrialDuckPanic. Secrets are protected with Windows DPAPI.</summary>
public sealed class LocalSettings
{
    [JsonPropertyName("characterId")] public int? CharacterId { get; set; }
    [JsonPropertyName("characterName")] public string? CharacterName { get; set; }
    [JsonPropertyName("refreshToken")] public string? ProtectedRefreshToken { get; set; }

    /// <summary>The active IDP.config, kept in its encrypted form.</summary>
    [JsonPropertyName("config")] public string? EncodedConfig { get; set; }

    [JsonPropertyName("allowedShips")] public Dictionary<int, string>? AllowedShips { get; set; }
    [JsonPropertyName("gamelogFolder")] public string? GamelogFolder { get; set; }

    [JsonPropertyName("windowWidth")] public double? WindowWidth { get; set; }
    [JsonPropertyName("windowHeight")] public double? WindowHeight { get; set; }
    [JsonPropertyName("windowLeft")] public double? WindowLeft { get; set; }
    [JsonPropertyName("windowTop")] public double? WindowTop { get; set; }
    [JsonPropertyName("topmost")] public bool Topmost { get; set; }
    /// <summary>True once the pilot answered the "keep above the game" question.</summary>
    [JsonPropertyName("topmostAsked")] public bool TopmostAsked { get; set; }

    [JsonPropertyName("sound")] public bool SoundEnabled { get; set; } = true;
    [JsonPropertyName("flashTaskbar")] public bool FlashTaskbar { get; set; } = true;

    /// <summary>Small window with only the status, PANIC and I'M OK. Its size is kept apart from the full window.</summary>
    [JsonPropertyName("compact")] public bool Compact { get; set; }
    [JsonPropertyName("compactWidth")] public double? CompactWidth { get; set; }
    [JsonPropertyName("compactHeight")] public double? CompactHeight { get; set; }

    /// <summary>Global hotkeys, e.g. "Ctrl+Shift+F12". PANIC needs two presses.</summary>
    [JsonPropertyName("hotkeys")] public bool HotkeysEnabled { get; set; }
    [JsonPropertyName("panicHotkey")] public string? PanicHotkey { get; set; } = "Ctrl+Shift+F12";
    [JsonPropertyName("okHotkey")] public string? ImOkHotkey { get; set; } = "Ctrl+Shift+F11";

    /// <summary>
    /// Settings for an extra window (multiboxing): the group's configuration and the preferences of the first window,
    /// but no character, no window position and no hotkeys (they would clash).
    /// </summary>
    public LocalSettings SharedCopy() => new()
    {
        EncodedConfig = EncodedConfig,
        AllowedShips = AllowedShips,
        GamelogFolder = GamelogFolder,
        Topmost = Topmost,
        TopmostAsked = TopmostAsked,
        SoundEnabled = SoundEnabled,
        FlashTaskbar = FlashTaskbar,
        Compact = Compact,
        CompactWidth = CompactWidth,
        CompactHeight = CompactHeight,
    };

    [JsonIgnore]
    public string? RefreshToken
    {
        get => Unprotect(ProtectedRefreshToken);
        set => ProtectedRefreshToken = Protect(value);
    }

    [JsonIgnore]
    public IdpConfig? Config
    {
        get
        {
            if (string.IsNullOrEmpty(EncodedConfig)) return null;
            try { return IdpConfigCodec.Decode(Convert.FromBase64String(EncodedConfig)); }
            catch { return null; }
        }
        set => EncodedConfig = value is null ? null : Convert.ToBase64String(IdpConfigCodec.Encode(value));
    }

    private static readonly byte[] Entropy = "IDP-local-v1"u8.ToArray();

    private static string? Protect(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        if (!OperatingSystem.IsWindows()) return Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
        return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), Entropy, DataProtectionScope.CurrentUser));
    }

    private static string? Unprotect(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        try
        {
            var bytes = Convert.FromBase64String(value);
            if (!OperatingSystem.IsWindows()) return Encoding.UTF8.GetString(bytes);
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes, Entropy, DataProtectionScope.CurrentUser));
        }
        catch { return null; }
    }
}

/// <summary>
/// Settings file of one window. Slot 0 is the first window (settings.json); each extra window open at the same time
/// (one per character when multiboxing) gets its own slot and file (settings-2.json, settings-3.json…).
/// </summary>
public sealed class LocalSettingsStore(string folder, int slot = 0)
{
    public static LocalSettingsStore Default(int slot = 0) =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppConstants.AppId), slot);

    public int Slot => slot;

    public string FilePath => Path.Combine(folder, slot == 0 ? "settings.json" : $"settings-{slot + 1}.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>Loads this slot's settings. A new extra slot starts from the shared part of the first window's settings.</summary>
    public LocalSettings Load()
    {
        if (TryRead(FilePath) is { } settings) return settings;
        if (slot > 0 && TryRead(new LocalSettingsStore(folder).FilePath) is { } main) return main.SharedCopy();
        return new LocalSettings();
    }

    private static LocalSettings? TryRead(string path)
    {
        try
        {
            if (File.Exists(path)) return JsonSerializer.Deserialize<LocalSettings>(File.ReadAllText(path), Json);
        }
        catch { /* corrupted file: start fresh */ }
        return null;
    }

    public void Save(LocalSettings settings)
    {
        Directory.CreateDirectory(folder);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, Json));
        File.Move(tmp, FilePath, overwrite: true);
    }
}
