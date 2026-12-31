# ELVIN 1.0.0 engineering review · 31 December 2026

This release review compares resolved files with upstream records and documented controls. It is not an external audit, penetration test, formal security or legal certification, or proof of absence of defects. Recheck advisories before launch and service the external Desktop Runtime separately and rebuild for apphost or library fixes.

## Platform validation

Evidence for the published [v1.0.0 framework-dependent installers](https://github.com/Katerina-Chernevskaya/ELVIN/releases/tag/v1.0.0):

- **Manual Windows ARM64 installation — December 31, 2026:** The product owner confirmed that installation completed successfully. This closes the installation deferral only. Launch from the installed copy, preference retention, repair, uninstallation, reinstallation and restart have not been confirmed for this ARM64 package.
- **Native ARM64 startup:** A separate pre-release smoke test started the application payload. It did not exercise setup or the installed copy.
- **Hosted Windows x64:** [Automated lifecycle checks](https://github.com/Katerina-Chernevskaya/ELVIN/actions/runs/52956622303) passed for silent installation, startup, repair, shortcut changes, uninstallation and reinstallation. These are not manual ARM64 or physical x64 results.

Controlled upgrades and downgrades, clean-machine coverage, startup at sign-in and [physical and endurance scenarios](PERFORMANCE.md) remain outstanding. The [installer checklist](INSTALLATION.md) describes procedures, not pass results.

## Dependencies and distribution

- [Microsoft Windows binary exceptions](https://github.com/dotnet/core/blob/main/license-information-windows.md) cover coreclr, DiaSymReader.Native, PresentationNative, vcruntime140_cor3, wpfgfx and D3DCompiler_47_cor3, not the ordinary framework-dependent apphost. Neither shared framework ships. The SDK 10.0.405 customizes the MIT apphost template from Microsoft.NETCore.App.Host.win-arm64 or win-x64 10.0.16. Both package license and notice pairs matched by SHA-256. The payload allowlist excludes all other Microsoft binaries. Users obtain and service .NET directly from Microsoft. Recheck the [servicing baseline](https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/10.0/releases.json) before release.
- Locked restore with NuGet audit at all levels and `dotnet package list --project Elvin.slnx --include-transitive --vulnerable --no-restore` returned no advisory matches across five projects. Check `packages.lock.json` and each published deps file, not just the GitHub graph. The [dependency register](LICENSE-AUDIT.md) separates test tools from the three external package inputs per RID. Package hashes and the file inventories cover different things; check both.
- [SkiaSharp](https://github.com/mono/SkiaSharp/releases) and its Win32 native package remain at 3.119.4. The newer 4.x line is not a drop-in servicing patch. No published entries were returned by the [project advisory listing](https://github.com/mono/SkiaSharp/security/advisories) or the [Inno Setup listing](https://github.com/jrsoftware/issrc/security/advisories) during review. This does not cover every embedded upstream component. Input images come from approved local packs; hashes are checked during packaging, not continuously after installation.
- [Inno Setup 6.7.4](https://github.com/jrsoftware/issrc/blob/is-6_7_4/license.txt) permits distribution of the unmodified setup and uninstall engines with existing copyright and site references retained. Verify vendor signature, pinned hashes and full license. The [Windows SkiaSharp build](https://github.com/mono/SkiaSharp/blob/f568ac94dd768ef9a2f593537cfde2dd0d348ef5/native/windows/build.cake) enables DNG and piex, uses bundled codecs, and disables HarfBuzz, ICU and sfntly for libSkiaSharp. Retain the MIT grants, Adobe DNG attribution, IJG credit and complete native notices including Skia, expat, PNG, JPEG, WebP and zlib. No separate HarfBuzz binary ships. Alternative and optional license texts in combined notices alone do not establish a corresponding-source duty. No such duty identified for this distribution; not an exhaustive native link map. Recheck on changes.

## Controls and limits

- Both workflows use immutable action revisions, no persisted checkout credentials and read-only contents permission. Repository default workflow permission is read; workflow PR approval is disabled. Package builds run on main, version tag or explicit reviewed revision, not PR events. No workflow publishes releases. Runner images vary. Treat downloaded developer artifacts as non-release builds.
- Windows integration reads pointer and window geometry without global hooks, injection or title collection. The click-through overlay does not request focus. Settings use per-user JSON with temporary sibling replacement. Startup is opt-in, uses a quoted absolute executable path in HKCU and is suppressed in smoke tests. Setup runs at lowest privilege, respects existing startup entries, checks destination and inventory, and removes only matching startup commands. Same-user changes during maintenance remain possible. See [installation checks](INSTALLATION.md) and [physical test deferrals](PERFORMANCE.md).
- Local diagnostic errors can include paths. No automatic upload; redact before sharing. Uninstall retains user data. See [privacy](../PRIVACY.md). Review reachable commit identities, tracked text, image chunks, artifact bytes, Actions logs and release metadata for owner identifiers. Recheck each new run and draft. The branding master contains generation provenance, timestamps and identifiers; preserve them. PNG and JUMBF structure checks are not credential validation or forensic inspection of every compressed stream.

## GitHub launch checklist

Dependency graph returned project dependencies. Dependabot alerts and automated security fixes were enabled and verified; zero open alerts at review. Lock files and runtime pins still require manual review. Do not enable paid products. While private, private reporting was unavailable and CodeQL was not enabled.

After explicit visibility authorization, before publishing binaries, use **Settings → Security → Advanced Security** (also labeled **Code security**):

1. Confirm Dependency graph, Dependabot alerts and Dependabot security updates are on. Check the dependency graph and triage alerts. Review proposed upgrades; do not auto-merge.
2. Enable or verify Secret scanning and Push protection. Review alerts privately; do not bypass protections.
3. Under Code scanning → CodeQL choose Set up → Default, confirm C# and GitHub Actions where supported, enable and check the first default-branch run and coverage. Use a reviewed Windows build configuration if default analysis misses projects.
4. Enable private vulnerability reporting. Confirm Security → Advisories → Report a vulnerability is available to a non-maintainer without submitting a report. Verify the [policy](../SECURITY.md) link.

Follow [GitHub repository security guidance](https://docs.github.com/en/code-security/getting-started/securing-your-repository). If any required control is unavailable, stop before publishing and record the gap. Do not change the development archive.
