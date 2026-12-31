# Phase 6B performance and reliability verification

## Scope and method

Windows build 10.0.26300, Snapdragon X X1E80100 3.40 GHz, 12 logical processors, .NET 10 Release. Before: accepted Phase 6A. After: manually accepted Phase 6B, measured again after committing. All runs link the application's actual dispatcher, playback, WPF overlay and frozen images, not the retail executable. The probe bypasses normal startup and substitutes synthetic cursor, monitor, foreground, tracking and coverage inputs. It moves only its own click-through overlay. No pointer injection, settings writes or startup registration. This measures real process work with simulated inputs, **not** real desktop API cost or battery consumption.

One process per run; same order, six nominal one-second samples after 2.2 s settling per case. Original, 128 DIP, synthetic 1280×800 at 96 DPI, work area 1280×760, seeded visual scheduler, editor and Diagnostics closed. Active = Follow Cursor sinusoidal position; Still = stationary Follow Cursor; Rest/Sleep = Stay Here aged 16/125 s; Edge/Nap = Desktop Companion perched at 16/125 s; Full/Hide/Pause = Stay Here fullscreen, manually hidden, manually paused. No real scheduling of power or session changes. The harness's own sampling, process startup, JIT, GC, OS memory trimming and background load affect results. One short run each, no confidence intervals. A zero sampled CPU delta does not mean literally no work.

CPU is process processor-time delta divided by measured wall time and logical processor count, expressed as % of the machine. CPU absolute differences are percentage points. WorkingMiB = resident pages including shared memory; PrivateMiB = private committed bytes; ManagedMiB = GC.GetTotalMemory(false), an estimate including uncollected allocations. Handles and Threads are process counts. Gen0/1/2 are collection deltas per sample. Seconds = window duration, Uptime = process age in seconds. Ticks, Updates, Reads, Tracks, Covers are per-second rates of real dispatcher callbacks, changed WPF image/mirror or placement, and simulated foreground/attachment/occlusion calls. Updates are not compositor FPS. Each table gives arithmetic mean and peak of six samples, signed mean difference and relative difference (undefined at zero, omitted for time). Both use the approved 58 shared image objects across 120 PNG references, 32.625 MiB raw pixels; not total application memory.

## Findings and decisions

The baseline already deduplicated native positioning. Still ran about 16 ticks/s for 0.33 visible updates/s; resting produced zero visible changes in the measured interval. Previously every visible tick looked up the bitmap. Now an unchanged frame key skips that lookup and WPF transform work. Motion remains independent. Reuse foreground geometry only in the same dispatcher tick with matching identity. Avoid resetting an unchanged timer interval. Keep 16/50/100/250 ms targets and 500 ms loss cooldown: lower observation frequency risks missing movement or authored frames. Diagnostics formatting went from up to four times/s to once/s plus explicit actions. The process panel uses one two-second timer only while open, skipping minimized samples; closing releases its process and timer. Neither optimization is measured as native API savings by the mock provider.

The initial pre-commit CPU means (%) were Active 1.348, Still 0.108, Rest 0.064, Sleep 0.301, Edge 0.322, Nap 0.323, Full 0.043, Hide 0.021 and Pause 0.257. In the final repeat below, Active rose to 2.449% versus 2.108% in 6A. Still and Rest improved in both runs; Sleep and Edge were higher in both. Pause had no desktop callbacks; process CPU includes the probe. Hidden and paused cases recorded no presentations. The short samples and varying working sets do not demonstrate universal CPU, memory or energy savings.

## Endurance and failure recovery

### Initial pre-commit run

60 cycles, **91.671 s of measured intervals**, about 97 s process uptime including loading and settling. Each cycle changes size, mode, color, visibility, pause/resume and wake, opens/closes nonactivating Settings and Diagnostics, exercises duplicate subscriptions and simulated lock/suspend overlap. Display availability, DPI, cursor failures, coverage and attachment losses vary. The linked process exited successfully with restore, paused-state, shutdown and bitmap inventory checks. No forced GC. Ten-cycle blocks below show means, not leak thresholds.

| Cycles | Working MiB | Private MiB | Managed MiB | Handles | Threads |
|---|---:|---:|---:|---:|---:|
| 1–10 | 432.8 | 590.2 | 14.5 | 775.8 | 30 |
| 11–20 | 218.1 | 660.6 | 18.1 | 778.9 | 30 |
| 21–30 | 204.7 | 691.8 | 15.0 | 780.6 | 30 |
| 31–40 | 191.2 | 692.1 | 18.0 | 775.5 | 27.7 |
| 41–50 | 190.5 | 691.9 | 18.0 | 768.9 | 26 |
| 51–60 | 160.2 | 681.6 | 13.3 | 769.0 | 26 |

Private memory grew during warm-up, peaked near 709 MiB and then levelled off in this interval. Handles peaked at 784 and ended at 769. No continuing monotonic growth observed; this cannot rule out slower leaks. No multi-hour test was performed. Frozen images are owned by the overlay; dialogs hold no additional decoded packs. Registry keys, graphics resources, mutex and tray have explicit disposal. There is no activity history.

### Final post-commit run

All 60 controlled cycles passed again: 87.287 s measured, 92.6 s process uptime. The same simulated conditions and resource checks applied. Ten-cycle means:

| Cycles | Working MiB | Private MiB | Managed MiB | Handles | Threads |
|---|---:|---:|---:|---:|---:|
| 1–10 | 478.1 | 591.3 | 14.3 | 774.0 | 29.9 |
| 11–20 | 561.9 | 668.8 | 18.4 | 780.2 | 30.0 |
| 21–30 | 590.1 | 691.9 | 15.6 | 782.8 | 30.0 |
| 31–40 | 539.2 | 696.0 | 17.9 | 778.8 | 28.8 |
| 41–50 | 347.5 | 695.3 | 17.2 | 769.5 | 26.1 |
| 51–60 | 315.1 | 696.7 | 15.9 | 768.4 | 25.8 |

Private memory peaked at 704.2 MiB and averaged about 695–697 MiB over the last three blocks. Handles peaked at 783 and ended at 772; threads peaked at 30 and ended at 26. No sustained upward trend was apparent after warm-up. These short runs cannot exclude slow leaks.

**Deferred despite acceptance:** actual Windows startup at sign-in after sign-out or restart, real suspend/hibernate and resume, session lock/unlock, physical monitor removal and reconnection, live display configuration changes and multi-hour endurance testing. Simulated notifications do not verify these real transitions.

### Recovery policy

Lock and suspend independently freeze behavior, clear stale observations and stop the desktop timer. The final release revalidates the current monitor, relative location and native identity without waking ELVIN or overriding Pause/Hide. Periodic display checks back up coalesced notifications. Invalid identities fall back, missing saved displays do not replace the saved point, and failed positioning or cursor reads hide and retry after 250 ms. Errors are grouped by category, logged at most once per five minutes per retained category (16-entry cap). Unexpected programming errors are not globally caught.

## Reproduce from repository root (PowerShell 7)

For a new comparison, supply a compatible unpacked source tree in artifacts/ProbeBaseline. Historical source revisions are not included. For current-only measurements skip the baseline build, before.csv and Compare.ps1. Keep the machine otherwise quiet. The harness shows its own test overlay and opens off-screen dialogs in stress mode. Stop the probe with Ctrl+C if needed. Build the two probes sequentially; they share intermediate files. No administrator rights or system changes are needed.

```powershell
$baseline = Join-Path $PWD 'artifacts/ProbeBaseline'
dotnet build tools/Probe -c Release -warnaserror -p:SourceRootPath=$baseline -o artifacts/ProbeBaselineRunner
& .\artifacts\ProbeBaselineRunner\Probe.exe 6 > artifacts/before.csv
dotnet build tools/Probe -c Release -warnaserror -o artifacts/ProbeCurrent
& .\artifacts\ProbeCurrent\Probe.exe 6 > artifacts/after.csv
& .\tools\Probe\Compare.ps1
& .\artifacts\ProbeCurrent\Probe.exe 60 stress > artifacts/stress.csv
```

Check exit code after each command. For a longer optional run replace `60 stress` with `3600 stress` (cycles, each at least one second plus UI costs); compare ten-minute blocks of private bytes, managed allocation, handles and threads after warm-up. Retain sample durations. Profile real desktop behavior separately using Diagnostics and Task Manager. Actual startup after sign-out/restart remains unverified. Physical sleep/hibernate, lock/unlock, monitor changes, external-window races and long unattended operation are deferred. See [manual steps](DESKTOP-CHECKLISTS.md#phase-6b-manual-acceptance).

## Scenario measurements: 6A versus final post-commit 6B

### Active

| Metric | 6A mean / peak | 6B mean / peak | Δ mean | Δ % |
|---|---:|---:|---:|---:|
| Seconds | 1.011 / 1.038 | 1.009 / 1.018 | -0.002 | — |
| CPU | 2.108 / 5.427 | 2.449 / 4.767 | +0.341 | +16.2% |
| WorkingMiB | 417.97 / 418.13 | 420.652 / 422.25 | +2.682 | +0.6% |
| PrivateMiB | 519.7 / 520.09 | 522.805 / 524.46 | +3.105 | +0.6% |
| ManagedMiB | 2.057 / 2.72 | 6.907 / 7.6 | +4.85 | +235.8% |
| Handles | 722.167 / 723 | 722 / 722 | -0.167 | 0% |
| Threads | 30 / 30 | 30 / 30 | 0 | 0% |
| Ticks | 32.477 / 33.966 | 33.354 / 35.538 | +0.876 | +2.7% |
| Updates | 30.012 / 31.968 | 31.535 / 33.63 | +1.523 | +5.1% |
| Reads | 3.791 / 3.98 | 3.799 / 4.004 | +0.008 | +0.2% |
| Tracks | 0 / 0 | 0 / 0 | 0 | — |
| Covers | 0 / 0 | 0 / 0 | 0 | — |
| Gen0 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen1 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen2 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Uptime | 10.717 / 13.3 | 9.917 / 12.5 | -0.8 | — |

### Edge

| Metric | 6A mean / peak | 6B mean / peak | Δ mean | Δ % |
|---|---:|---:|---:|---:|
| Seconds | 1.011 / 1.016 | 1.008 / 1.011 | -0.003 | — |
| CPU | 0.236 / 0.513 | 0.43 / 1.163 | +0.194 | +82.4% |
| WorkingMiB | 208.708 / 209.66 | 483.155 / 483.56 | +274.447 | +131.5% |
| PrivateMiB | 579.193 / 579.4 | 584.287 / 584.41 | +5.093 | +0.9% |
| ManagedMiB | 1.353 / 1.41 | 8.148 / 8.19 | +6.795 | +502.1% |
| Handles | 718 / 718 | 719 / 719 | +1 | +0.1% |
| Threads | 29 / 29 | 29 / 29 | 0 | 0% |
| Ticks | 9.234 / 9.94 | 9.094 / 9.94 | -0.139 | -1.5% |
| Updates | 0.328 / 0.985 | 0.331 / 0.992 | +0.002 | +0.7% |
| Reads | 3.134 / 3.976 | 3.142 / 3.976 | +0.008 | +0.3% |
| Tracks | 9.234 / 9.94 | 9.094 / 9.94 | -0.139 | -1.5% |
| Covers | 3.134 / 3.976 | 3.142 / 3.976 | +0.008 | +0.3% |
| Gen0 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen1 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen2 | 0 / 0 | 0 / 0 | 0 | — |
| Uptime | 44.05 / 46.6 | 43.283 / 45.8 | -0.767 | — |

### Full

| Metric | 6A mean / peak | 6B mean / peak | Δ mean | Δ % |
|---|---:|---:|---:|---:|
| Seconds | 1.014 / 1.022 | 1.01 / 1.014 | -0.004 | — |
| CPU | 0.128 / 0.386 | 0.129 / 0.258 | 0 | +0.2% |
| WorkingMiB | 197.633 / 210.25 | 483.823 / 484.28 | +286.19 | +144.8% |
| PrivateMiB | 579.117 / 579.79 | 584.37 / 584.91 | +5.253 | +0.9% |
| ManagedMiB | 1.402 / 1.47 | 8.445 / 8.48 | +7.043 | +502.5% |
| Handles | 711 / 718 | 713.833 / 719 | +2.833 | +0.4% |
| Threads | 27 / 29 | 27.5 / 29 | +0.5 | +1.9% |
| Ticks | 3.946 / 3.976 | 3.962 / 3.992 | +0.017 | +0.4% |
| Updates | 0 / 0 | 0 / 0 | 0 | — |
| Reads | 2.959 / 3.976 | 3.633 / 3.992 | +0.674 | +22.8% |
| Tracks | 0 / 0 | 0 / 0 | 0 | — |
| Covers | 0 / 0 | 0 / 0 | 0 | — |
| Gen0 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen1 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen2 | 0 / 0 | 0 / 0 | 0 | — |
| Uptime | 60.733 / 63.3 | 60 / 62.6 | -0.733 | — |

### Hide

| Metric | 6A mean / peak | 6B mean / peak | Δ mean | Δ % |
|---|---:|---:|---:|---:|
| Seconds | 1.008 / 1.016 | 1.009 / 1.015 | +0.001 | — |
| CPU | 0 / 0 | 0 / 0 | 0 | — |
| WorkingMiB | 160.683 / 166.98 | 482.45 / 482.82 | +321.767 | +200.2% |
| PrivateMiB | 577.777 / 578.28 | 582.733 / 583.19 | +4.957 | +0.9% |
| ManagedMiB | 1.363 / 1.39 | 8.53 / 8.55 | +7.167 | +525.7% |
| Handles | 689.167 / 700 | 683.667 / 690 | -5.5 | -0.8% |
| Threads | 23.5 / 25 | 22.833 / 24 | -0.667 | -2.8% |
| Ticks | 3.968 / 3.996 | 3.799 / 3.984 | -0.17 | -4.3% |
| Updates | 0 / 0 | 0 / 0 | 0 | — |
| Reads | 2.814 / 3.996 | 3.304 / 3.98 | +0.49 | +17.4% |
| Tracks | 0 / 0 | 0 / 0 | 0 | — |
| Covers | 0 / 0 | 0 / 0 | 0 | — |
| Gen0 | 0 / 0 | 0 / 0 | 0 | — |
| Gen1 | 0 / 0 | 0 / 0 | 0 | — |
| Gen2 | 0 / 0 | 0 / 0 | 0 | — |
| Uptime | 69.033 / 71.6 | 68.333 / 70.9 | -0.7 | — |

### Nap

| Metric | 6A mean / peak | 6B mean / peak | Δ mean | Δ % |
|---|---:|---:|---:|---:|
| Seconds | 1.007 / 1.014 | 1.012 / 1.017 | +0.005 | — |
| CPU | 0.151 / 0.389 | 0.086 / 0.385 | -0.065 | -43.3% |
| WorkingMiB | 210.223 / 212.07 | 484.087 / 484.15 | +273.863 | +130.3% |
| PrivateMiB | 579.788 / 579.79 | 584.81 / 584.85 | +5.022 | +0.9% |
| ManagedMiB | 1.347 / 1.4 | 8.318 / 8.37 | +6.972 | +517.7% |
| Handles | 718 / 718 | 719 / 719 | +1 | +0.1% |
| Threads | 29 / 29 | 29 / 29 | 0 | 0% |
| Ticks | 9.268 / 9.921 | 9.222 / 9.95 | -0.045 | -0.5% |
| Updates | 0.662 / 0.998 | 0.658 / 0.989 | -0.005 | -0.7% |
| Reads | 3.144 / 3.949 | 3.128 / 3.945 | -0.015 | -0.5% |
| Tracks | 9.268 / 9.921 | 9.222 / 9.95 | -0.045 | -0.5% |
| Covers | 3.144 / 3.949 | 3.128 / 3.945 | -0.015 | -0.5% |
| Gen0 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen1 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen2 | 0 / 0 | 0 / 0 | 0 | — |
| Uptime | 52.383 / 54.9 | 51.65 / 54.2 | -0.733 | — |

### Pause

| Metric | 6A mean / peak | 6B mean / peak | Δ mean | Δ % |
|---|---:|---:|---:|---:|
| Seconds | 1.013 / 1.023 | 1.013 / 1.017 | 0 | — |
| CPU | 0.171 / 0.513 | 0.15 / 0.514 | -0.021 | -12.4% |
| WorkingMiB | 84.235 / 87.64 | 484.473 / 486.5 | +400.238 | +475.1% |
| PrivateMiB | 579.458 / 581.44 | 584.85 / 586.85 | +5.392 | +0.9% |
| ManagedMiB | 1.3 / 1.31 | 8.603 / 8.62 | +7.303 | +561.8% |
| Handles | 685 / 686 | 685 / 685 | 0 | 0% |
| Threads | 22.833 / 23 | 23 / 23 | +0.167 | +0.7% |
| Ticks | 0 / 0 | 0 / 0 | 0 | — |
| Updates | 0 / 0 | 0 / 0 | 0 | — |
| Reads | 0 / 0 | 0 / 0 | 0 | — |
| Tracks | 0 / 0 | 0 / 0 | 0 | — |
| Covers | 0 / 0 | 0 / 0 | 0 | — |
| Gen0 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen1 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen2 | 0 / 0 | 0 / 0 | 0 | — |
| Uptime | 77.4 / 80 | 76.717 / 79.3 | -0.683 | — |

### Rest

| Metric | 6A mean / peak | 6B mean / peak | Δ mean | Δ % |
|---|---:|---:|---:|---:|
| Seconds | 1.011 / 1.019 | 1.008 / 1.017 | -0.003 | — |
| CPU | 0.301 / 0.647 | 0.108 / 0.258 | -0.193 | -64.2% |
| WorkingMiB | 388.142 / 416.58 | 421.99 / 422.37 | +33.848 | +8.7% |
| PrivateMiB | 517.59 / 518.1 | 523.558 / 523.96 | +5.968 | +1.2% |
| ManagedMiB | 1.377 / 1.43 | 7.845 / 7.88 | +6.468 | +469.9% |
| Handles | 717 / 717 | 718 / 718 | +1 | +0.1% |
| Threads | 29 / 29 | 29 / 29 | 0 | 0% |
| Ticks | 9.229 / 9.94 | 9.257 / 9.97 | +0.029 | +0.3% |
| Updates | 0 / 0 | 0 / 0 | 0 | — |
| Reads | 3.132 / 3.976 | 3.141 / 3.972 | +0.009 | +0.3% |
| Tracks | 0 / 0 | 0 / 0 | 0 | — |
| Covers | 0 / 0 | 0 / 0 | 0 | — |
| Gen0 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen1 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen2 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Uptime | 27.383 / 29.9 | 26.567 / 29.1 | -0.817 | — |

### Sleep

| Metric | 6A mean / peak | 6B mean / peak | Δ mean | Δ % |
|---|---:|---:|---:|---:|
| Seconds | 1.01 / 1.015 | 1.01 / 1.02 | 0 | — |
| CPU | 0.172 / 0.517 | 0.279 / 0.513 | +0.107 | +62.3% |
| WorkingMiB | 225.372 / 247.08 | 462.008 / 482.48 | +236.637 | +105.0% |
| PrivateMiB | 559.863 / 580.71 | 563.392 / 583.86 | +3.528 | +0.6% |
| ManagedMiB | 1.437 / 1.48 | 7.993 / 8.04 | +6.557 | +456.4% |
| Handles | 718 / 718 | 719 / 719 | +1 | +0.1% |
| Threads | 29 / 29 | 29 / 29 | 0 | 0% |
| Ticks | 9.076 / 9.872 | 9.077 / 9.852 | +0.001 | 0% |
| Updates | 0.99 / 0.994 | 0.99 / 0.996 | 0 | 0% |
| Reads | 3.135 / 3.949 | 3.135 / 3.941 | 0 | 0% |
| Tracks | 0 / 0 | 0 / 0 | 0 | — |
| Covers | 0 / 0 | 0 / 0 | 0 | — |
| Gen0 | 0 / 0 | 0 / 0 | 0 | — |
| Gen1 | 0 / 0 | 0 / 0 | 0 | — |
| Gen2 | 0 / 0 | 0 / 0 | 0 | — |
| Uptime | 35.717 / 38.3 | 34.933 / 37.5 | -0.783 | — |

### Still

| Metric | 6A mean / peak | 6B mean / peak | Δ mean | Δ % |
|---|---:|---:|---:|---:|
| Seconds | 1.01 / 1.016 | 1.008 / 1.014 | -0.002 | — |
| CPU | 0.193 / 0.513 | 0.151 / 0.388 | -0.043 | -22.1% |
| WorkingMiB | 415.027 / 418.2 | 419.707 / 419.84 | +4.68 | +1.1% |
| PrivateMiB | 516.825 / 519.84 | 522.028 / 522.16 | +5.203 | +1.0% |
| ManagedMiB | 2.313 / 2.84 | 7.707 / 7.75 | +5.393 | +233.1% |
| Handles | 723 / 723 | 724 / 724 | +1 | +0.1% |
| Threads | 30 / 30 | 30 / 30 | 0 | 0% |
| Ticks | 16.175 / 16.966 | 16.038 / 16.832 | -0.137 | -0.8% |
| Updates | 0.328 / 1.969 | 0.331 / 1.986 | +0.003 | +0.9% |
| Reads | 3.301 / 3.992 | 3.472 / 3.984 | +0.171 | +5.2% |
| Tracks | 0 / 0 | 0 / 0 | 0 | — |
| Covers | 0 / 0 | 0 / 0 | 0 | — |
| Gen0 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen1 | 0.167 / 1 | 0 / 0 | -0.167 | -100.0% |
| Gen2 | 0 / 0 | 0 / 0 | 0 | — |
| Uptime | 19.05 / 21.6 | 18.233 / 20.8 | -0.817 | — |
