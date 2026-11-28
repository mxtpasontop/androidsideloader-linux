# Rookie Sideloader (AndroidSideloader)

![GitHub last commit](https://img.shields.io/github/last-commit/nerdunit/androidsideloader)
![GitHub release (latest by date)](https://img.shields.io/github/v/release/nerdunit/androidsideloader)
[![Downloads](https://img.shields.io/github/downloads/nerdunit/androidsideloader/total.svg)](https://github.com/nerdunit/androidsideloader/releases)
![Issues](https://img.shields.io/github/issues/nerdunit/androidsideloader)

**Rookie Sideloader** (also known as **Rookie** or **RSL**) is a free, open-source Android sideloading tool for Windows and Linux. It provides a desktop interface for installing, managing, and updating Android applications, with a particular focus on standalone VR headsets such as Meta Quest.

Rookie is a legitimate, legal tool built around standard Android Debug Bridge (ADB) functionality. It does not modify, crack, or bypass any software protections. Intended use cases include developer testing, installing applications not available through official storefronts, personal backups, and managing your own app libraries. Users are solely responsible for ensuring that their use of this tool complies with all applicable laws and the terms of service of their devices.

## Features

- **Online & Offline Modes** — On first launch, a startup dialog lets you choose how to operate:
  - **Online Mode** — Connect to a remote library using a public config or your own rclone config file. Configs can be loaded from a local file, a URL, or pasted directly.
  - **Offline / Local Library Mode** — Point Rookie at a local directory of APKs and OBBs. It scans the folder, calculates sizes, fetches version codes, and caches results — no server required.
- **Gallery & List Views** — Browse apps in a visual gallery with adjustable tile sizes or a detailed sortable list. Both views support search, filters (Installed, Update Available, Downloaded, Ahead of List), favorites, one-click install and one-click uninstall.
- **Drag & Drop Installation** — Drag APK files or folders directly onto Rookie to install them to your device.
- **Download Queue** — Queue multiple downloads with real-time progress, bandwidth limiting, and the option to resume interrupted transfers.
- **Device Management** — Detect and switch between multiple connected Android devices, monitor connection status, and run custom ADB commands.
- **Backup & Restore** — Create and restore save states of installed applications.
- **YouTube Trailers** — Play trailers inside Rookie on Windows or open them in your browser on Linux.
- **Update Checks** — Rookie checks GitHub for new versions at online startup. Windows can install updates in-app. Linux opens the release page.

## Download

Grab the latest release from the [Releases](https://github.com/nerdunit/androidsideloader/releases) page.

## Linux setup

The Linux build uses [Mono WinForms](https://www.mono-project.com/docs/gui/winforms/) in an X11 or XWayland desktop session. Install Mono and libgdiplus, ADB, and the desktop utilities `xdg-open` and `gio`. Install rclone for online libraries and 7-Zip (`7zz` or `7z`) for downloads and archive operations.

On Arch Linux:

```sh
sudo pacman -S mono libgdiplus android-tools android-udev rclone 7zip xdg-utils glib2
```

Install [Android SDK Build-Tools](https://developer.android.com/tools/releases/build-tools) for APK package and version detection. Put `aapt` on `PATH` or set `ANDROID_HOME` to the SDK directory. Enable USB debugging on the Android device and accept its authorization prompt.

Build with the .NET 8 SDK or newer, then run the launcher from the build directory:

```sh
dotnet build Linux/AndroidSideloader.Linux.csproj -c Release
./bin/linux/Release/rookie
```

Pass `--offline` to open a local APK and OBB library directly. For an online library, use the startup dialog to provide a public or rclone configuration. If your public mirror requires an API key, supply a key from your mirror provider through the `ROOKIE_API_KEY` environment variable when launching Rookie. You can also set `RookieApiKey` at build time. Keep any binaries built with a private key private.

Rookie stores its settings, rclone configurations, logs, and default downloads under `${XDG_DATA_HOME:-$HOME/.local/share}/rookie`. Set `ROOKIE_DATA_DIR` to use a different directory. Choose a separate download folder and backup folder in Settings if desired.

## Important Notes

> **Antivirus False Positives** — Some antivirus software may flag Rookie due to its use of ADB, archive extraction, and runtime downloads. Both the Sideloader and the Sideloader Launcher are fully open source — you can inspect and build the code yourself.

> **Windows Folder Placement** — Rookie must be extracted to an unprotected folder on your drive. We recommend `C:\RSL\Rookie`. **Do not** use protected or cloud-synced paths such as `C:\Users\Desktop`, `C:\Program Files`, OneDrive, or Google Drive. Rookie manages its own working directory and may clean up files within it — do not place it in a folder that contains other important files.

## Windows Build Instructions

This project is built with C# / WinForms targeting **.NET Framework 4.8**.

1. Clone this repository.
2. Install the [.NET Framework 4.8 Developer Pack](https://dotnet.microsoft.com/download/dotnet-framework) if you don't already have it.
3. Open `AndroidSideloader.sln` in Visual Studio 2022 or later.

   > **Note:** If the build fails due to `packages.config`, migrate to PackageReference by right-clicking **References** in Solution Explorer and selecting **Migrate packages.config to PackageReference**.

4. Build the solution (`Ctrl + Shift + B`).
5. Run the application.

### Building with the API key (public mirror support)

Building directly from Visual Studio works for general development, but the public mirror feature requires an API key that must be embedded at compile time. Without it the app builds and runs normally — the mirror just won't be available.

To produce a build with the key embedded, use `build.cmd` instead:

1. Create a `.env` file in the project root:
   ```
   API_KEY=your-key-here
   ```
2. Run `build.cmd` (optionally pass `debug` as the first argument for a Debug build).

The script writes the key into `Properties\ApiKey.cs` before building, then scrubs it back to the empty placeholder immediately after — so the key is never left on disk or committed to source control.

## Contributing

We welcome contributions from the community. Please fork the repository, branch from the newest beta branch, make your changes, and submit a pull request.

## License

Rookie Sideloader is distributed under the **GNU General Public License v3.0** — any derivative work must also be made available as open source. See the [LICENSE](LICENSE) file for full details.
