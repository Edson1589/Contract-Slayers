# Visual system and asset reuse

Design: [GDD v0.2](../../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, chapter 10. Observed project paths and values below were inspected on that date; recheck before using an editor operation. Existing setup/view scripts may still encode earlier progression rules and are integration examples, not the v0.2 gameplay source.

## Visual language

Stylized dark fantasy: blackened steel, dark red accents, aged gold, parchment, and readable semicaricatured boss silhouettes. Reserve gold primarily for selection/progress and add shape/contrast for critical warnings. Refuge lighting is warm; parchment posters hold boss renders. Keep panels quieter than the gameplay information they support.

`UiPalette` supplies shared colors to runtime presentation and editor builders. The November 12 art direction uses:

| Role | Existing values |
| --- | --- |
| Ink / dark panel | #101216 |
| Steel | #242A32 |
| Aged gold | #C4A66A |
| Light text / parchment | #EFE8DA / #D6C39A |
| Muted text | #ADB4BD |
| Blood accent | #702F39 |

Use these existing shared tokens; parchment is reserved for contract posters, while other panels use steel surfaces and restrained borders. Headings use Assets/07_UI/Fonts/Oswald SDF.asset with Spanish glyphs and licensed source alongside it. Body text uses the existing LiberationSans SDF asset/fallback. Reuse fonts and licenses; do not replace a font solely to add a screen.

Current CanvasScaler reference is 1920×1080 with Expand. Recheck the affected Canvas; use responsive anchors/layout and inspect overflow at supported resolutions and text scales. Do not hardcode every panel to a screenshot size. Compact HUD should leave nearby floor, boss weapon, and movement routes visible.

User decision, November 12: `HunterCard` and `BossCard` have fully transparent background Images. Preserve their bars, text, icons and feedback; editor builders must not restore black panel backgrounds.

## Existing implementation touchpoints

| Path | Inspect for |
| --- | --- |
| Assets/02_Prefabs/UI/ExpeditionSystems.prefab | Shared runtime UI and serialized controls |
| Assets/01_Scripts/UI/ExpeditionHud.cs and TrialHud.cs | Actions, data consumers, and HUD bindings |
| Assets/01_Scripts/UI/UiUpgradeView.cs | Illustrated posters, galleries, smithy, compact resource display, circular cooldown, ally rows |
| Assets/01_Scripts/UI/UiFeedback.cs and UiControlFeedback.cs | Existing local visual/audio notifications and control feedback |
| Assets/01_Scripts/UI/UiPanelMotion.cs, UiBarFeedback.cs, UiBurstGraphic.cs | Reusable panel/bar/burst presentation |
| Assets/01_Scripts/UI/UiSurfaceEffect.cs | Canvas atmosphere and local accents for screen, selection and HUD changes |
| Assets/Editor/UiThemeSetup.cs | Base theme, font setup, basic glyph generation |
| Assets/Editor/UiIllustratedSetup.cs | Poster/resource generation, portrait rendering, illustrated setup, and Check method |
| Assets/Editor/UiFeedbackSetup.cs | Feedback setup; inspect affected targets before running |
| Assets/Editor/UiThemeChecks.cs and UiFeedbackChecks.cs | Focused existing edit-mode checks; review assumptions before reuse |
| Assets/Editor/UiArtDirectionSetup.cs | Unified styling of the shared expedition UI, with preserved bindings/events |
| Assets/Editor/UiArtDirectionChecks.cs | Isolated focus/settings checks and synthetic HUD previews |

For a single panel, edit the owning UI code or asset. UiThemeSetup.Apply restyles the shared expedition prefab, and UiIllustratedSetup.Apply regenerates art/portraits. Inspect their scope and keep mutations within the requested targets. Existing check assumptions about three abilities, difficulty, or XP must be updated when those consumers change; an old passing check cannot establish v0.2 acceptance.

For an authorized full UI restyle, `UiArtDirectionSetup.Apply` reapplies the existing menu spacing before the final style. Earlier builders alone do not restore the final art direction. It does not regenerate portraits. `RenderPortrait(index, overwrite: true)` refreshes an existing portrait while preserving its GUID; its isolated URP capture bakes preview meshes, samples an idle pose and retains alpha. Never change source rigs or their runtime culling bounds to frame a UI portrait.

Panel, press, notification and reward tweens are owned by their presentation component. They remain paused and advance individually through unscaled time or explicit edit-mode `Advance` calls; do not also auto-play them or drive global DOTween updates. Kill owned tweens on replacement/disable. Settings readouts show actual option values; focus recovery keeps a valid selection and skips unavailable actions. Five material sprites, four technique sprites and eight board wallet values have separate bindings.

Use UiSurfaceEffect through the existing panel, view and HUD owners. Keep ambient geometry at the menu edges and use short, non-raycasting accents at the changed element during combat. Respect the locally saved Reducir movimiento option through UiFeedback.ReducedMotion. In edit mode, verify the CanvasRenderer receives the generated mesh as well as checking its geometry.

The refuge arrival shares the encounter card, glyphs, and fade curves. Start its local timer when the player's view is clear of menus and practice. Use the existing world-space nameplates and TextMeshPro labels for refuge services, with room between the heraldry and the inscription.

## Existing art inventory

| Folder / assets | Reuse for |
| --- | --- |
| Assets/07_UI/Icons: Guild, Frame, Surface, Check, Chevron, Flask, Sword | Guild identity, surfaces, borders, controls, and basic symbols |
| Assets/07_UI/Upgrade: Parchment, PosterFrame, Seal, Lock, Ring | Posters, selection/completion/lock states, radial presentation |
| Upgrade portraits: HunterPortrait, AshGuardianPortrait, HeathFangPortrait, MonolithSentinelPortrait, CryptExecutionerPortrait, RuinSovereignPortrait | Hunter/boss dossiers and illustrated cards |
| Upgrade glyphs: Coin, Iron, Fang, Core, Sword, Shield, Flask, Might, Breath, Challenge | Compatible resource/equipment/technique meanings; inspect actual generated pixels |
| Upgrade glyphs: Rank, Crown, Flame, Terrain | Reuse only if the new state's meaning remains clear |
| Upgrade glyphs: Experience, Level | Earlier design assets; no XP/level display in the active v0.2 interface |
| Assets/06_Audio/SFX/UI | Existing UI cues; retain source mapping and license files |

All listed images are PNGs. Resource glyph generation uses monochrome strokes with transparent background and tintable shading; portraits are rendered from existing boss/hunter prefabs. Inspect generation code and actual image alpha/appearance before matching or extending it. Avoid unrelated overwrites when creating a missing symbol.

The new catalog needs distinct symbols for guild fragments, five exclusive materials, PM/tree branches, additional slots, techniques, achievements, and mastery where the screen requires them. This is a gap checklist to compare against current assets, not a requirement to generate all art in every UI task. Reuse Iron/Fang/Core only when their displayed material meaning fits; Cripta and Ruina materials remain distinct. Generic Crown/Rank may represent recognition when clearly labeled; do not revive difficulty tiers.

## Asset production and feedback

Prefer an existing correctly labeled sprite; then extend a simple glyph in the existing style; use image generation for original raster illustrations or explicit image editing. Keep icon silhouettes readable at final size, consistent visual weight/padding, and no embedded labels or numbers. Isolated generated icons need transparency; layered UI supplies the text and state. New art should harmonize with the current portraits rather than implying a new art direction.

Use supported Unity Sprite import workflows: correct sprite mode, preserved alpha, suitable filtering/compression, no unneeded mipmaps, and sliced borders only for stretchable frames/panels. Match existing consumers instead of blindly copying importer settings. Keep stable GUIDs and generated .meta pairs.

Hover/press, selection, errors, notifications, bar trails, and short transitions should reuse existing feedback. Avoid sounds/VFX repeated by network resimulation or emitted every render. Verify raycast targets, CanvasGroup interaction, masks/scrolling, text clipping, and focus. Preserve warning boundaries and usability when effects or camera shake are reduced.
