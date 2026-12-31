![ELVIN Royal Amethyst portrait](assets/branding/png/elvin-128.png)

# ELVIN Desktop Companion

**ELVIN — Chief Feline Architect** is a ginger Maine Coon for Windows 10 and 11. Choose **Follow Cursor** to follow the native pointer, **Stay Here** to remember a favorite spot, or **Desktop Companion** to perch on an eligible window with a safe desktop fallback.

Choose Original or Royal Amethyst, adjust size and response, and watch ELVIN blink, rest, sleep and wake. The transparent companion lets clicks pass through and can hide during fullscreen work. ELVIN runs offline without a service, account, keyboard capture or elevation.

## Installation

1. Check **Settings → System → About → System type** for Windows ARM64 or x64.
2. Install the matching [Microsoft .NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) first. Use the latest stable 10.0.x patch, minimum 10.0.16. ELVIN does not include or download it.
3. Download the matching installer and `SHA256SUMS.txt` from [GitHub Releases](https://github.com/Katerina-Chernevskaya/ELVIN/releases). **Version 1.0.0 is unsigned.** Compare `Get-FileHash .\ELVIN-1.0.0-Setup-win-arm64.exe -Algorithm SHA256` (substitute x64 as needed) with the published hash. Checksums do not authenticate the publisher. Stop on mismatch or if Windows blocks setup. Do not disable Windows protections.
4. Exit any running copy, install as yourself and open ELVIN from Start. Right-click the purple portrait near the clock for placement, appearance, Settings, Diagnostics or About.

Following intentionally uses a reclining pose. Fullscreen detection and window support are best effort. See [installation and verification](docs/INSTALLATION.md) or the [user guide](docs/USER-GUIDE.md).

## Project and licensing

**Developer and publisher:** Katerina Chernevskaya · © 2026 Katerina Chernevskaya. Free independent project developed with AI assistance. [MIT](LICENSE) covers original software, **not** [artwork and branding](docs/ASSET-PROVENANCE.md) or [third-party components](docs/LICENSE-AUDIT.md). No ads, telemetry, subscription or automatic updates.

[User guide](docs/USER-GUIDE.md) · [Release notes](CHANGELOG.md) · [Release procedure](docs/RELEASING.md) · [Development journey](docs/DEVELOPMENT-JOURNEY.md) · [Security](SECURITY.md) · [Contributing](CONTRIBUTING.md)

[Privacy and local data](PRIVACY.md) · [Artwork rights](ARTWORK-LICENSE.md) · [Project](https://github.com/Katerina-Chernevskaya/ELVIN)

## Development

Core owns deterministic logic, Windows isolates native queries, Rendering draws sprites, and App owns the tray, WPF windows and lifecycle. Use Windows 10/11 and .NET SDK 10.0.405 with Windows Desktop. The first restore needs NuGet access unless dependencies are cached. From the repository root:

```powershell
./tools/VerifyAssets.ps1
dotnet restore Elvin.slnx --locked-mode
dotnet build Elvin.slnx -c Release --no-restore -warnaserror
dotnet test Elvin.slnx -c Release --no-build
dotnet run --project src/Elvin.App -c Release --no-build
```

See [architecture](docs/ARCHITECTURE.md), [decisions](docs/DECISIONS.md) and [roadmap](docs/ROADMAP.md).

[Historical desktop acceptance checklists](docs/DESKTOP-CHECKLISTS.md) · [v1.0.0 platform validation](docs/RELEASE-REVIEW.md#platform-validation)
