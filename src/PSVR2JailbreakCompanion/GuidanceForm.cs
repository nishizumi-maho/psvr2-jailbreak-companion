namespace PSVR2JailbreakCompanion;

/// <summary>
/// A small, reusable dialog used both for the first-run welcome screen and for the "vr2jb just
/// failed, you might not have jailbroken your headset yet" warning. Keeping this as one class
/// avoids two near-identical forms drifting apart.
/// </summary>
internal sealed class GuidanceForm : Form
{
    public GuidanceForm(string title, string message, bool showConfirmButton, Action? onConfirmed)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(460, showConfirmButton ? 300 : 260);
        ShowInTaskbar = true;
        TopMost = true;

        var body = new Label
        {
            Text = message,
            AutoSize = false,
            Location = new Point(16, 16),
            Size = new Size(428, showConfirmButton ? 150 : 130),
            Font = new Font("Segoe UI", 9F),
        };

        var wikiButton = new Button
        {
            Text = "Open jailbreak instructions (wiki)",
            Location = new Point(16, body.Bottom + 12),
            Size = new Size(428, 30),
        };
        wikiButton.Click += (_, _) => Links.Open(Links.InitialJailbreakWiki);

        var updaterButton = new Button
        {
            Text = "Open PSVR2Updater releases",
            Location = new Point(16, wikiButton.Bottom + 8),
            Size = new Size(428, 30),
        };
        updaterButton.Click += (_, _) => Links.Open(Links.Psvr2UpdaterReleases);

        Controls.Add(body);
        Controls.Add(wikiButton);
        Controls.Add(updaterButton);

        var nextY = updaterButton.Bottom + 12;

        if (showConfirmButton)
        {
            var confirmButton = new Button
            {
                Text = "I've already done the initial jailbreak",
                Location = new Point(16, nextY),
                Size = new Size(428, 30),
            };
            confirmButton.Click += (_, _) =>
            {
                onConfirmed?.Invoke();
                Close();
            };
            Controls.Add(confirmButton);
            nextY = confirmButton.Bottom + 12;
        }

        var closeButton = new Button
        {
            Text = "Close",
            Location = new Point(16, nextY),
            Size = new Size(428, 30),
        };
        closeButton.Click += (_, _) => Close();
        Controls.Add(closeButton);
    }

    public static void ShowWelcome(Action onConfirmedInitialJailbreak)
    {
        var form = new GuidanceForm(
            "Welcome to PSVR2 Jailbreak Companion",
            "This app will sit quietly in your system tray. Every time it sees your PSVR2 " +
            "headset wake up over USB, it will automatically run vr2jb and then launch SteamVR " +
            "for you - no more manually clicking anything after you turn the headset on.\n\n" +
            "Before that works, your headset needs the one-time, firmware-level jailbreak " +
            "described on the wiki below. That step carries a small risk of bricking your " +
            "headset and is NOT something this app automates - please read it carefully first.",
            showConfirmButton: true,
            onConfirmed: onConfirmedInitialJailbreak);
        form.ShowDialog();
    }

    public static void ShowNotJailbrokenWarning()
    {
        var form = new GuidanceForm(
            "vr2jb didn't succeed",
            "vr2jb just exited with an error instead of jailbreaking your headset.\n\n" +
            "The most common cause is that the one-time, firmware-level initial jailbreak " +
            "hasn't been done yet (or your headset's firmware isn't on version 6.00). Check the " +
            "log in the tray menu for details, and see the instructions below if you haven't " +
            "done the initial setup yet.",
            showConfirmButton: false,
            onConfirmed: null);
        form.ShowDialog();
    }
}
