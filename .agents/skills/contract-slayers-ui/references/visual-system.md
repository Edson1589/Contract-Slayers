# Visual system and asset reuse

Design: [GDD v0.2](../../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, chapter 10. Observed project paths and values below were inspected on that date; recheck before using an editor operation. Existing setup/view scripts may still encode earlier progression rules and are integration examples, not the v0.2 gameplay source.

## Visual language

Stylized dark fantasy: blackened steel, dark red accents, aged gold, parchment, and readable semicaricatured boss silhouettes. Reserve gold primarily for selection/progress and add shape/contrast for critical warnings. Refuge lighting is warm; parchment posters hold boss renders. Keep panels quieter than the gameplay information they support.

UiThemeSetup and UiIllustratedSetup establish these colors:

| Role | Existing values |
| --- | --- |
| Ink / dark panel | #101316; illustrated #191B20 |
| Steel | #293039 |
| Aged gold | #B79A63 |
| Light text / parchment | #ECE6D9 / #D6C39A |
| Blood accent | #71333A; illustrated #81323B |

Use the affected component's existing palette consistently; these are observed tokens, not a new theming framework. Headings use Assets/07_UI/Fonts/Oswald SDF.asset with Spanish glyphs and licensed source alongside it. Body text uses the existing LiberationSans SDF asset/fallback. Reuse fonts and licenses; do not replace a font solely to add a screen.

Current CanvasScaler reference is 1920×1080 with Expand. Recheck the affected Canvas; use responsive anchors/layout and inspect overflow at supported resolutions and text scales. Do not hardcode every panel to a screenshot size. Compact HUD should leave nearby floor, boss weapon, and movement routes visible.

## Existing implementation touchpoints

| Path | Inspect for |
| --- | --- |
| Assets/02_Prefabs/UI/ExpeditionSystems.prefab | Shared runtime UI and serialized controls |
| Assets/00_Scenes/Arenas/TestArena.unity | Related trial HUD; edit only when the task affects it |
| Assets/01_Scripts/UI/ExpeditionHud.cs and TrialHud.cs | Actions, data consumers, and HUD bindings |
| Assets/01_Scripts/UI/UiUpgradeView.cs | Illustrated posters, galleries, smithy, compact resource display, circular cooldown, ally rows |
| Assets/01_Scripts/UI/UiFeedback.cs and UiControlFeedback.cs | Existing local visual/audio notifications and control feedback |
| Assets/01_Scripts/UI/UiPanelMotion.cs, UiBarFeedback.cs, UiBurstGraphic.cs | Reusable panel/bar/burst presentation |
| Assets/Editor/UiThemeSetup.cs | Base theme, font setup, basic glyph generation |
| Assets/Editor/UiIllustratedSetup.cs | Poster/resource generation, portrait rendering, illustrated setup, and Check method |
| Assets/Editor/UiFeedbackSetup.cs | Feedback setup; inspect affected targets before running |
| Assets/Editor/UiThemeChecks.cs and UiFeedbackChecks.cs | Focused existing edit-mode checks; review assumptions before reuse |

Do not run a broad Apply method to tweak one panel. UiThemeSetup.Apply also touches the trial scene, and UiIllustratedSetup.Apply regenerates art/portraits. Inspect their scope and keep mutations within the requested targets. Existing check assumptions about three abilities, difficulty, or XP must be updated when those consumers change; an old passing check cannot establish v0.2 acceptance.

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
