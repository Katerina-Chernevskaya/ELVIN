# ELVIN Desktop Companion — installation and verification

ELVIN 1.0.0 is free and **unsigned**. Version `1.0.0` follows the app; Diagnostics identifies the source revision. Windows may display an unknown publisher or SmartScreen warning. Verify provenance and hashes. Do not disable security controls. A checksum is not a publisher signature.

## Choose a package

Target Windows 11 ARM64 (including Snapdragon X) or x64, and Windows 10 ARM64/x64 where supported by the OS and .NET 10. Setup enforces build 19041 or later; this is not certification of every Windows edition or servicing status. Check System type in Windows Settings → System → About, not the architecture of your terminal.

| Native OS | Package in the selected output's `installers/` |
|---|---|
| ARM64 | `ELVIN-1.0.0-Setup-win-arm64.exe` |
| x64 | `ELVIN-1.0.0-Setup-win-x64.exe` |

Inno Setup 6.7.4 uses a 32-bit x86 setup process under Windows compatibility support, **not** an x86 companion. The `arm64` and `x64os` gates deliberately exclude installation of the emulated x64 app on ARM64. Both installations use 64-bit install mode. Install the matching [Microsoft .NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) first (Windows ARM64 or x64, latest stable 10.0.x, minimum 10.0.16). ELVIN does not include or download it. Microsoft runtime setup may require elevation; ELVIN setup remains offline and per-user. No SDK is required. Keep all files together. No service, scheduled task, PATH change, firewall rule or update agent is installed.

## Runtime check

Setup checks the native [apphost root](https://learn.microsoft.com/dotnet/core/tools/dotnet-environment-variables#dotnet_root-dotnet_rootx86-dotnet_root_x86-dotnet_root_x64): `DOTNET_ROOT_ARM64` or `DOTNET_ROOT_X64`, then `DOTNET_ROOT`, then native Program Files\dotnet. For nonstandard locations set the matching root for both setup and launch. Setup does not search PATH, support registry-only custom roots or execute downloaded code. It checks stable Desktop 10.0.16+ within 10.0.x, a matching or newer 10.0.x base runtime and native host, CLR and WPF PE machine fields. This is not a runtime repair or an online servicing check. Use the latest patch. An SDK alone, base runtime alone, preview or wrong architecture is insufficient. See [installed runtimes](https://learn.microsoft.com/dotnet/core/install/how-to-detect-installed-versions) and [patch selection](https://learn.microsoft.com/dotnet/core/versions/selection).

Cancel the prerequisite prompt, install the matching Desktop Runtime from Microsoft and retry. Unattended setup: add `/LOG="C:\Temp\elvin-setup.log"` with a writable directory. [Exit 7](https://jrsoftware.org/ishelp/topic_setupexitcodes.htm) means preparation failed; look for `ELVIN requires` and the architecture and download URL in the log. No application files are installed on this refusal. Do not remove a shared runtime when uninstalling ELVIN.

## Build from a clean checkout

Use Windows, PowerShell 7.4+, Git with the selected source commit, .NET 10 SDK per `global.json` (tested 10.0.405), and [Inno Setup 6.7.4](https://github.com/jrsoftware/issrc/releases/tag/is-6_7_4). The first build needs NuGet packages and both apphost packs cached or reachable. The [pinned license](https://github.com/jrsoftware/issrc/blob/is-6_7_4/license.txt) permits commercial use subject to its notice, origin and modification conditions. Review runtime notices and applicable terms again before external distribution. The compiler is not bundled in ELVIN.

The official compiler installer SHA-256 is `A549929319F9120716677C685535CA4671E4B937B5FDC87E2585F32D8EB30E8C`. Check its hash and valid Pyrsys B.V. Authenticode signature. Use the vendor's portable mode (`/CURRENTUSER /PORTABLE=1 /NOICONS` with `/DIR` pointing to a temporary compiler directory). Local packaging checks ISCC and engine hashes and the script verifies the compiler version. The [hosted workflow](RELEASING.md) extracts a temporary copy and does not publish.

```powershell
./tools/Package.ps1 -Compiler $compiler -OutputDirectory artifacts/Phase7D/candidate -Smoke
```

Set `$compiler` to the verified ISCC.exe path first. Always use a fresh directory. `-Preflight` permits local edits in a unique subfolder; never distribute trials. Use `pwsh -NoProfile -File` for a nonzero exit on failure. Reproducible configuration does not imply byte-identical output across timestamps.

Release builds treat warnings as errors, run xUnit and publish both framework-dependent RIDs without trimming, single-file bundling, symbols or AOT. Checks cover PE machines, runtime manifests, metadata, revision, 123 character files and ten embedded icon frames. `-Smoke` requires an interactive desktop and exercises startup, About and shutdown without using saved preferences or registration. ARM64 hosts need x64 emulation; x64 hosts skip ARM64 execution. `installers/` contains both setups, per-file lists, SBOMs, licenses, `packages.json` and `SHA256SUMS.txt`.

Before an upgrade or removal, keep the installation tree unchanged. Setup refuses links, junctions and ambiguous ELVIN shortcuts. A shortcut must target the installed executable without arguments. Deselecting the desktop task on upgrade removes a matching shortcut. Shell automation must be available to inspect existing shortcuts. In isolated snapshots test foreign shortcuts, a file link and a junction under assets pointing at an external sentinel. Expect refusal before maintenance and unchanged sentinel bytes. Restore a normal tree and retry. Do not test in a personal profile.

## Installation and ownership

Exit ELVIN from its tray menu, including any development copy. Run the matching package as the intended user. Review the destination and tasks. Installation uses `%LOCALAPPDATA%\Programs\ELVIN\Elvin.App.exe` and a current-user Start menu shortcut. Desktop shortcut and startup are opt-in on first install. Interactive completion offers launch by default. The existing session mutex does not identify an executable path: both development and installed instances block maintenance. Exit gracefully or cancel; setup does not kill processes. Keep ELVIN closed during maintenance.

The only startup mechanism is the `ELVIN` string in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Setup creates a quoted path only on explicit new-install selection when absent. Upgrades leave the registry preference unchanged. Existing entries, including development paths, are not replaced. To migrate deliberately, run the installed copy, open Settings → Desktop integration, check Start ELVIN with Windows and Apply. Confirm in Diagnostics. Do not repair an unrelated entry without confirming ownership. Windows startup policy can still prevent launch.

Development and installed builds share `%LOCALAPPDATA%\ELVIN\settings.json` and `elvin.log`. Setup never writes this directory. Preferences including appearance, timing, placement, saved point and visibility survive reinstall. For an intentional reset, close all copies, back up and remove **only** `settings.json` from that directory. This also resets preferences for development builds. Manage startup separately.

Upgrades use AppId `ELVIN.Desktop.Companion`, a fixed directory and numeric version comparisons. Same-version repair is allowed; an older version or architecture mismatch is refused. Uninstall before an architecture change on a migrated system. Setup rejects unrelated nonempty first-install destinations and checks the previous inventory on upgrades. Retired files are removed only when their previous hash matches. Do not store personal files in the program tree; installed paths may be replaced or removed. Windows Settings → Apps → Installed apps → ELVIN → Uninstall removes logged files, shortcuts and app registration. Only a matching quoted startup command is removed; foreign entries remain. Settings and logs are retained.

## Silent options — isolated test accounts only

Use a disposable VM or dedicated test user. For a new installation without optional tasks, pass `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /TASKS=""` to the matching installer. For an opt-in case use `/TASKS="desktopicon,startup"` instead. Omit `/TASKS` during upgrades to reuse prior shortcut choices. Silent setup does not launch ELVIN. For silent removal pass `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART` to the registered uninstaller (normally `unins000.exe` in the install directory). Wait for completion and check for exit code zero and expected filesystem and registry state.

## Manual acceptance and controlled upgrade

1. On each native architecture, start with a clean standard-user VM without .NET or developer tools. Verify hashes. Test offline. Confirm wrong-architecture rejection and no changes on cancellation. Confirm the Desktop Runtime prompt, then install the matching prerequisite separately before continuing.
2. Check portrait, location, default tasks, progress and optional launch. Expect no elevation, one Start menu item, one Installed apps entry and no startup or desktop shortcut by default. Check Diagnostics revision, artwork, native process architecture and single-instance behavior.
3. Run all three placement modes, both palettes, settings, tray, click-through and pause/resume. Set a remembered position and custom preferences. Close ELVIN and record the settings hash before maintenance.
4. In separate snapshots test opted-in startup, disabled startup, a pre-existing development command and a foreign value. Verify quoting, in-app repair only by consent, preservation on upgrade and matching-only removal. Actual startup after sign-in remains a separately authorized test.
5. Try repair and removal while running, including a development copy. Verify the graceful exit prompt, cancellation and no forced termination. Retry after tray Exit. Try same-version repair; check shortcut and installed-app counts, preferences and startup.
6. For a controlled upgrade, use a disposable checkout and local-only version `1.0.1` in `Directory.Build.props`. Build a trial with `-Preflight`, never distribute it. Include a harmless test-only content file in the lower trial and omit it in the higher one. Verify retirement, sentinel survival, settings and startup preservation and downgrade refusal. Test a damaged inventory separately. Never label fixtures official releases.
7. Uninstall interactively and silently on separate snapshots. Verify no installed binary, owned shortcuts or app entry remains; confirm the sentinel, foreign Run entry, user data and development files survive. Reinstall and verify saved preferences. Repeat silent defaults and opt-in checks with exit codes.

**Phase 7B acceptance:** The owner confirmed interactive installation, installed launch, preservation of existing preferences, uninstallation and retained settings on Windows ARM64. Native ARM64 and emulated x64 application smoke tests are separate evidence. Native x64 installation, clean machines without a runtime, silent installation and removal, reinstall, controlled upgrade, downgrade, repair, cancellation, startup ownership and actual sign-in still require isolated verification. The [deferred physical and endurance checks](PERFORMANCE.md) remain open.
