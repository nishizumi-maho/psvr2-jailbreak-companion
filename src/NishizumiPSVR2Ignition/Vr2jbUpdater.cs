using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.Json;

namespace NishizumiPSVR2Ignition;

internal sealed record UpdateResult(bool Updated, bool Available, string? Tag, string? Error);

/// <summary>
/// Keeps a local copy of BnuuySolutions/vr2jb (https://github.com/BnuuySolutions/vr2jb) up to
/// date automatically, so the user never has to manually download a release zip and unpack it
/// next to the launcher themselves - the one manual step the upstream psvr2tk-jb-starter project
/// still required (see its README's "grab the latest release ... extract the files" steps).
///
/// This only ever fetches the official release asset published by BnuuySolutions on GitHub; it
/// does not vendor or modify vr2jb's own code in any way.
/// </summary>
internal sealed class Vr2jbUpdater
{
    private const string ReleasesApiUrl = "https://api.github.com/repos/BnuuySolutions/vr2jb/releases/latest";
    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("NishizumiPSVR2Ignition", SelfUpdater.CurrentVersion.ToString()));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public static bool IsInstalled() => File.Exists(Path.Combine(AppPaths.Vr2jbDir, "vr2jb.exe"));

    /// <summary>
    /// Checks GitHub for the latest vr2jb release and, if it's newer than what's on disk (or
    /// nothing is on disk yet), downloads and extracts it. Safe to call frequently - it no-ops
    /// once the installed tag matches the latest tag.
    /// </summary>
    public async Task<UpdateResult> EnsureLatestAsync(AppConfig config)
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
            Logger.Warn($"Could not reach GitHub to check for vr2jb updates: {ex.Message}");
            return new UpdateResult(false, IsInstalled(), config.InstalledVr2jbTag, ex.Message);
        }

        var tag = release.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
        if (tag is null)
        {
            return new UpdateResult(false, IsInstalled(), config.InstalledVr2jbTag, "Release response had no tag_name");
        }

        if (IsInstalled() && string.Equals(tag, config.InstalledVr2jbTag, StringComparison.OrdinalIgnoreCase))
        {
            Logger.Info($"vr2jb is already up to date ({tag}).");
            return new UpdateResult(false, true, tag, null);
        }

        if (!release.TryGetProperty("assets", out var assets) || assets.GetArrayLength() == 0)
        {
            return new UpdateResult(false, IsInstalled(), config.InstalledVr2jbTag, "Latest release has no downloadable assets");
        }

        var assetUrl = PickBestAsset(assets);
        if (assetUrl is null)
        {
            return new UpdateResult(false, IsInstalled(), config.InstalledVr2jbTag, "Could not find a usable .zip asset in the latest release");
        }

        Logger.Info($"Downloading vr2jb {tag} from {assetUrl}");
        var tempZip = Path.Combine(Path.GetTempPath(), $"vr2jb-{Guid.NewGuid():N}.zip");
        try
        {
            await using (var stream = await Http.GetStreamAsync(assetUrl))
            await using (var file = File.Create(tempZip))
            {
                await stream.CopyToAsync(file);
            }

            AppPaths.EnsureCreated();
            // Extract on top of the existing folder so files no longer shipped upstream are the
            // only thing that could linger; ExtractToDirectory overwrites everything it contains.
            ExtractOverwrite(tempZip, AppPaths.Vr2jbDir);

            config.InstalledVr2jbTag = tag;
            config.Save();
            Logger.Info($"vr2jb updated to {tag}.");
            return new UpdateResult(true, true, tag, null);
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to download/extract vr2jb {tag}: {ex.Message}");
            return new UpdateResult(false, IsInstalled(), config.InstalledVr2jbTag, ex.Message);
        }
        finally
        {
            try { File.Delete(tempZip); } catch { /* best effort cleanup */ }
        }
    }

    private static void ExtractOverwrite(string zipPath, string destinationDir)
    {
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue; // directory entry
            }

            var destPath = Path.Combine(destinationDir, entry.FullName);
            var destDir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(destDir))
            {
                Directory.CreateDirectory(destDir);
            }

            entry.ExtractToFile(destPath, overwrite: true);
        }
    }

    /// <summary>
    /// The current vr2jb release ships a single zip containing both the Windows and Linux
    /// binaries side by side (vr2jb.exe, vr2jb, busybox, patcher, vr2bridge). If a future release
    /// ever splits per-platform assets, prefer one whose name mentions "windows".
    /// </summary>
    private static string? PickBestAsset(JsonElement assets)
    {
        string? firstZip = null;
        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
            if (url is null || !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            firstZip ??= url;
            if (name.Contains("windows", StringComparison.OrdinalIgnoreCase) &&
                !name.Contains("linux-only", StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }
        }

        return firstZip;
    }
}
