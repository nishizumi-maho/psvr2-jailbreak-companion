# PSVR2-AutoLaunch-and-Jailbreak-NOT-Ignition


A Windows tray app that watches for your PSVR2 headset to wake up over USB and automatically runs
[`vr2jb`](https://github.com/BnuuySolutions/vr2jb) and launches SteamVR for you - no manual click
required. It also keeps `vr2jb` itself downloaded and up to date, and keeps *itself* up to date
too, so there's nothing to unzip or redownload by hand, ever.

This project merges two existing tools into one:

- **[The-Graze/PSVR2-SteamVR-AutoLaunch](https://github.com/The-Graze/PSVR2-SteamVR-AutoLaunch)** -
  the tray app + USB-detection idea (Apache-2.0).
- **[ControllerEater/psvr2tk-jb-starter](https://github.com/ControllerEater/psvr2tk-jb-starter)** -
  the "run vr2jb, then launch SteamVR, then run extras" flow (PolyForm Noncommercial 1.0.0).

...and adds automatic downloading/updating of `vr2jb` on top, so the combination is fully hands
off: turn your headset on, and by the time you put it on, SteamVR is already loading.

Full credit and license details for both projects (plus BnuuySolutions' `vr2jb`/PSVR2Toolkit and
RealSupremium's PSVR2Updater, which this app orchestrates but does not modify) are in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

> [!WARNING]
> Jailbreaking your headset carries a real risk of bricking it. This app does not perform the
> firmware-level jailbreak itself and never will - see [How it works](#how-it-works) below. Read
> the [official jailbreak instructions](https://github.com/BnuuySolutions/PSVR2Toolkit/wiki/Jailbreaking-your-headset)
> in full before doing anything to your headset's firmware. Neither this project nor the upstream
> projects it's built on are responsible for bricked or damaged hardware.

## What this solves

`vr2jb` has to be run again every time your headset powers on, because the jailbreak doesn't
survive a reboot of the headset. If you try to automate that by running it at Windows startup, it
fails, because your PC boots long before you actually put your headset on. So today you have to
remember to manually run a script *after* turning the headset on, every single time.

This app removes that step: it sits quietly in the tray from Windows startup, watches for the
headset's USB devices to appear, and only then runs the jailbreak + launches SteamVR - the same
"press headset power, wait a few seconds, put on headset" workflow you'd get on a console.

## How it works

1. **One-time, manual, done by you:** the actual jailbreak of your headset's firmware (downgrading
   to firmware 6.00 if needed, per the
   [PSVR2Toolkit wiki](https://github.com/BnuuySolutions/PSVR2Toolkit/wiki/Jailbreaking-your-headset)).
   This app walks you through it on first launch and links you to the instructions and to
   [PSVR2Updater](https://github.com/RealSupremium/PSVR2Updater), but does not automate it - it's a
   rare, higher-risk step that deserves your full attention.
2. **Automatic, done by this app, once installed:** downloads the latest `vr2jb` release straight
   from [BnuuySolutions' GitHub releases](https://github.com/BnuuySolutions/vr2jb/releases) and
   keeps it updated in the background - and does the same for itself, see
   [Self-updating](#self-updating) below.
3. **Automatic, every time you turn your headset on:** detects the headset over USB, waits a few
   seconds for it to finish enumerating, runs `vr2jb` (the same repeatable, non-persistent jailbreak
   step described on the wiki), and launches SteamVR (`steam://rungameid/250820`).
4. If `vr2jb` exits with an error, the app assumes you might not have done step 1 yet and shows a
   notification linking back to the instructions - it can't actually check your headset's firmware
   version, so treat this as a hint, not a diagnosis.

## Self-updating

Nishizumi PSVR2 Ignition checks this repository's [GitHub Releases](../../releases) on the same
schedule it uses for `vr2jb` (every 12 hours by default, plus once at startup and once whenever the
headset connects). When it finds a release tagged with a newer version than the one currently
running, it:

1. Downloads the new single-file `.exe` asset for that release.
2. Hands off to a small helper script that waits for the app to close, overwrites the running exe
   on disk with the new one, relaunches it, and cleans up after itself.
3. Exits, so the relaunch picks up the new version - the whole thing takes a couple of seconds and
   shows a tray notification before it happens.

This is on by default and needs nothing from you, but can be triggered manually from **Check for
app updates now** in the tray menu, or turned off by setting `AutoUpdateApp` to `false` in
`config.json` (see [Installing](#installing) below for where that lives). Because the update check
looks at *this* repo's releases, publishing a new version just means tagging a release here with an
asset named `NishizumiPSVR2Ignition-v{version}-win-x64.exe` (matching the `<Version>` in
[the .csproj](src/NishizumiPSVR2Ignition/NishizumiPSVR2Ignition.csproj)) and bumping that version
for the next release.

## Installing

1. Grab the latest build from [Releases](../../releases), or build it yourself (see
   [Building from source](#building-from-source)).
2. Run `NishizumiPSVR2Ignition.exe`. It installs itself to your tray and starts with Windows by
   default (toggle this from the tray menu any time).
3. Follow the welcome dialog: if you haven't jailbroken your headset yet, read the linked
   instructions first and do that before relying on this app.
4. That's it. Turn your headset on whenever you want to play.

All app data (the downloaded `vr2jb`, logs, config, and an `extras` folder for anything else you
want launched alongside SteamVR - `.lnk` shortcuts work well) lives under
`%LOCALAPPDATA%\NishizumiPSVR2Ignition`, reachable from the tray menu.

### Tray menu

- **Run jailbreak now** - manually trigger the same procedure the headset-detected event triggers,
  useful for testing.
- **Check for vr2jb updates now** - force an immediate `vr2jb` update check.
- **Check for app updates now** - force an immediate check for a newer version of this app itself
  (see [Self-updating](#self-updating)).
- **Open vr2jb / extras / logs folder** - quick access to the relevant folders.
- **Initial jailbreak instructions (wiki)** - opens the official guide.
- **Start with Windows** - toggles the registry `Run` entry.
- **About / Credits**.

## Building from source

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download) on Windows.

```bash
git clone <this-repo-url>
cd src/NishizumiPSVR2Ignition
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

The published exe will be under `bin\Release\net8.0-windows\win-x64\publish\`.

## Project layout

- [`src/NishizumiPSVR2Ignition/HeadsetWatcher.cs`](src/NishizumiPSVR2Ignition/HeadsetWatcher.cs) -
  USB detection, adapted from PSVR2-SteamVR-AutoLaunch.
- [`src/NishizumiPSVR2Ignition/JailbreakRunner.cs`](src/NishizumiPSVR2Ignition/JailbreakRunner.cs) -
  runs `vr2jb`, launches SteamVR, runs `extras`, based on psvr2tk-jb-starter's `psvr2.py`.
- [`src/NishizumiPSVR2Ignition/Vr2jbUpdater.cs`](src/NishizumiPSVR2Ignition/Vr2jbUpdater.cs) -
  downloads/updates `vr2jb` from GitHub Releases automatically.
- [`src/NishizumiPSVR2Ignition/SelfUpdater.cs`](src/NishizumiPSVR2Ignition/SelfUpdater.cs) -
  downloads/updates this app itself from this repo's GitHub Releases automatically.
- [`src/NishizumiPSVR2Ignition/TrayApplicationContext.cs`](src/NishizumiPSVR2Ignition/TrayApplicationContext.cs) -
  ties it all together: tray icon, menu, debouncing, first-run flow.

## Platform

Windows only (this app relies on WMI for USB detection and the registry for startup, same as
PSVR2-SteamVR-AutoLaunch). Linux/SteamOS users should use
[psvr2tk-jb-starter](https://github.com/ControllerEater/psvr2tk-jb-starter) directly, which
supports both platforms.

## License

This repository is licensed under the **PolyForm Noncommercial License 1.0.0** - see
[LICENSE.md](LICENSE.md). It also contains code adapted under the **Apache License 2.0** - see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for the full text and required attribution.

## Disclaimer

This is an unofficial, community project, not affiliated with Sony Interactive Entertainment. Use
at your own risk. Jailbreaking may void your warranty and, as noted above, carries a risk of
bricking your headset.
