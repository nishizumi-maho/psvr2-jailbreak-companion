using System.Text.Json;
using System.Text.Json.Serialization;

namespace NishizumiPSVR2Ignition;

/// <summary>
/// Persisted user settings, stored as JSON at <see cref="AppPaths.ConfigFile"/>.
/// </summary>
internal sealed class AppConfig
{
    /// <summary>Substrings matched (case-insensitive) against the friendly name of a newly
    /// enumerated USB device to decide "the PSVR2 just woke up". Kept as a list (rather than
    /// hardcoded) because Sony/driver updates have changed these strings before, and a user who
    /// hits a miss can add their own without waiting for a new release.</summary>
    public List<string> HeadsetDeviceNameMatches { get; set; } = new() { "PS VR2 Data 9", "PS VR2" };

    public bool AutoUpdateVr2jb { get; set; } = true;

    public double UpdateCheckIntervalHours { get; set; } = 12;

    public DateTime LastUpdateCheckUtc { get; set; } = DateTime.MinValue;

    public string? InstalledVr2jbTag { get; set; }

    /// <summary>Whether the app should check GitHub Releases for newer versions of itself and
    /// auto-install them. Uses the same <see cref="UpdateCheckIntervalHours"/> schedule as the
    /// vr2jb update check.</summary>
    public bool AutoUpdateApp { get; set; } = true;

    public DateTime LastAppUpdateCheckUtc { get; set; } = DateTime.MinValue;

    /// <summary>Small grace period after the headset is detected before vr2jb is launched, to
    /// give the last USB interfaces time to finish enumerating.</summary>
    public int PostDetectDelaySeconds { get; set; } = 4;

    /// <summary>Minimum time between two automatic runs, so a flaky USB re-enumeration (or the
    /// headset briefly dropping out) can't fire the jailbreak procedure twice back-to-back.</summary>
    public int DebounceSeconds { get; set; } = 25;

    public bool RunAtWindowsStartup { get; set; } = true;

    public bool HasSeenWelcome { get; set; } = false;

    /// <summary>Set once the user tells the app (via the tray menu) that the one-time,
    /// firmware-level initial jailbreak from the PSVR2Toolkit wiki has been completed. Only used
    /// to tailor guidance text - the app cannot verify headset firmware state itself.</summary>
    public bool InitialJailbreakConfirmed { get; set; } = false;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(AppPaths.ConfigFile))
            {
                var json = File.ReadAllText(AppPaths.ConfigFile);
                var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
                if (config is not null)
                {
                    return config;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"Failed to load config, using defaults: {ex.Message}");
        }

        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            AppPaths.EnsureCreated();
            var json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(AppPaths.ConfigFile, json);
        }
        catch (Exception ex)
        {
            Logger.Warn($"Failed to save config: {ex.Message}");
        }
    }
}
