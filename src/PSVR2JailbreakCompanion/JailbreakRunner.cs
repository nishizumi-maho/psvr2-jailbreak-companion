using System.Diagnostics;

namespace PSVR2JailbreakCompanion;

internal enum JailbreakOutcome
{
    Success,
    Vr2jbMissing,
    Vr2jbFailed,
}

internal sealed record JailbreakRunResult(JailbreakOutcome Outcome, int? ExitCode, string Output);

/// <summary>
/// Runs the per-boot jailbreak procedure and hands off to SteamVR.
///
/// The overall flow (run vr2jb, then open SteamVR via its steam:// URI, then launch anything the
/// user dropped in an "extras" folder) is carried over from ControllerEater's psvr2tk-jb-starter
/// (https://github.com/ControllerEater/psvr2tk-jb-starter, psvr2.py), licensed under the PolyForm
/// Noncommercial License 1.0.0. See LICENSE.md / THIRD-PARTY-NOTICES.md for full attribution.
///
/// The one thing this class deliberately does NOT do is the one-time, firmware-level "initial"
/// jailbreak (downgrading/reflashing to firmware 6.00) described on the PSVR2Toolkit wiki - that
/// carries a real risk of bricking the headset and stays a manual, human-supervised step.
/// </summary>
internal sealed class JailbreakRunner
{
    private const string SteamVrUri = "steam://rungameid/250820";

    public async Task<JailbreakRunResult> RunAsync()
    {
        var vr2jbExe = Path.Combine(AppPaths.Vr2jbDir, "vr2jb.exe");
        if (!File.Exists(vr2jbExe))
        {
            Logger.Warn($"vr2jb.exe not found at {vr2jbExe}.");
            return new JailbreakRunResult(JailbreakOutcome.Vr2jbMissing, null, "");
        }

        Logger.Info("Running vr2jb...");
        var psi = new ProcessStartInfo(vr2jbExe)
        {
            WorkingDirectory = AppPaths.Vr2jbDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        using var process = new Process { StartInfo = psi };
        var output = new System.Text.StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) output.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) output.AppendLine(e.Data); };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync();

        var log = output.ToString();
        Logger.Info($"vr2jb exited with code {process.ExitCode}.");
        if (!string.IsNullOrWhiteSpace(log))
        {
            Logger.Info($"vr2jb output:\n{log}");
        }

        if (process.ExitCode != 0)
        {
            return new JailbreakRunResult(JailbreakOutcome.Vr2jbFailed, process.ExitCode, log);
        }

        LaunchSteamVr();
        RunExtras();
        return new JailbreakRunResult(JailbreakOutcome.Success, process.ExitCode, log);
    }

    private static void LaunchSteamVr()
    {
        try
        {
            Logger.Info("Launching SteamVR...");
            Process.Start(new ProcessStartInfo(SteamVrUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to launch SteamVR: {ex.Message}");
        }
    }

    private static void RunExtras()
    {
        if (!Directory.Exists(AppPaths.ExtrasDir))
        {
            return;
        }

        var extras = Directory.GetFiles(AppPaths.ExtrasDir);
        if (extras.Length == 0)
        {
            return;
        }

        Logger.Info($"Running {extras.Length} extra(s)...");
        foreach (var extra in extras)
        {
            try
            {
                Process.Start(new ProcessStartInfo(extra) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Logger.Warn($"Failed to run extra \"{extra}\": {ex.Message}");
            }
        }
    }
}
