using System.Management;

namespace PSVR2JailbreakCompanion;

/// <summary>
/// Watches for the PSVR2 headset waking up over USB and raises <see cref="HeadsetConnected"/>.
///
/// The WMI event-watching approach (and the "PS VR2 Data 9" device name, which is the last of the
/// headset's several USB interfaces to finish enumerating and therefore the most reliable one to
/// key off of) comes from The-Graze's PSVR2-SteamVR-AutoLaunch
/// (https://github.com/The-Graze/PSVR2-SteamVR-AutoLaunch), licensed under Apache License 2.0.
/// See NOTICE / THIRD-PARTY-NOTICES.md for the full attribution and license text.
/// </summary>
internal sealed class HeadsetWatcher : IDisposable
{
    private readonly List<string> _nameMatches;
    private ManagementEventWatcher? _watcher;

    public event Action? HeadsetConnected;

    public HeadsetWatcher(IEnumerable<string> nameMatches)
    {
        _nameMatches = nameMatches.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
    }

    public void Start()
    {
        if (_watcher is not null)
        {
            return;
        }

        var query = new WqlEventQuery(
            "SELECT * FROM __InstanceCreationEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_USBControllerDevice'");
        _watcher = new ManagementEventWatcher(query);
        _watcher.EventArrived += OnDeviceInserted;
        _watcher.Start();
        Logger.Info("Headset USB watcher started.");
    }

    public void Stop()
    {
        if (_watcher is null)
        {
            return;
        }

        _watcher.EventArrived -= OnDeviceInserted;
        _watcher.Stop();
        _watcher.Dispose();
        _watcher = null;
        Logger.Info("Headset USB watcher stopped.");
    }

    private void OnDeviceInserted(object sender, EventArrivedEventArgs e)
    {
        string deviceName;
        try
        {
            deviceName = GetDeviceName(e);
        }
        catch (Exception ex)
        {
            Logger.Warn($"Failed to read inserted USB device name: {ex.Message}");
            return;
        }

        if (_nameMatches.Any(match => deviceName.Contains(match, StringComparison.OrdinalIgnoreCase)))
        {
            Logger.Info($"Matched headset device: \"{deviceName}\".");
            HeadsetConnected?.Invoke();
        }
    }

    private static string GetDeviceName(EventArrivedEventArgs e)
    {
        var instance = (ManagementBaseObject)e.NewEvent["TargetInstance"];
        var deviceId = instance["Dependent"].ToString()!.Split('=')[1].Trim('"');

        using var searcher = new ManagementObjectSearcher(
            $"SELECT * FROM Win32_PnPEntity WHERE DeviceID = '{deviceId.Replace("'", "''")}'");
        foreach (ManagementObject obj in searcher.Get())
        {
            return obj["Name"]?.ToString() ?? "Unknown Device";
        }

        return "Unknown Device";
    }

    public void Dispose() => Stop();
}
