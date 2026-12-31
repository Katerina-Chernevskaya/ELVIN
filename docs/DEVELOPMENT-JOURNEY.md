# From a real cat to a Windows companion

The owner supplied photographs of Elvin, defined the desktop behavior and chose which AI-assisted visual iterations to keep. One important decision was what **not** to animate: the follower reclines, even though the original clip is called Trot. The artist's approved frame, not a name in a manifest, defines the pose.

The first prototype tested whether a transparent overlay could follow a pointer without taking clicks or focus. Prompt-driven iterations moved time and motion into testable Core logic. Original and Royal Amethyst sprites replaced the procedural cat without removing its fallback. Separate logical and visual states let a sleeping cat finish a natural wake rather than jumping directly between poses.

Foreground geometry came before automatic anchoring. Signed pixel coordinates, an independent support point and a safe fallback enabled Desktop Companion and natural window perching. Stay Here remembers a desktop position. Fullscreen suppression, window coverage, opt-in startup and power/session barriers added Windows-specific behavior without monitoring keys or collecting titles.

The owner reviewed real desktop behavior at acceptance gates. Automated tests protected boundaries and asset inventories; they could not prove the appearance of a pose or a real Windows sign-in. The [performance record](PERFORMANCE.md) separates measured work from assumptions. Its post-commit 60-cycle run covered 87.287 seconds of measured intervals, not hours. Rendering deduplication was assessed by scenario, not a blanket battery or CPU claim.

Earlier private self-contained packaging traded larger installers for avoiding a separate runtime. The owner verified interactive installation, launch, preference retention and removal on ARM64; x64 emulation was not native hardware evidence. Release preparation adds GitHub Actions packaging, identity, native dependencies, attribution, file hashes and an explicit [rights review](LICENSE-AUDIT.md). AI-assisted implementation did not replace owner decisions or prove originality.

## Version 1.0.0 engineering snapshot

The independent repository began with one root commit. Its release-clearance update adds offline artwork terms, a distribution test and runtime servicing, not a new companion mode. Using the same tracked-file method, that earlier revision has 3,231 production, 2,103 test and 180 probe lines, 204 xUnit cases, 138 approved asset files and two Windows targets. The historical figures below are not the new Git history.

## Historical development metrics

These counts describe development **before** this repository. Its new history starts with one source snapshot, not the development commits. The Phase 7B acceptance milestone had 23 commits, 14 roadmap entries including Phase 0 and 4B.1, four production projects, one solution test project and 199 passing xUnit tests. At Phase 7C implementation the historical count reached 24 commits and 203 passing tests.

Counting tracked C# and XAML lines including blanks, production grew from 3,128 to 3,226 lines and tests from 2,042 to 2,094; the separate probe stayed at 180. These are milestone measurements, not an effort estimate or a count of commits in this repository.

The approved tree contains 120 frame PNG paths in two palettes, not 120 unique drawings. Phase 7B packages.json records two architectures: ARM64 75,634,406 bytes and x64 81,700,089 bytes. Phase 7C resolves 16 distinct NuGet package IDs in the test graph, including SkiaSharp and its two native packages. Each distributed target has four external package entries including two framework packs. See the release packages.json for current installer sizes; never substitute baseline checksums.
