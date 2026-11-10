# UI sound sources

All twelve OGG files in this directory are unmodified sound assets from **RPG Audio**, by Kenney Vleugels / Kenney.nl.

- Official pack: https://kenney.nl/assets/rpg-audio
- License: Creative Commons Zero (CC0), https://creativecommons.org/publicdomain/zero/1.0/
- Original license: [Kenney-RPG-LICENSE.txt](Kenney-RPG-LICENSE.txt)
- Verified and downloaded from the official publisher on November 6, 2026.

The publisher's page identifies the pack as CC0. The included license explicitly permits personal and commercial use; credit is optional. The original filenames and license have been retained. No attribution or share-alike condition is required. These are the selected production assets, not synthesized placeholder tones.

| UI cue | Source file |
| --- | --- |
| Hover / keyboard focus | handleSmallLeather.ogg |
| Button press / slider interaction | metalClick.ogg |
| Confirmation / important HUD notice | metalLatch.ogg |
| Cancel / panel close | bookClose.ogg |
| Panel open | bookOpen.ogg |
| Contract / condition selection | bookFlip1.ogg |
| Saved equipment purchase | handleCoins.ogg |
| Confirmed saved reward | handleCoins2.ogg |
| Failed save / action error | creak2.ogg |
| Locked action / insufficient resources | beltHandle2.ogg |
| Hunter health reduction | cloth1.ogg |
| Large stamina loss / low-stamina threshold | cloth2.ogg |

Unity imports these short clips as mono, preloaded, decompressed-on-load audio. Playback is local 2D audio, limited to three reusable voices, with per-cue cooldowns and priority for reward/error feedback. The UI volume is separate from combat effects volume and remains subject to the existing master volume.

Combat reuse: `metalLatch.ogg` also provides the short metallic cue for a confirmed hunter parry. The Hunter prefab's dedicated `ParryAudio` source plays it spatially through effects volume, independently of interface volume. The original CC0 asset and license remain unchanged.
