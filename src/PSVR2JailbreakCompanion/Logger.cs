namespace PSVR2JailbreakCompanion;

/// <summary>
/// Minimal rolling-file logger. There's no need for a full logging framework here - this app has
/// a handful of call sites and the log exists mainly so a user can paste it into a bug report.
/// </summary>
internal static class Logger
{
    private static readonly object Lock = new();
    private static string? _logFile;

    private static string LogFile
    {
        get
        {
            if (_logFile is null)
            {
                AppPaths.EnsureCreated();
                _logFile = Path.Combine(AppPaths.LogsDir, $"companion-{DateTime.Now:yyyy-MM-dd}.log");
            }

            return _logFile;
        }
    }

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message) => Write("ERROR", message);

    private static void Write(string level, string message)
    {
        var line = $"{DateTime.Now:HH:mm:ss} [{level}] {message}";
        lock (Lock)
        {
            try
            {
                File.AppendAllText(LogFile, line + Environment.NewLine);
            }
            catch
            {
                // Logging must never crash the app - if the disk is unavailable there is nothing
                // more useful to do here.
            }
        }
    }
}
