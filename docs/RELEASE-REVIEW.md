# ELVIN 1.0.0 engineering review · 31 December 2026

This release review compares resolved files with upstream records and documented controls. It is not an external audit, penetration test, formal security or legal certification, or proof of absence of defects. Recheck advisories before launch and rebuild self-contained packages for servicing fixes.

## Dependencies and distribution

- [Microsoft release metadata](https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/10.0/releases.json) lists [10.0.16](https://github.com/dotnet/core/blob/main/release-notes/10.0/10.0.16/10.0.16.md) on December 8 as a security release. Supersede 10.0.8; pin SDK 10.0.405 and SHA-256 of .NET Core and Windows Desktop runtime packs for both architectures. A patched system runtime does not service an app-local copy. WPF and WinForms notices compared with the tagged sources match ignoring whitespace.
- Locked restore with NuGet audit at all levels and `dotnet package list --project Elvin.slnx --include-transitive --vulnerable --no-restore` returned no advisory matches across five projects. Check `packages.lock.json` and each published deps file, not just the GitHub graph. The [dependency register](LICENSE-AUDIT.md) separates test tools from the four external packages per RID. Package hashes and the file inventories cover different things; check both.
- [SkiaSharp](https://github.com/mono/SkiaSharp/releases) and its Win32 native package remain at 3.119.4. The newer 4.x line is not a drop-in servicing patch. No published entries were returned by the [project advisory listing](https://github.com/mono/SkiaSharp/security/advisories) or the [Inno Setup listing](https://github.com/jrsoftware/issrc/security/advisories) during review. This does not cover every embedded upstream component. Input images come from approved local packs; hashes are checked during packaging, not continuously after installation.
- [Inno Setup 6.7.4](https://github.com/jrsoftware/issrc/releases/tag/is-6_7_4) is pinned within the 6.x line. Hosted builds check vendor signature and download hash; packaging checks compiler and engine hashes. Retain the vendor attribution, website and terms. Preserve the complete upstream notices, including native attribution and alternative license texts. Combined SkiaSharp/HarfBuzzSharp and runtime notices mention multiple licenses; that alone cannot establish which optional objects are linked or which alternative applies. Confirm any applicable source provision and native runtime redistribution obligations before public distribution. The SBOM describes resolved packages and files, not a complete native link map.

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
