---
name: contract-slayers-ui
description: Build or refine Contract Slayers illustrated contract board, refuge panels, PM tree, equipment, hunt record, HUD, results, and UI feedback with existing uGUI and TextMeshPro. Use for visual consistency, icon reuse, and missing UI art; world arenas and gameplay rules belong to their own skills.
---

# Contract Slayers interface and visual assets

Source: [GDD v0.2](../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 2, 6-10; checklist T019-T030, T041, T061-T066. Read [visual system and asset reuse](references/visual-system.md) before changing layout or art. It records the observed project baseline, not proof of finished v0.2 screens.

## Inspect and extend the current interface

- Inspect the affected scene/prefab, uGUI hierarchy, serialized bindings, event handlers, data consumers, and editor setup scripts. Read UI.md if it exists and applies; it is absent in the November 9 snapshot. Use the GDD and current art baseline without requiring a missing file.
- Extend the existing Canvas/TextMeshPro interface using the complementary tools below. Follow the editor workflow in AGENTS.md. No alternate UI framework or parallel HUD controller for a small panel.
- Reuse `UiPalette` and the current unified art direction. Read the visual-system reference before invoking older editor builders, which can restore an earlier presentation.
- For presentation-only work, preserve buttons, events, references, navigation, and mechanics. For requested functional screen changes, update affected bindings and consumers together. Do not freeze obsolete difficulty/XP UI into the v0.2 flow merely because it already exists.
- Read validated model state. Contract access, PM budgets, costs, caps, participation, achievements, and payment belong to progression/combat/network code. UI sends intent and shows the confirmed result, pending state, or rejection reason.

## Required screen behavior

- **Board:** one illustrated poster per boss with personal completion and lock state. The dossier shows the themed interactive idle preview, arena, access requirements and individual reward icons. Solo starts directly from this page.
- **Room preparation:** show the proposer, participant names, host, readiness count and personal blockers. Provide only the applicable propose, ready, cancel and departure actions. Notify other hunters without taking focus. Present the host's synchronized countdown with a cancellation action above the current page.
- **Tree and equipment:** four branches, 17 nodes (including exclusive Equilibrio and Potencia), credited/available PM and active cap, current/next rank effect, cost, prerequisites, confirmed free full-tree reset, seven slots, variant comparison, and recipe access.
- **Smithy:** resources, known/unlocked recipes, slot ranks and limits, cost, tradeoff, and purchase result. Show actionable rejection/pending states; duplicate confirmation cannot cause another purchase.
- **Techniques:** show all eight illustrated choices in the journal. List green benefits, red drawbacks, current and projected statistics, PM modifiers, equipped choice, and equip/unequip controls.
- **Hunt record:** victories/defeats, times separated by initial size, earned/pending achievements with criteria, PM, seals, mastery, and trophy/emblem status.
- **HUD:** compact hunter life/stamina, flask icons, the equipped passive technique, compact ally/downed/rescue states. Boss life/posture and phase sit top center. Preserve floor and weapon visibility.
- **Results:** personal outcome, time, payment, new PM, achievements, seals and unlocks; explicit inelegibility reason or pending save when applicable. Offer retry/refuge and a brief hint after the first defeat against that boss.

Read [progression references](../contract-slayers-progression/SKILL.md) when the requested screen depends on domain rules; do not copy formulas into view code. Keep player-facing Spanish names.

## UI/UX tool selection

- Use the installed [Unity UI router](../ui/SKILL.md) when the framework is unclear; pair this skill with [ui-ugui](../ui-ugui/SKILL.md) for the existing runtime Canvas, RectTransform, layout, and prefab work. Use [optimize-text-mesh-pro](../optimize-text-mesh-pro/SKILL.md) for font assets, fallbacks, SDF quality, or TMP rendering cost. These are local skills from [Unity-Technologies/skills](https://github.com/Unity-Technologies/skills); read only the relevant skill and references.
- Pair with [game-ui-ux](../game-ui-ux/SKILL.md), from [parodyband/game-ui-ux](https://github.com/parodyband/game-ui-ux), for interaction design, visual hierarchy, focus/navigation, accessibility, or a UI critique. Apply its guidance within this project's GDD, approved art direction, existing controls, and validation boundaries.
- Use the imported [DOTween](https://dotween.demigiant.com/documentation.php) for requested local UI transitions or feedback when existing presentation components do not already cover the behavior. Inspect UiPanelMotion, UiControlFeedback, and UiBarFeedback first; do not migrate them merely because DOTween is installed or let two systems animate the same property. Use `DG.Tweening` and the installed uGUI shortcuts for CanvasGroup fades, Graphic colors, or RectTransform motion. Keep game rules and authoritative values outside tweens.
- DOTween lives under `Assets/Plugins/Demigiant/DOTween`, with preferences in `Assets/Resources/DOTweenSettings.asset`. Recheck loaded modules and settings before relying on an API: uGUI and Safe Mode are enabled; TMP-specific shortcuts are disabled. Do not assume Pro or TMP-specific shortcuts; use supported generic `DOTween.To` for TMP properties when needed. Retain tween ownership, cancel or reverse replaced transitions, and clean up owned tweens on disable/destroy. Use unscaled updates where UI must remain responsive independently of game time, and preserve existing interaction/raycast timing and reduced-motion behavior. Consult the installed XML/module sources for API signatures; do not rerun setup or change global defaults for a visual tweak. Keep optional integration defines disabled when their external package is absent, such as EPOOutline.

## Reuse and create art

Search Assets/07_UI/Icons and Assets/07_UI/Upgrade before adding art. Reuse portraits, parchment, frames, resource/technique symbols, and feedback components when their meaning and legibility fit. Preview them at actual display size and on the target background; a filename does not prove a usable image.

For missing symbols, match existing weight, silhouette, palette, padding, and tint behavior. Extend the existing procedural/vector-style approach for simple glyphs. Use the available imagegen skill/tool for original raster illustrations or requested image edits, with relevant existing art as reference. Request transparency for isolated icons/cutouts. Generate only art needed for the requested feature; keep labels and live values in TextMeshPro.

New art must have a distinct meaning: boss-exclusive materials cannot silently share identity because their bosses share a rig. Retain asset GUIDs on updates, import through supported Unity workflows, pair new assets with generated .meta files, preserve licenses/provenance, and verify importer settings plus all sprite consumers. This skill does not authorize unrelated regeneration or asset deletion.

## Readability and verification

Keep warnings readable through shape, contrast, sound, and motion, with reduced shake/effects. Retain Spanish glyphs, text scaling, visible focus/disabled states, useful icon labels/tooltips, readable counts, and separate audio controls. Decoration must not intercept input. Online menus leave combat running while suppressing gameplay input.

Check scoped serialized references/events, missing sprites, selection/lock/pending/error states, overflow at supported aspect ratios/text scales, the shared technique comparison, and input routing. Reuse applicable edit-mode checks after inspecting their scope. Inspect visual output when authorized; static references do not prove rendered quality. Do not enter or exit Play Mode. Report static/editor/visual evidence and pending user gameplay checks separately.
