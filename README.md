![ELVIN Royal Amethyst portrait](assets/branding/png/elvin-128.png)

# ELVIN Desktop Companion

**ELVIN — Chief Feline Architect** is a ginger Maine Coon for Windows 10 and 11. Choose **Follow Cursor** to follow the native pointer, **Stay Here** to remember a favorite spot, or **Desktop Companion** to perch on an eligible window with a safe desktop fallback.

Choose Original or Royal Amethyst, adjust size and response, and watch ELVIN blink, rest, sleep and wake. The transparent companion lets clicks pass through and can hide during fullscreen work. ELVIN runs offline without a service, account, keyboard capture or elevation.

## Installation

Download the matching installer and `SHA256SUMS.txt` from [GitHub Releases](https://github.com/Katerina-Chernevskaya/ELVIN/releases). **Version 1.0.0 is unsigned.** Compare `Get-FileHash .\ELVIN-1.0.0-Setup-win-arm64.exe -Algorithm SHA256` (substitute x64 as needed) with the published hash. Stop on mismatch or if Windows blocks setup. Do not disable Windows protections. See [installation and verification](docs/INSTALLATION.md).

**Developer and publisher:** Katerina Chernevskaya · © 2026 Katerina Chernevskaya. Free independent project developed with AI assistance. [MIT](LICENSE) covers original software, **not** [artwork and branding](docs/ASSET-PROVENANCE.md) or [third-party components](docs/LICENSE-AUDIT.md). No ads, telemetry, subscription or automatic updates.

Match **Settings → System → About → System type** to the ARM64 or x64 installer, verify SHA-256, exit any running copy and install as yourself. Install the matching [Microsoft .NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) first (Windows ARM64 or x64, latest stable 10.0.x, minimum 10.0.16). ELVIN does not include or download it. Open ELVIN from Start, then right-click the purple portrait near the clock for placement, appearance, Settings, Diagnostics or About. Following intentionally uses a reclining pose. Fullscreen detection and window support are best effort; checksums do not authenticate the publisher.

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

<details>
<summary>Engineering reference and desktop acceptance checklists</summary>

## Phase 7A branding acceptance

From the repository root with PowerShell 7 after the Release build:

```powershell
dotnet publish src/Elvin.App -c Release --no-build -o artifacts/Phase7A
./tools/VerifyBranding.ps1
& .\artifacts\Phase7A\Elvin.App.exe --smoke-test
& .\artifacts\Phase7A\Elvin.App.exe
```

1. Exit older instances before normal launch. Inspect the executable and a fresh shortcut at small and large Explorer sizes. Check Properties → Details for ELVIN and ELVIN Desktop Companion. Windows may cache old icons; compare the new path or a new shortcut before diagnosing a mismatch. No cache reset is required.
2. Check the Royal Amethyst portrait in the tray, Settings and Diagnostics title bars and task switcher. Inspect transparency and readability on available light/dark backgrounds and existing DPI configurations. Compare the [approved preview](assets/branding/size-preview.png).
3. Confirm Diagnostics shows `7A-preview-v1`, the expected commit, animation packs and performance readings. Change character palette and size: only the companion should change. Open both windows repeatedly and try a second launch; expect one tray entry.
4. Exercise the tray menu, placement notification, Hide/Show, Pause/Resume and Exit. Check click-through, focus and normal placement in all three modes. The overlay must not appear in the taskbar or Alt+Tab. Confirm the tray entry disappears on exit and relaunch works. Leave startup registration untouched.

The [branding inventory](assets/branding/README.md) is separate from character animation assets. The app embeds the multi-resolution icon and the 256 px About portrait. See the [Phase 6B verification record](docs/PERFORMANCE.md) for outstanding real-system tests.

## Launch

After building, run `dotnet run --project src/Elvin.App -c Release --no-build` in a normal PowerShell session. Alternatively run `dotnet publish src/Elvin.App -c Release --no-build -o artifacts` and open `artifacts\Elvin.App.exe`. Keep the entire publish folder together. The local publish folder requires the matching .NET 10 Desktop Runtime, not the SDK. No network connection is needed to run the published app.

Right-click the Royal Amethyst portrait in the notification area (check hidden icons). **Appearance** switches between Original and Royal Amethyst. **Size** selects Small (96), Medium (128), Large (160) or Extra Large (192 logical pixels). Both apply immediately and save locally, including while paused. Pause hides the overlay and stops polling. Resume revalidates the selected mode. Exit closes the process. Launch only one instance during testing.

## Phase 6B: performance and reliability

After the Release build, `dotnet publish src/Elvin.App -c Release --no-build -o artifacts/Phase6B`. Exit older instances and run `& .\artifacts\Phase6B\Elvin.App.exe`. Append `--smoke-test` for isolated automatic checks. See [measurements and reproducible endurance checks](docs/PERFORMANCE.md). No preference migration is required.

Diagnostics → Performance reports process resources and measured work, not compositor FPS. Rates need a second sample. The panel samples every two seconds only while open and not minimized. Pause stops desktop polling even with Diagnostics open. Power and lock notifications freeze desktop processing independently of manual Pause or Hide. Restore rechecks the pointer, attachment and display without replaying the missing interval. Actual sign-in startup remains unverified.

### Phase 6B manual acceptance

1. Check the build ID and three packs, both palettes and all sizes. Leave Settings and Diagnostics closed for an idle comparison. Open Diagnostics twice, confirm one instance, wait for rates, minimize, reopen and close repeatedly.
2. Move and stop in Follow Cursor. Verify smooth motion, correct mirroring, signed offsets, input pass-through and no focus theft. Watch presentations fall below ticks on still frames.
3. In Stay Here try timings `1/3/6/0.5`; observe rest, breathing, wake, position recall and cancelled placement. Repeat on a window edge; move and resize the support. Check token stability under coverage and recovery on support loss.
4. Combine fullscreen, manual Hide and coverage. Check zero presentations once hidden. Pause and wait two complete measurement windows: no desktop ticks, samples or presentations. Verify Settings edits do not resume the overlay. Restore preferred timings.
5. Run the optional isolated endurance probe. Check memory, handles and threads after warm-up, clean exit and single-instance relaunch. Do not infer a leak solely from working set.
6. Deferred until separately authorized: real lock/unlock, sleep/hibernate/resume, sign-out/restart and startup, physical monitor removal/return, DPI, resolution, primary display and taskbar changes. Later repeat with manual Hide and Pause, a saved point and a tracked window, checking for stale jumps and duplicates. Do not change startup registration as part of this automated check.

## Phase 6A: desktop experience

The following phase sections describe historical builds. Use a fresh build of the selected revision for regression checks. A second normal launch exits in the same Windows session.

- **Settings → Desktop integration → Start ELVIN with Windows** is off initially. Apply registers the quoted executable in your account's Windows Run key. Disable it before moving or deleting this folder. If moved, launch the new copy, check the invalid entry warning and explicitly check to repair or uncheck to remove. Diagnostics reports the actual entry, not a guarantee Windows permits launch. Windows Startup Apps or policy may block it. A registration failure is reported separately after other settings save.
- **Remember Stay Here location** defaults on. Complete **Place Here** to save the paw location relative to the display work area. Changing modes retains it. Disabling memory ignores but retains the old point; **Reset Saved Position** forgets it immediately from the tray or on Apply in Settings. Neither action forces a jump. Without memory, restart uses the pointer. Display names can change after reconnecting hardware; check Diagnostics and place again if needed.
- Both automatic hiding options default on. Fullscreen checks the foreground rectangle on ELVIN's display, not a maximized work area with a visible taskbar. Obscuration checks only window anchors, not desktop fallback. Focus alone does not hide him. Disable either option independently to keep the previous topmost behavior. Diagnostics separates detection from effective suppression.
- **Hide ELVIN** lasts until Show or exit. Show removes only manual hiding. **Pause** stops observation and playback. **Wake Up** is available when sitting or asleep, resets inactivity and uses the current family's wake without moving the pointer. Automatic hiding does not pause, detach or wake ELVIN.

### Phase 6A manual acceptance

1. Launch twice; expect one tray icon. Check build, all three packs, visibility and startup entry in Diagnostics. Open Settings, change the palette and size via tray and check the open draft. Test Cancel, Apply, keyboard navigation and validation.
2. From a stable folder with spaces, opt into startup, apply twice and check one ELVIN entry. Sign out and back in after saving work. Confirm one instance. Disable and verify removal without exiting. Optionally move a disposable registered copy and test explicit repair, then disable it.
3. Place on a negative-origin monitor. Cancel another placement. Restart, switch modes and back, resize and change DPI, taskbar or resolution. Check the same relative anchor and safe clamping. Disconnect and reconnect the display; confirm fallback then restoration. Disable memory and restart. Test reset from both tray and Settings, including Cancel.
4. Compare maximized and borderless fullscreen video on each display. Only fullscreen on ELVIN's monitor should suppress him. Exit fullscreen and wait two samples. Disable fullscreen hiding and repeat without an attached window.
5. Perch on a restored window. Focus a non-overlapping window, then cover the paw from above in Z-order. Verify hiding after two samples, same attachment token and restoration on uncover. Minimize the cover, send it behind, disable obscuration, and compare with minimizing the support (normal fallback).
6. Combine manual Hide, fullscreen and coverage. Clear them one at a time; Show must not bypass remaining causes. Pause while hidden, change settings, and check that only Resume restarts observation. Check tray movement counts settle to zero when hidden.
7. Use timings `1/3/6/0.5` in Stay Here and on an edge. Wait through sleep while hidden. Show and choose Wake Up; expect SleepToRecline or PerchWake without relocation. Check both colors, sizes, click-through, no focus theft, Follow Cursor and Exit. Restore preferred settings.

Geometry is best effort: transparent holes, shaped or translucent windows, auto-hidden taskbars, exclusive fullscreen and protected surfaces may be misclassified. Brief changes can be missed. No screenshots, content inspection or hooks are used.

## Phase 5C: natural window perching

After the Release build, publish with `dotnet publish src/Elvin.App -c Release --no-build -o artifacts/Phase5C`. Launch `& .\artifacts\Phase5C\Elvin.App.exe` from the repository root. Exit earlier instances first.

Choose **Desktop Companion** and focus a restored window with room above and below its upper edge. Only an actual **Window anchor** uses the `WindowPerch` family. The support line is (192,267) on the 384×384 artwork; the foreleg hangs over the title bar. Cursor, fixed and desktop fallback placements use `Standard` at (192,340). No new settings are needed.

Perched ELVIN reclines, blinks and occasionally moves his tail, even when the logical state says Sitting. He falls asleep on the existing schedule and alternates stillness with breathing. Pointer movement does not wake a stationary cat. To observe a wake while attached, increase Sleeping beyond elapsed inactivity in Settings. In Phase 6A use Wake Up directly and check obscuration in Diagnostics. Fast dragging can briefly outrun tracking; the supplied keyframes are not interpolated.

The optional `5C-preview-v1` pack adds `manifest-perch.json` and 34 PNGs under `assets/character/frames/{palette}/Perch*/`, in addition to the existing 86 PNGs. A missing or invalid pack restores the entire Phase 5B family and geometry, including on windows. Check Diagnostics for the active artwork, clip, family, source anchor, perching availability and fallback reason. Startup errors go to `%LOCALAPPDATA%\ELVIN\elvin.log`.

### Phase 5C acceptance

1. Check both palettes and all sizes. Confirm a steady support line during blinks, tail motion and breathing, and click or drag the title bar through the paw.
2. Move and resize the window, change focus and cross mixed-DPI monitors. Check the attachment token, selected monitor and anchor. Test a negative desktop origin and a window spanning displays.
3. Set Idle/Sitting/Sleeping/Curious to `1/3/15/0.5`. Keep moving the pointer. Check that Sitting stays reclined, then watch the sleep transition and breathing. Raise Sleeping to `300` before five minutes elapse to check the wake direction. Restore your preferences.
4. During a transition, minimize the window or move it so the paw would clip. Confirm immediate Standard artwork on fallback, then reacquisition when space returns. Check Follow Cursor, Stay Here, pause/resume and Exit.
5. In a disposable copy only, remove `manifest-perch.json` and launch normally. Check the warning, standard artwork and (192,340) window anchor. Repeat the desktop regression checklist.

## Phase 5B: placement

Publish with `dotnet publish src/Elvin.App -c Release --no-build -o artifacts/Phase5B` after the Release build. Run `& .\artifacts\Phase5B\Elvin.App.exe`. Choose **Placement** in the tray (immediate) or **Settings → Placement → Mode** (Apply or OK). Phase 6A also remembers completed Stay Here placements by default. Missing or unrecognized values select Follow Cursor.

- **Follow Cursor** (`FollowCursor`) uses the existing offsets, facing and responsiveness. These controls have no effect in stationary modes.
- **Desktop Companion** (`DesktopCompanion`) rests on the first suitable foreground window. Focus your intended window after closing Settings. ELVIN stays with that window even behind another app. If it disappears or no longer fits, ELVIN rests near the lower center of the last display's work area. After a half-second hold, the next suitable foreground sample can attach again. A flush maximized or fullscreen edge has no room above it.
- **Stay Here** (`StayHere`) keeps the current anchor, or starts at a safe point near the pointer after restart. **Place Here… (3 seconds)** selects this mode and gives you three seconds to move the pointer to the desired paw position. No click is needed. Reopen the tray and choose **Cancel placement** to keep the previous spot in Stay Here. Pause or switching modes also cancels. Phase 6A optionally saves this position.

In stationary modes, time at rest continues even as you work. Moving a window, relocating or changing mode does not restart a pose or reset the inactivity clock. Returning to Follow Cursor establishes a new pointer baseline; subsequent motion wakes ELVIN normally. Phase 6A adds optional obscuration detection. Fast drags can briefly outrun tracking, and poses share a common anchor rather than individually aligned paws.

### Phase 5B acceptance

1. Confirm Follow Cursor smoothing, signed offsets, edge flipping, mirroring and input pass-through. Compare Settings and tray selections after switching in each direction.
2. Choose Desktop Companion. Focus a restored window with space above it. Drag, resize and cross monitors with different scaling, including a negative origin. Switch focus and verify the attachment token stays unchanged in Diagnostics.
3. Minimize, maximize, close or move the attachment against the top. Check stable fallback clear of the taskbar, then focus a suitable window. Verify no chasing of other focused windows after attachment.
4. Select Stay Here. Try Place Here at edges, then cancel another attempt. Move the mouse, change size and palette, and change display geometry. Confirm safe placement, including after restart without saved coordinates.
5. Set Idle/Sitting/Sleeping/Curious to `1/3/6/0.5`. Continue working in both stationary modes. Check natural resting, transitions and sleep. Switch modes mid-transition, then wake by moving in Follow Cursor.
6. Pause during placement, change mode and preferences, and verify no overlay or polling until Resume. Confirm fresh placement, click-through, non-activation, Exit and the desktop regression checklist.

## Phase 5A: desktop awareness and diagnostics

Right-click the tray icon and choose **Diagnostics…**. This read-only window shows the assembly version and build ID when present, loaded pack versions, playback mode, appearance, size, logical behavior, visual pose and clip. Legacy v3 Playback and Procedural Fallback show an explicit warning. The existing tray tooltip remains available.

Put Diagnostics beside another application and focus **that application**. ELVIN deliberately excludes itself, so focusing Diagnostics or Settings clears foreground bounds, not an existing attachment. Coordinates are signed physical pixels, not DIPs; right and bottom are exclusive. The main monitor has the largest overlap. Placement shows the actual source, anchor, monitor, DPI, temporary attachment token, fallback reason and pending countdown separately from foreground eligibility. ELVIN never controls another window.

Foreground sampling runs at most four times per second. Attached geometry updates roughly every 50–100 ms. Sampling can miss brief focus changes or short clips. Pause clears the sample and stops polling. Window numbers identify a continuous observation, not an app or a permanent window ID. No window titles, content, screenshots, cursor traces or activity history are collected or saved.

### Phase 5A acceptance (Follow Cursor)

1. Launch `& .\artifacts\Phase5A\Elvin.App.exe` from the repository after publishing with `dotnet publish src/Elvin.App -c Release --no-build -o artifacts/Phase5A`. Open Diagnostics twice and confirm a single window. Check Natural Animation and both pack versions.
2. Focus two different applications in turn. Move and resize one. Check identity, bounds and size. Minimize or close it: expect another foreground window or unavailable, not the old coordinates.
3. Focus Settings, Diagnostics, desktop and taskbar. Check excluded samples clear geometry. Move across mixed-DPI monitors, including negative coordinates, and span displays. Check main monitor, scale, work area and display count.
4. Maximize or use fullscreen. Check space above is unavailable when the top edge is flush. Restore and leave enough space for the selected size. Verify ELVIN never anchors.
5. Pause, edit appearance and size, then resume. Check refreshed data, no activity while paused, unchanged tooltip behavior, animation and click-through. Repeat the desktop regression checks below.
6. In disposable publish copies only, remove the add-on manifest or base manifest respectively. Restart normally and check each fallback warning. The startup smoke test intentionally requires both packs.

## Approved v3 character and Phase 4B.1 v2 animation pack

Keep `assets/character/manifest.json`, `manifest-additions.json` and `frames/{palette}/{clip}/NN.png` together under `assets/character`. Build and publish copy both palettes automatically. The base has 34 frames; the v2 add-on contributes 52 without replacing v3. Archives, atlases and GIFs are not required. If the add-on fails validation, ELVIN uses Phase 4A playback (including standing Blink and the old Alert). If v3 fails, the procedural cat appears. Check `%LOCALAPPDATA%\ELVIN\elvin.log`, restore the matching files and restart.

Idle stays reclined. The first blink starts 0.6–1.5 seconds into stable Idle; later blinks and seated tail cycles have random 4–12 second pauses. Sleeping loops soft breathing. Sit and Sleep connect through Recline. Movement during a pose change reverses toward Recline from the matching frame, without stopping cursor tracking. `CuriousSeconds` scales the seated ear twitch, not the pose changes. A sleeping wake goes directly to Recline. Logical state and visible pose can differ briefly; extremely short settings or delayed samples can skip visible frames.

Following (Trot) is **one static reclining sphinx pose**, translated with the pointer and mirrored to face left. It is not a walking animation. Other clips use timed frame changes, not interpolation. A future gait would need separately approved motion references and assets. The size controls the whole square canvas, including transparent margins, not the height of the visible fur.

## Local settings

Right-click the tray icon and select **Settings…**. Opening it again brings back the same window and draft. **Apply** saves valid edits and keeps the window open. **OK** saves and closes. **Cancel**, Escape or closing the window discards only unapplied edits. **Reset to defaults** fills the form without saving. Tray Appearance and Size choices save immediately and replace just the corresponding field in an open draft. A failed save shows a message and leaves the running preferences unchanged. Applying while paused never resumes ELVIN.

On first launch ELVIN creates `%LOCALAPPDATA%\ELVIN\settings.json`. Manual file edits require exiting and relaunching; window edits do not. Defaults:

```json
{
  "OffsetX": 28,
  "OffsetY": 24,
  "Appearance": "Original",
  "SizeDip": 128,
  "Responsiveness": 50,
  "Placement": "FollowCursor",
  "RememberLocation": true,
  "Location": null,
  "HideFullscreen": true,
  "HideObscured": true,
  "Timing": {
    "IdleSeconds": 2,
    "SittingSeconds": 15,
    "SleepingSeconds": 120,
    "CuriousSeconds": 1
  }
}
```

Offsets are signed integers in 96-DPI units from the pointer to the image's top-left. Positive means right/down. At edges the image flips to the other side, then clamps to the display. Invalid or inaccessible JSON uses defaults without overwriting the file.

**Follow responsiveness** ranges from 0 (slow and smooth, 125 ms) to 100 (fast and responsive, 25 ms). The smoothing time constant is `125 − Responsiveness` milliseconds. The midpoint preserves the original 75 ms. This changes motion, not polling frequency.

**Behavior timing** accepts fractional seconds: `0.001 <= CuriousSeconds < IdleSeconds < SittingSeconds < SleepingSeconds <= 86400`. Idle, Sitting and Sleeping count from the last cursor movement, not the previous state. Applying new thresholds re-evaluates elapsed inactivity, so the pose may change immediately. A Curious reaction already playing finishes at its original duration; the next wake uses the new duration. Other preferences do not restart animations.

Older files need no migration. Missing fields use their defaults. Invalid offsets, appearance, size and responsiveness fall back independently. The second palette is stored as `RoyalAmethyst`. Invalid timing resets only the timing group. Malformed files use in-memory defaults until the next explicit save.

## Phase 4A manual acceptance

1. Open Settings twice, including from minimized. Check one interactive window, Tab navigation, arrow keys, Enter and Escape. Resize and move between different DPI displays; scroll if needed.
2. Edit an offset, then change Appearance and Size from the tray. Check that the offset draft remains. Apply both palettes and all four sizes from Settings and compare tray checks. Verify the resting pose does not restart when applying by keyboard with the pointer still.
3. Try positive and negative offsets and both slider ends. Check smooth following, mirroring and corner placement across monitors. Verify the midpoint shows 75 ms.
4. Try a fractional offset, blank time and equal thresholds. Expect inline errors and disabled Apply/OK. Set Idle/Sitting/Sleeping/Curious to `1/3/6/0.5` seconds. Wait six seconds, then move for a single wake reaction. With the pointer still, change thresholds by keyboard and check the pose reflects total inactivity.
5. Pause, apply changes and verify the overlay stays hidden. Resume and verify the changes. Reset then Cancel, reopen and check saved values. Test OK and restart to verify persistence. Restore defaults with Reset and Apply before running the character and desktop checks below.

## Phase 4B.2 manual acceptance

Run one instance. Start timing from the last pointer movement, not from the previous pose. Keep the pointer still during each wait; moving to the tray also counts as activity.

1. **Following:** move left and right. Confirm smooth translation and horizontal mirroring without bobbing or leg movement. Inspect fur edges over light and dark windows.
2. **Idle:** after 2 seconds, check for a brief reclining blink without standing. Wait for irregular repeats, then move before Sitting: no alert.
3. **Sitting:** stop for 15 seconds total. Check a gradual rise, still holds and occasional single tail cycles. Move continuously: expect one localized ear twitch, then a return to Recline while tracking.
4. **Sleeping:** stop for 120 seconds total. Check Sit → Recline → Sleep, closed eyes and gentle breathing. Move once: expect Sleep → Recline without a seated twitch or old Alert.
5. **Paused:** pause via the tray, wait beyond a threshold and resume elsewhere. Expect no visible cat while paused and immediate Following on resume, without a wake reaction.
6. **Configuration:** for a faster repeat, try `IdleSeconds: 1`, `SittingSeconds: 5`, `SleepingSeconds: 10`, `CuriousSeconds: 0.5` in the JSON object above. Restart, retest, then restore your preferred settings.
7. **Appearance and size:** repeat with both palettes. Try all four sizes, including while paused. Verify no stretching, clipping or unwanted reappearance. Exit and restart; verify your last choices, offsets and timing survived.
8. **Fallback:** in a disposable publish copy, rename only `manifest-additions.json` and launch normally. Expect v3 playback. Exit, rename `manifest.json` too and expect the procedural cat. Check both log entries.
9. **Interruption:** move midway through sitting up or falling asleep; check matching-frame reversal. Alternate rapid starts and stops, pause halfway and resume. Expect no queued actions. Change timing, size and palette with the keyboard during transitions; check phase continuity unless the target changes.

## Desktop regression checklist

1. With Notepad focused, type while moving the mouse. Check focus, native pointer shape, smooth settling and no taskbar or Alt+Tab entry for the overlay.
2. At Medium, try offsets `-64` and `-96` and restart so the pointer sits over the reclining body. Click links, select text, scroll, right-click and drag windows through it. Confirm the underlying application receives input. Restore your original offsets afterward.
3. Cross displays at different scaling factors (for example 100% and 150%), including a display left of or above primary. Check all corners, logical size and offset, no clipping or persistent drift. A snap between displays is intentional.
4. Hover over the tray icon after two seconds for samples/s, position updates/s and working set. Compare CPU and memory in Task Manager during motion, after settling and while paused. At rest expect zero moves after a full sample interval, not zero cursor samples.
5. Pause, move the pointer, resume and exit from the tray. Verify the icon and process disappear. Repeat offline.

The tooltip samples state every two seconds and can miss brief reactions. Moves/s counts placements, not animation frames. A settled sitting or sleeping cat requests about 10 samples/s; pause stops polling and animation entirely.

For a short interactive-session startup check, run `dotnet run --project src/Elvin.App -c Release --no-build -- --smoke-test` and inspect `$LASTEXITCODE` (0 = pass). This requires all three packs and checks both palettes, sleeping wake, synthetic perch selection and detachment, window styles, tray initialization and pause/resume. It does not verify visual quality, actual click delivery or physical monitor transitions.

</details>
