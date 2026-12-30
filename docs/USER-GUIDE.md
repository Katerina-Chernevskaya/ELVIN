![Royal Amethyst](../assets/branding/png/elvin-96.png)

# Living with ELVIN

1. Use only an approved build. In Windows Settings → System → About, choose **ARM64** for an ARM processor or **x64** for a 64-bit Intel/AMD PC. Do not choose based on your shell. In PowerShell run `Get-FileHash .\ELVIN-1.0.0-Setup-win-arm64.exe -Algorithm SHA256` (substitute x64 as needed). Compare every digit with the matching trusted SHA256SUMS.txt line. Stop on mismatch. The candidates are unsigned; do not bypass Windows protections.
2. Exit any running ELVIN. Run setup as yourself, choose optional shortcuts/startup, and launch from Start. No separate .NET installation required. Look in the tray overflow near the clock. Right-click the purple portrait, not the click-through cat.
3. Under **Placement**, Follow Cursor moves the reclining cat with the pointer. Stay Here remembers a spot: choose **Place Here…** and put the pointer at the destination within three seconds. Desktop Companion perches on suitable windows or falls back to the desktop. Moving the pointer wakes a follower; use **Wake Up** for a resting stationary cat.
4. Choose Original or Royal Amethyst and 96/128/160/192 DIP in Appearance and Size. Settings changes offsets, smoothing, inactivity and wake duration. Keep Curious shorter than Idle, then Sitting, then Sleeping. Apply saves; Cancel discards pending edits. Stationary time advances even while you work.
5. Hide/Show changes visibility; Pause/Resume stops/restarts activity. If invisible, check Pause, Hide, fullscreen and window coverage in Diagnostics. Check the build and playback mode there; reinstall verified files if artwork falls back. A second launch does not create a second cat.
6. In Settings → Desktop integration, opt into Windows startup and Apply. Check Diagnostics and Windows Startup Apps if blocked. Opt out before moving an executable. No updater runs. Exit before upgrading with the same architecture. Uninstall through Installed apps. `%LOCALAPPDATA%\ELVIN` holds settings.json and local logs separately; uninstall retains them. See [maintenance](INSTALLATION.md) if setup refuses a destination.

About ELVIN shows a copyable GitHub address, version, commit and local notices. [MIT](../LICENSE) covers original code, not third-party libraries or separate artwork reuse. No account, connection or subscription is required.
