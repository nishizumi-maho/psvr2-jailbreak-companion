using System.Diagnostics;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;

namespace NishizumiPSVR2Ignition;

internal sealed record SelfUpdateCheckResult(bool UpdateAvailable, string? LatestTag, string? DownloadUrl, string? Error);

/// <summary>
/// Checks this project's own GitHub Releases for a newer tagged version and, when one is found,
/// downloads the new single-file exe and hands off to a small helper script that waits for this
/// process to exit, overwrites the exe on disk, and relaunches it. A running exe's own file can't
/// be overwritten in place on Windows, so the external-helper-script handoff is the standard way
/// portable single-file apps update themselves.
/// </summary>
internal sealed class SelfUpdater
{
    private const string ReleasesApiUrl =
        "https://api.github.com/repos/nishizumi-maho/psvr2-jailbreak-companion/releases/latest";

    // Must come before Http below - CreateHttpClient() reads CurrentVersion, and static field
    // initializers run in declaration order, so this would otherwise still be null when read.
    public static Version CurrentVersion { get; } =
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);

    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("NishizumiPSVR2Ignition", CurrentVersion.ToString()));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public async Task<SelfUpdateCheckResult> CheckForUpdateAsync()
    {
        JsonElement release;
        try
        {
            using var response = await Http.GetAsync(ReleasesApiUrl);
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadAsStringAsync();
            release = JsonDocument.Parse(body).RootElement;
        }
        catch (Exception ex)
        {
            Logger.Warn($"Could not reach GitHub to check for app updates: {ex.Message}");
            return new SelfUpdateCheckResult(false, null, null, ex.Message);
        }

        var tag = release.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
        if (tag is null || !TryParseVersion(tag, out var latestVersion))
        {
            return new SelfUpdateCheckResult(false, tag, null, "Latest release has no usable version tag");
        }

        if (!IsNewer(latestVersion, CurrentVersion))
        {
            Logger.Info($"App is already up to date ({tag}).");
            return new SelfUpdateCheckResult(false, tag, null, null);
        }

        if (!release.TryGetProperty("assets", out var assets) || assets.GetArrayLength() == 0)
        {
            return new SelfUpdateCheckResult(false, tag, null, "Latest release has no downloadable assets");
        }

        var assetUrl = PickBestAsset(assets);
        if (assetUrl is null)
        {
            return new SelfUpdateCheckResult(false, tag, null, "Could not find a usable .exe asset in the latest release");
        }

        return new SelfUpdateCheckResult(true, tag, assetUrl, null);
    }

    public async Task<string?> DownloadAsync(string downloadUrl, string tag)
    {
        var tempExe = Path.Combine(Path.GetTempPath(), $"NishizumiPSVR2Ignition-{tag}-{Guid.NewGuid():N}.exe");
        try
        {
            Logger.Info($"Downloading app update {tag} from {downloadUrl}");
            await using (var stream = await Http.GetStreamAsync(downloadUrl))
            await using (var file = File.Create(tempExe))
            {
                await stream.CopyToAsync(file);
            }

            return tempExe;
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to download app update {tag}: {ex.Message}");
            try { File.Delete(tempExe); } catch { /* best effort cleanup */ }
            return null;
        }
    }

    /// <summary>
    /// Writes and launches a detached helper script that waits for this process (by PID) to
    /// exit, copies the downloaded exe over the running one, relaunches it, and deletes itself.
    /// The caller must exit the app right after calling this so the file lock is released.
    /// </summary>
    public static void LaunchUpdateAndExit(string newExePath)
    {
        var targetExePath = Environment.ProcessPath;
        if (targetExePath is null)
        {
            Logger.Warn("Could not determine the running exe's path; skipping self-update.");
            return;
        }

        var scriptPath = Path.Combine(Path.GetTempPath(), $"nishizumi-psvr2-ignition-update-{Guid.NewGuid():N}.bat");
        const string scriptTemplate =
            """
            @echo off
            set WAITS=0
            :wait
            tasklist /FI "PID eq __PID__" 2>NUL | find "__PID__" >NUL
            if errorlevel 1 goto proceed
            set /a WAITS+=1
            if %WAITS% GEQ 60 goto proceed
            timeout /t 1 /nobreak >NUL
            goto wait
            :proceed
            copy /Y "__NEWEXE__" "__TARGET__" >NUL
            del "__NEWEXE__" >NUL 2>&1
            start "" "__TARGET__"
            (goto) 2>nul & del "%~f0"
            """;

        var script = scriptTemplate
            .Replace("__PID__", Environment.ProcessId.ToString())
            .Replace("__NEWEXE__", newExePath)
            .Replace("__TARGET__", targetExePath);

        try
        {
            File.WriteAllText(scriptPath, script);
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{scriptPath}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            Logger.Info($"Handed off to updater script, relaunching from {targetExePath}.");
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to launch the self-update helper script: {ex.Message}");
        }
    }

    /// <summary>Compares only Major.Minor.Build, ignoring Revision (this project only ever tags
    /// 3-part versions like "0.2.0", and the SDK-generated AssemblyVersion pads a 4th component
    /// that would otherwise make an identical release compare as "older" due to Revision -1 vs 0).</summary>
    private static bool IsNewer(Version latest, Version current)
    {
        Version Normalize(Version v) => new(Math.Max(v.Major, 0), Math.Max(v.Minor, 0), Math.Max(v.Build, 0));
        return Normalize(latest) > Normalize(current);
    }

    private static bool TryParseVersion(string tag, out Version version)
    {
        var trimmed = tag.Trim();
        if (trimmed.StartsWith("v", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[1..];
        }

        // Drop any pre-release/build metadata (e.g. "0.2.0-beta") since System.Version can't parse it.
        var dashIndex = trimmed.IndexOf('-');
        if (dashIndex >= 0)
        {
            trimmed = trimmed[..dashIndex];
        }

        if (Version.TryParse(trimmed, out var parsed))
        {
            version = parsed;
            return true;
        }

        version = new Version(0, 0, 0);
        return false;
    }

    /// <summary>Expects the naming convention this project's releases use:
    /// "NishizumiPSVR2Ignition-v{version}-win-x64.exe". Falls back to the first .exe asset found
    /// in case that convention ever changes.</summary>
    private static string? PickBestAsset(JsonElement assets)
    {
        string? firstExe = null;
        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
            if (url is null || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            firstExe ??= url;
            if (name.Contains("win-x64", StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }
        }

        return firstExe;
    }
}
