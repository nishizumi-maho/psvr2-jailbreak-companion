namespace NishizumiPSVR2Ignition;

/// <summary>
/// The whole app, from a user's point of view: a tray icon that quietly watches for the headset
/// and a context menu for the handful of things a user might want to do manually.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly AppConfig _config;
    private readonly NotifyIcon _trayIcon;
    private readonly HeadsetWatcher _watcher;
    private readonly Vr2jbUpdater _updater = new();
    private readonly SelfUpdater _selfUpdater = new();
    private readonly JailbreakRunner _runner = new();
    private readonly System.Windows.Forms.Timer _updateTimer;

    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _startupItem;

    private DateTime _lastRunUtc = DateTime.MinValue;
    private bool _runInProgress;

    public TrayApplicationContext()
    {
        AppPaths.EnsureCreated();
        _config = AppConfig.Load();

        // Keep the registry in sync with the saved preference every launch, in case the exe was
        // moved (e.g. after an app update) since the Run value was last written.
        StartupManager.SetEnabled(_config.RunAtWindowsStartup);

        _statusItem = new ToolStripMenuItem("Status: starting...") { Enabled = false };
        _startupItem = new ToolStripMenuItem("Start with Windows", null, OnToggleStartup)
        {
            Checked = _config.RunAtWindowsStartup,
            CheckOnClick = true,
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add(_statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Run jailbreak now", null, async (_, _) => await TriggerRunAsync(manual: true));
        menu.Items.Add("Check for vr2jb updates now", null, async (_, _) => await CheckForUpdatesAsync(manual: true));
        menu.Items.Add("Check for app updates now", null, async (_, _) => await CheckForAppUpdateAsync(manual: true));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Open vr2jb folder", null, (_, _) => OpenFolder(AppPaths.Vr2jbDir));
        menu.Items.Add("Open extras folder", null, (_, _) => OpenFolder(AppPaths.ExtrasDir));
        menu.Items.Add("Open logs folder", null, (_, _) => OpenFolder(AppPaths.LogsDir));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Initial jailbreak instructions (wiki)", null, (_, _) => Links.Open(Links.InitialJailbreakWiki));
        menu.Items.Add(_startupItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("About / Credits", null, (_, _) => ShowAbout());
        menu.Items.Add("Exit", null, (_, _) => ExitApp());

        _trayIcon = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Nishizumi PSVR2 Ignition",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _trayIcon.DoubleClick += async (_, _) => await TriggerRunAsync(manual: true);

        _watcher = new HeadsetWatcher(_config.HeadsetDeviceNameMatches);
        _watcher.HeadsetConnected += OnHeadsetConnected;
        _watcher.Start();

        _updateTimer = new System.Windows.Forms.Timer
        {
            Interval = (int)TimeSpan.FromHours(_config.UpdateCheckIntervalHours).TotalMilliseconds,
        };
        _updateTimer.Tick += async (_, _) =>
        {
            await CheckForUpdatesAsync(manual: false);
            await CheckForAppUpdateAsync(manual: false);
        };
        _updateTimer.Start();

        SetStatus("Watching for your headset...");
        _ = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        if (!_config.HasSeenWelcome)
        {
            GuidanceForm.ShowWelcome(() =>
            {
                _config.InitialJailbreakConfirmed = true;
                _config.Save();
            });
            _config.HasSeenWelcome = true;
            _config.Save();
        }

        await CheckForUpdatesAsync(manual: false);
        await CheckForAppUpdateAsync(manual: false);
    }

    private async void OnHeadsetConnected()
    {
        Logger.Info("Headset connection detected.");
        await TriggerRunAsync(manual: false);
    }

    private async Task TriggerRunAsync(bool manual)
    {
        if (_runInProgress)
        {
            Logger.Info("Ignoring trigger - a run is already in progress.");
            return;
        }

        if (!manual && (DateTime.UtcNow - _lastRunUtc).TotalSeconds < _config.DebounceSeconds)
        {
            Logger.Info("Ignoring trigger - within debounce window of the last run.");
            return;
        }

        _runInProgress = true;
        _lastRunUtc = DateTime.UtcNow;
        try
        {
            if (!manual && _config.PostDetectDelaySeconds > 0)
            {
                SetStatus("Headset detected, waiting for it to finish waking up...");
                await Task.Delay(TimeSpan.FromSeconds(_config.PostDetectDelaySeconds));
            }

            if (!Vr2jbUpdater.IsInstalled())
            {
                SetStatus("vr2jb isn't installed yet, downloading...");
                var result = await _updater.EnsureLatestAsync(_config);
                if (!Vr2jbUpdater.IsInstalled())
                {
                    SetStatus("vr2jb is not installed and could not be downloaded.");
                    _trayIcon.ShowBalloonTip(8000, "Nishizumi PSVR2 Ignition",
                        "vr2jb isn't installed and couldn't be downloaded automatically " +
                        $"({result.Error ?? "unknown error"}). Check your internet connection, " +
                        "or grab it manually from the tray menu link.", ToolTipIcon.Error);
                    return;
                }
            }

            SetStatus("Running vr2jb...");
            var run = await _runner.RunAsync();
            switch (run.Outcome)
            {
                case JailbreakOutcome.Success:
                    SetStatus("Done - SteamVR should be starting.");
                    _trayIcon.ShowBalloonTip(5000, "Nishizumi PSVR2 Ignition",
                        "Jailbreak procedure succeeded. Launching SteamVR.", ToolTipIcon.Info);
                    break;
                case JailbreakOutcome.Vr2jbMissing:
                    SetStatus("vr2jb executable is missing.");
                    _trayIcon.ShowBalloonTip(8000, "Nishizumi PSVR2 Ignition",
                        "vr2jb.exe is missing from the install folder. Try \"Check for vr2jb " +
                        "updates now\" from the tray menu.", ToolTipIcon.Error);
                    break;
                case JailbreakOutcome.Vr2jbFailed:
                    SetStatus($"vr2jb failed (exit code {run.ExitCode}).");
                    _trayIcon.ShowBalloonTip(8000, "Nishizumi PSVR2 Ignition",
                        "vr2jb didn't succeed. If you haven't done the initial, one-time " +
                        "jailbreak yet, that's the most likely reason - click here for the guide.",
                        ToolTipIcon.Warning);
                    if (!_config.InitialJailbreakConfirmed)
                    {
                        GuidanceForm.ShowNotJailbrokenWarning();
                    }
                    break;
            }
        }
        finally
        {
            _runInProgress = false;
            await Task.Delay(TimeSpan.FromSeconds(10));
            SetStatus("Watching for your headset...");
        }
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        var previousTag = _config.InstalledVr2jbTag;
        if (!manual && !_config.AutoUpdateVr2jb)
        {
            return;
        }

        var result = await _updater.EnsureLatestAsync(_config);
        _config.LastUpdateCheckUtc = DateTime.UtcNow;
        _config.Save();

        if (result.Updated)
        {
            var message = previousTag is null
                ? $"vr2jb {result.Tag} installed."
                : $"vr2jb updated to {result.Tag}.";
            _trayIcon.ShowBalloonTip(5000, "Nishizumi PSVR2 Ignition", message, ToolTipIcon.Info);
        }
        else if (manual)
        {
            var message = result.Available
                ? $"vr2jb is already up to date ({result.Tag})."
                : $"Couldn't check for updates: {result.Error}";
            _trayIcon.ShowBalloonTip(5000, "Nishizumi PSVR2 Ignition", message,
                result.Available ? ToolTipIcon.Info : ToolTipIcon.Warning);
        }
    }

    private async Task CheckForAppUpdateAsync(bool manual)
    {
        if (!manual && !_config.AutoUpdateApp)
        {
            return;
        }

        if (_runInProgress)
        {
            // Don't restart mid-jailbreak-run; the next scheduled check will pick it back up.
            return;
        }

        var check = await _selfUpdater.CheckForUpdateAsync();
        _config.LastAppUpdateCheckUtc = DateTime.UtcNow;
        _config.Save();

        if (!check.UpdateAvailable)
        {
            if (manual)
            {
                var message = check.Error is null
                    ? $"Already on the latest version ({SelfUpdater.CurrentVersion})."
                    : $"Couldn't check for app updates: {check.Error}";
                _trayIcon.ShowBalloonTip(5000, "Nishizumi PSVR2 Ignition", message,
                    check.Error is null ? ToolTipIcon.Info : ToolTipIcon.Warning);
            }

            return;
        }

        Logger.Info($"App update {check.LatestTag} available, downloading...");
        var newExePath = await _selfUpdater.DownloadAsync(check.DownloadUrl!, check.LatestTag!);
        if (newExePath is null)
        {
            _trayIcon.ShowBalloonTip(8000, "Nishizumi PSVR2 Ignition",
                $"Couldn't download update {check.LatestTag}. Will try again later.", ToolTipIcon.Warning);
            return;
        }

        _trayIcon.ShowBalloonTip(4000, "Nishizumi PSVR2 Ignition",
            $"Updated to {check.LatestTag}. Restarting...", ToolTipIcon.Info);
        await Task.Delay(TimeSpan.FromSeconds(2));

        SelfUpdater.LaunchUpdateAndExit(newExePath);
        ExitApp();
    }

    private void OnToggleStartup(object? sender, EventArgs e)
    {
        _config.RunAtWindowsStartup = _startupItem.Checked;
        StartupManager.SetEnabled(_config.RunAtWindowsStartup);
        _config.Save();
    }

    private void SetStatus(string text)
    {
        _statusItem.Text = $"Status: {text}";
        _trayIcon.Text = Truncate($"Nishizumi PSVR2 Ignition - {text}", 127);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Links.Open(path);
    }

    private static void ShowAbout()
    {
        MessageBox.Show(
            "Nishizumi PSVR2 Ignition\n\n" +
            "Combines the auto-launch idea from The-Graze/PSVR2-SteamVR-AutoLaunch (Apache-2.0) " +
            "with the run-vr2jb-then-launch-SteamVR flow from ControllerEater/psvr2tk-jb-starter " +
            "(PolyForm Noncommercial 1.0.0), adding automatic vr2jb downloads/updates - and now " +
            "automatic updates of itself from GitHub Releases - so the whole thing runs unattended " +
            $"once your headset is jailbroken.\n\nCurrent version: {SelfUpdater.CurrentVersion}\n\n" +
            "Jailbreaking is done by BnuuySolutions' vr2jb (github.com/BnuuySolutions/vr2jb) and " +
            "PSVR2Toolkit. This app does not modify or redistribute their code - it downloads the " +
            "official release from GitHub.\n\n" +
            "See README.md and THIRD-PARTY-NOTICES.md for full credits and license text.",
            "About", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static Icon LoadIcon()
    {
        try
        {
            var path = Environment.ProcessPath;
            if (path is not null)
            {
                var icon = Icon.ExtractAssociatedIcon(path);
                if (icon is not null)
                {
                    return icon;
                }
            }
        }
        catch
        {
            // fall through to default
        }

        return SystemIcons.Application;
    }

    private void ExitApp()
    {
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _watcher.Dispose();
        _updateTimer.Stop();
        _updateTimer.Dispose();
        Application.Exit();
    }
}
