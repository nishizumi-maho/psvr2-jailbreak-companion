namespace PSVR2JailbreakCompanion;

internal static class Links
{
    public const string InitialJailbreakWiki =
        "https://github.com/BnuuySolutions/PSVR2Toolkit/wiki/Jailbreaking-your-headset";

    public const string Vr2jbReleases = "https://github.com/BnuuySolutions/vr2jb/releases/latest";

    public const string Psvr2UpdaterReleases = "https://github.com/RealSupremium/PSVR2Updater/releases/latest";

    public static void Open(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Logger.Warn($"Failed to open link \"{url}\": {ex.Message}");
        }
    }
}
