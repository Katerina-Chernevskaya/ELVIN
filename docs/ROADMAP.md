# Roadmap

- Phase 0 implemented: solution, project boundaries, xUnit and Windows CI with downloadable build output. The Phase 1 push passed hosted verification.
- Phase 1 accepted: the product owner confirmed all desktop acceptance criteria passed, including input pass-through, mixed-DPI transitions, tray controls and performance. This established the first stable baseline.
- Phase 2 manually tested by the product owner: deterministic behavior, configurable inactivity and wake timing, animation events and automated tests.
- Phase 3B manually accepted by the product owner: approved v3 sprites, manifest playback, two palettes, four logical sizes and offline fallback. This is the accepted baseline for Phase 4A.
- Phase 4A manually accepted by the product owner: WPF Settings, synchronized tray shortcuts, signed offsets, adjustable responsiveness, live behavior timing and validated per-user persistence.
- Phase 4B.1: the product owner visually approved the v2 animation pack for both palettes. The rejected v1 SitAlert is excluded.
- Phase 4B.2 manually accepted by the product owner: interruptible pose transitions, seated and sleeping wakes, intermittent reclining blinks and seated tail cycles, and v3 fallback.
- Phase 5A manually accepted by the product owner: read-only foreground awareness, monitor intersections, top-edge clearance and local diagnostics.
- Phase 5B manually accepted by the product owner: Follow Cursor, stable window-edge placement with desktop fallback, delayed Stay Here positioning, synchronized preferences and placement diagnostics.
- Phase 5C manually accepted by the product owner: natural window perching with seven approved clips in both palettes, separate support geometry, placement-aware playback, diagnostics and automatic Phase 5B fallback.
- Phase 6A accepted by the product owner: optional Windows startup, remembered Stay Here positions, fullscreen and supporting-window visibility, quick controls, settings and diagnostics. Actual startup at Windows sign-in after sign-out or restart is deferred and has not been manually verified.
- Phase 6B manually accepted by the product owner: measured scheduling and rendering, resource diagnostics, power/session barriers, display revalidation and transient recovery. Real Windows startup at sign-in, suspend/resume, session lock/unlock, physical monitor changes and multi-hour endurance testing remain deferred. See [performance verification](PERFORMANCE.md).
- Phase 7A manually accepted by the product owner: permanent Royal Amethyst application identity, embedded icon, tray and window branding, product metadata and reusable source assets.
- Phase 7B manually accepted by the product owner. ARM64 interactive install, installed launch with existing preferences, uninstall and settings retention passed. Native ARM64 and emulated x64 payload smoke checks passed. Reinstall, controlled upgrades, native x64 installation, sign-in and remaining [lifecycle checks](INSTALLATION.md) are deferred.
- Phase 7C accepted by the product owner: identity and About, MIT source scope, third-party notices, installer guards, per-architecture SBOMs and review-only packaging. No public release. See [release gates](RELEASING.md).
- Phase 7D migration accepted by the product owner: independent source snapshot, portable asset inventory, privacy and licensing review. The owner subsequently authorized publication of the unsigned [v1.0.0 release](https://github.com/Katerina-Chernevskaya/ELVIN/releases/tag/v1.0.0).
- Phase 8 — December 31, 2026: The product owner successfully installed the published framework-dependent v1.0.0 package on Windows ARM64. See [platform validation](RELEASE-REVIEW.md#platform-validation) for scope and remaining checks.
- Later: profile memory and motion on representative machines. Revisit the intentional static Following pose only with separately approved gait references. Signing requires a separate decision.
