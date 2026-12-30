# Distribution and public-readiness review

Scope: historical Phase 7B inventory and Phase 7C–7D release preparation. This is an engineering inventory, not legal clearance. The owner authorizes [MIT](../LICENSE) for original application, installer configuration, tooling and tests to the extent rights are held. Retain the copyright and permission notice in copies or substantial portions. Commercial reuse of that code is allowed; it does not convey rights in third-party components, photos, artwork or marks.

## Evidence and limits

The 23-commit baseline history, 206 tracked paths, project declarations, build and test layout, scripts, documentation, image objects and attribution/source indicators were reviewed. History connects the overlay, state machine, placement, renderer, Windows integration, UI, installer and tests to project-specific, AI-assisted work. No separately vendored code tree or attributed copied example was identified. Standard SDK scaffolding, ignore patterns and native API declarations are not evidence of exclusive authorship. No independent similarity search or complete derivation record exists. AI assistance does not guarantee originality. Review outside example provenance with the owner. No bundled font was identified; Segoe UI and Consolas are system fonts. [Artwork evidence and outstanding policy](ASSET-PROVENANCE.md).

**Publication boundary.** This repository starts with an independent source snapshot. Prior history, contact metadata, logs, release attachments, local settings and private references are not part of the export. Use a verified GitHub noreply identity. Review staged paths, text, binary metadata, workflow output and release files before publication; an inventory is not a guarantee of privacy. Keep the development archive private. See [privacy](../PRIVACY.md).

## Production inventory

Exact NuGet pages: `https://www.nuget.org/packages/{ID}/{version}` with the IDs below, substituting `win-arm64` or `win-x64` for RID. Per-target SBOMs contain concrete URLs, NuGet purls, archive SHA-256, dependency edges, app revision and file hashes. Check the [app lock](../src/Elvin.App/packages.lock.json) and the published deps file together. Only the four external packages below enter each app payload.

| Package | Version / role | Attribution and treatment |
|---|---|---|
| Microsoft.NETCore.App.Runtime.RID | 10.0.8 self-contained | .NET Foundation and Contributors; Microsoft package. MIT plus runtime notices, including native dependencies. |
| Microsoft.WindowsDesktop.App.Runtime.RID | 10.0.8 self-contained | .NET Foundation and Contributors; Microsoft package. MIT plus [WPF](https://github.com/dotnet/wpf/blob/v10.0.8/THIRD-PARTY-NOTICES.TXT) and [Windows Forms](https://github.com/dotnet/winforms/blob/v10.0.8/THIRD-PARTY-NOTICES.TXT) notices retained under notices/. |
| SkiaSharp | 3.119.4 direct in Rendering | Xamarin, Inc. and Microsoft Corporation, MIT; retain license. |
| SkiaSharp.NativeAssets.Win32 | 3.119.4 transitive | Same package-level attribution, MIT plus upstream native third-party terms. Preserve complete supplied notices, not MIT alone. |

The [notice index and Inno license](../THIRD-PARTY-NOTICES.txt) are extended during installer packaging with the exact archives' licenses and supplied third-party notices. Both payloads must agree. Framework-dependent developer builds contain only the index and Inno text; do not distribute those as releases. SBOM MIT identifiers describe top-level software packages only. Embedded Skia, runtime native binaries such as vcruntime140_cor3.dll and compiler-generated setup/uninstall internals are not individually mapped to upstream releases. Check native redistribution terms, applicable acknowledgements and any source obligations before publication or commercial repackaging. File hashes are not a license determination.

[Inno Setup 6.7.4](https://github.com/jrsoftware/issrc/blob/is-6_7_4/license.txt): Jordan Russell and Martijn Laan. Compiler build-only; setup and uninstall engines redistributed. This pinned text permits commercial use. Keep source notices and conditions, existing binary copyright and site references, acknowledge origin and mark modified versions. Do not generalize to another version; recheck terms before changes. No commercial purchase or signing identity is implied.

## Not redistributed in installers

See [test lock](../tests/Elvin.Core.Tests/packages.lock.json) for direct/transitive edges and integrity hashes. Same NuGet URL rule. These development packages impose no identified application attribution through mere test use; keep upstream terms if redistributing separately.

- SkiaSharp.NativeAssets.macOS 3.119.4 (Microsoft, MIT), transitive restore only.
- Microsoft.NET.Test.Sdk (direct), Microsoft.CodeCoverage, Microsoft.TestPlatform.ObjectModel, Microsoft.TestPlatform.TestHost 18.0.1 (Microsoft, MIT); Newtonsoft.Json 13.0.3 (James Newton-King, MIT).
- xunit (direct), xunit.assert, xunit.core, xunit.extensibility.core and xunit.extensibility.execution 2.9.3; xunit.runner.visualstudio 3.1.5 (direct); xunit.analyzers 1.18.0 (xUnit project, Apache-2.0). xunit.abstractions 2.0.3 uses a legacy floating license URL; confirm archived terms before redistributing that test package. Retain Apache license, applicable notices and change statements when redistributing Apache components.
- [.NET SDK 10.0.300](https://dotnet.microsoft.com/download/dotnet/10.0) (Microsoft, SDK terms and bundled components), [PowerShell](https://github.com/PowerShell/PowerShell) 7.4+ (MIT), [Git](https://git-scm.com/) (GPL-2.0), [GitHub CLI](https://github.com/cli/cli) (MIT) are tools, not payload files. Hosted runner tool revisions can vary. Packaging pins GitHub's MIT actions [checkout](https://github.com/actions/checkout/tree/d23441a48e516b6c34aea4fa41551a30e30af803), [setup-dotnet](https://github.com/actions/setup-dotnet/tree/26b0ec14cb23fa6904739307f278c14f94c95bf1) and [upload-artifact](https://github.com/actions/upload-artifact/tree/b7c566a772e6b6bfb58ed0dc250532a479d7789f). Ordinary CI uses the same pins; neither action bundles nor their internal libraries ship with ELVIN.

Locked restore runs NuGet audit for all package levels with warnings fatal. No advisory warning in local preflight. This is not clearance of runtime servicing, native dependencies, toolchains or future advisories. Require current independent review before release. Rebuild and reassess for each servicing change.
