# ELVIN artwork register

The owner identifies photographs of the real cat Elvin supplied privately as references for project-specific AI-assisted image generation. This records the owner's account, not an independent chain-of-title determination. No prompts, dates or exclusive rights are inferred.

| Approved inventory | Version | Use |
|---|---|---|
| [Standard](../assets/character/manifest.json) | 3.0-preview | Two palettes, intentional reclining Trot, legacy fallback |
| [Additions](../assets/character/manifest-additions.json) | 4B.1-preview-v2 | Natural transitions, blinks and seated tail |
| [WindowPerch](../assets/character/manifest-perch.json) | 5C-preview-v1 | Supported-edge poses and wakes |
| [Branding](../assets/branding/README.md) | 7A-preview-v1 | Royal Amethyst master, preview, eleven PNG exports, ten-frame ICO and inventory README. ICO for app and setup; 256 px PNG embedded in About. |

The manifests index 120 frame paths (60 per palette, including shared content). The [SHA-256 inventory](../assets/SHA256SUMS.txt) fixes the paths and bytes of those frames, three manifests and 15 branding files. At export these were checked against the accepted asset tree and the four approved packages (branding README compared as text). The master retains its C2PA generation record; image timestamps are preserved. No reference photographs are included.

Run `./tools/VerifyAssets.ps1` from PowerShell 7.4+. Both workflows check the inventory without Git history. It detects drift, not authenticity if both assets and inventory are replaced. Never regenerate it automatically during builds. Require owner approval, independent package comparison and metadata review for changes. See [artwork scope](../ARTWORK-LICENSE.md).

**Proposal, not a grant:** permit normal display and use with ELVIN and distribution of intact approved bundles with attribution. Decide separately on source redistribution of raw frames, derivatives, commercial reuse, forks and use of the name/portrait as a mark. Review reference permissions and generation terms before public visibility or release. No MIT grant for photos, sprites, portrait, logo or icon. No restriction on MIT code reuse is intended.
