namespace NishizumiPSVR2Ignition;

internal static class Program
{
    // Single-instance guard, same idea as PSVR2-SteamVR-AutoLaunch's Program.cs.
    private const string MutexName = "Global\\NishizumiPSVR2IgnitionMutex";

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        using var mutex = new Mutex(true, MutexName, out var isNewInstance);
        if (!isNewInstance)
        {
            MessageBox.Show(
                "Nishizumi PSVR2 Ignition is already running in the system tray.",
                "Already running", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Application.Run(new TrayApplicationContext());
    }
}
