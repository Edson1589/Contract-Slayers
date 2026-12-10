# Crypt Executioner audio

## Encounter cues

| Event | Playback and synchronization |
| --- | --- |
| Entrance, pursuit and turns | Helm breath and chain on encounter introduction. Armored footfalls follow the planted contacts on the sampled walk, strafe and turn clips. |
| Tajo horizontal, Estocada baja and Barrido de salida | Armor and axe preparation, a shared parry cue on eligible thrusts, and distinct cut or thrust releases at the weapon. |
| Descendente demorado, Amago descendente and Descendente con eco lateral | Heavy preparation, an armor cue during the feint, ground impact and spatial fissure accents. Linked sweeps and lateral echoes retain their own releases. |
| Tajo espectral and Paso espectral | Axe release, spectral wave launch and cover or range exit accents. Step departure plays at the body, the tell plays at the committed destination, and arrival and thrust play at their respective ticks. |
| Legión de la cripta and Círculo necromántico | Summoning call or ritual preparation. Local formation, footsteps, attack tells, strikes, focus break and skeleton collapse follow the existing actor cues. |
| Ecos del verdugo | Cast and apparition tell, then a spatial cut for each eligible echo. |
| Almas condenadas | Cast and formation wails, one moving voice at the closest active soul, and localized dispersal. |
| Manos del inframundo and recurring Pact waves | A ground scratch during the nearby warning and a bone-and-stone burst at emergence. |
| Sentencia de muerte | Sustained vocal and organ buildup, layered axe and fissure release, or a separate rupture on interruption. |
| Reactions, Pacto con la muerte and results | Armor hits, shared defense and posture cues, Pact buildup and surge, soul release on death and the timed armor collapse. Victory and defeat use shared score stingers. |

CryptAudio uses the shared EncounterAudio pool, pitch and gain variation, score ducking and the `Combat`, `Telegraphs` and `Music` mixer groups. Playback follows local Fusion render ticks and the animation or effect stamps. Dense effects choose the nearest eligible event per cue and have minimum playback intervals. The soul voice fades when no live soul is nearby and stops on transition, result or teardown. [CryptAudio](../../../01_Scripts/Bosses/CryptAudio.cs) · [EncounterAudio](../../../01_Scripts/GameFlow/EncounterAudio.cs)

The phase score crossfade follows the same Pact peak tick as the surge VFX. Phase I uses a 43.636-second loop at approximately 88 BPM. Phase II uses a 19.2-second loop from its 24-second source, with the Phase I generation as its musical reference and an approximately 125 BPM pulse.

The `Ambience` group carries a stereo crypt draft and three mono emitters at the hanging chains, a sarcophagus and the reliquary. The beds contain air, distant voices, bones, drips, bells and supernatural resonance. They follow the session effects volume and fade at the encounter result. [Crypt arena](../../../00_Scenes/Arenas/Crypt.unity)

## ElevenLabs usage

| Generations | Estimated credits | Credits in generation metadata | Cumulative metadata |
| --- | ---: | ---: | ---: |
| Phase I, Music v2.5 | 1,500.00 | 900.00 | 900.00 |
| Phase II, Music v2.5 | 1,200.00 | 720.00 | 1,620.00 |
| 28 encounter effects and four ambience beds, Sound Effects v3 | 659.50 | 219.83 | 1,839.83 |
| **Total** | **3,359.50** | **1,839.83** | **1,839.83** |

The account's usage counter rose from 4,978 to 6,278 credits after the batch. The 1,300-credit change is consistent with using the two scores' returned durations of 48 and 24 seconds at 15 credits per second, plus the 219.83 credits reported for sound effects.

One take per source. FFprobe measured the source files. FFmpeg trimmed and leveled the effects, layered the Pact and Sentence releases, derived the soul flight loop from its wail, and crossfaded the seven loop seams. PCM inspection verified the 35 masters at 48 kHz, their channel counts, peak headroom, and continuity at the wrap points. Unity streams the two stereo scores in Vorbis, keeps the four arena beds and soul flight compressed in memory, and decompresses the spatial one-shots on load. [ElevenLabs flow](https://elevenlabs.io/app/flows/IQXnTSMyMyjD6ibp46rO)

## Verification

Unity 6000.5.6f1 compiled the integration. The Crypt audio, combat and VFX checks, the Ash Guardian, Heath Fang and Monolith Sentinel audio checks, and the Phase 3A cooperation checks passed in Edit Mode. The authoring command binds the Crypt cues and removes the inherited Ash Guardian contact component from the Executioner variant. [CryptAudioChecks](../../../Editor/CryptAudioChecks.cs) · [CryptAudioSetup](../../../Editor/CryptAudioSetup.cs)

In-game acceptance covers the mix, loops under prolonged combat, Pact crossfade, overlapping hand and soul waves, ritual cleanup, interruption, defeat, retry, victory and abandonment. Check spatial placement and cue audibility with a solo hunter and with at least one remote peer.
