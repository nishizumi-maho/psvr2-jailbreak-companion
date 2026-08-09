namespace PSVR2JailbreakCompanion;

/// <summary>
/// Central place for every on-disk location the app touches. Everything lives under
/// %LOCALAPPDATA%\PSVR2JailbreakCompanion so installing/uninstalling never leaves files
/// scattered next to the executable (which may be read-only, e.g. in Program Files).
/// </summary>
internal static class AppPaths
{
    public static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PSVR2JailbreakCompanion");

    public static readonly string Vr2jbDir = Path.Combine(Root, "vr2jb");
    public static readonly string ExtrasDir = Path.Combine(Root, "extras");
    public static readonly string LogsDir = Path.Combine(Root, "logs");
    public static readonly string ConfigFile = Path.Combine(Root, "config.json");
    public static readonly string Vr2jbVersionFile = Path.Combine(Vr2jbDir, ".installed-version");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(Vr2jbDir);
        Directory.CreateDirectory(ExtrasDir);
        Directory.CreateDirectory(LogsDir);
    }
}
