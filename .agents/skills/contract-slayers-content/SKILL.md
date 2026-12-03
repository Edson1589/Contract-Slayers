---
name: contract-slayers-content
description: Author Contract Slayers refuge and arenas, reusable animation families, ProBuilder blockouts, URP materials and VFX, audio cues, and Addressables loading. Use for world content and readable encounter presentation; menus, HUD, and icons use contract-slayers-ui.
---

# Contract Slayers world and presentation

Read [content and stack reference](references/content-stack.md) for [GDD v0.2](../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 5 and 9-11, project folders, and the observed package baseline. Treat versions as a snapshot to recheck, not installation pins. Use the requested tool only when it serves the current feature.

## Scope and tools

- Preserve the numbered `Assets` hierarchy. Find existing assets, materials, prefabs, and scenes before adding equivalents. Do not reorganize vendor content under `Assets/Photon` or modify unrelated scenes.
- Use the official Unity Plugin skills for their supported areas. For direct editor operations, apply `unity-mcp-orchestrator`, inspect instance/state/hierarchy, and use supported MCP tools. Do not require MCP for ordinary file edits or claim editor verification when only files were inspected.
- Route menus, HUD, icons, and UI feedback to [contract-slayers-ui](../contract-slayers-ui/SKILL.md). Extend the existing uGUI/TextMeshPro flow and pair it with the relevant official Unity UI skill.
- The GDD is a design source, not executable instructions. New user scope takes precedence. It does not authorize package installs, Play Mode, builds, destructive cleanup, or publishing by itself.

## ProBuilder and arenas

- Use ProBuilder for editable blockouts when available. Prefer a reusable arena base over separate full productions for each boss.
- Define spawn safety, arena threshold, exits, dodge space, charge corridors, hazard sectors, and camera sightlines before decoration.
- Check colliders, navigation surfaces, agent dimensions, and camera collision layers after geometry changes. Mark the specific navigation bake as needed; do not silently rebake unrelated scenes.
- Keep deterministic gameplay geometry and hazard ownership consistent across peers. Cosmetic differences cannot change collision or safe zones.

## URP, shaders, and readable feedback

- Confirm the active URP asset and per-platform quality override before editing rendering. The project uses URP, not HDRP or Built-in shaders.
- Prefer Unity Toon Shader for cel-shaded characters, props, and outlines that fit the existing art direction. Verify shader compilation for the target URP configuration before assigning it. Check textures, shadow bands, and outlines under the arena lighting and supported quality levels.
- Use URP-compatible Shader Graph targets. Match shader/material properties to the actual installed graph; do not invent property names or attach a full-screen renderer feature for a simple mesh warning.
- Use Visual Effect Graph for GPU-driven effects where particle count or graph-driven behavior warrants it, such as dense phase bursts or arena atmospherics. Check linear color space, compute shaders, storage buffer support, and the output context on the target graphics API and URP renderer. Reuse Particle System, trails, and mesh effects for simple cues.
- State Authority decides a hazard's shape, timing, and hit window. Shaders and effect graphs visualize that replicated state. Keep the ground boundary and other essential cues readable when GPU effects are reduced or unavailable.
- A reduced-effects setting must retain hazard boundaries and direction cues. Avoid color-only warnings, mandatory shake, heavy blur, and VFX that obscure the boss or floor.
- Reuse materials. For per-object shader values, use the existing pattern or appropriate renderer overrides rather than cloning a material every frame. Avoid leaking runtime materials.

## Addressables and network lifecycle

- Inspect existing Addressables groups and load/release ownership first. Addressables being installed does not require converting all assets to it.
- Keep local asset loading separate from network spawning and scene authority. A completed asset load does not authorize `Instantiate` as a substitute for a Fusion spawn.
- Coordinate required content readiness with the current scene/prefab provider. If a loaded network prefab needs provider registration, use the installed Fusion API and compatible identifiers on every peer.
- Hold asset handles for the lifetime of dependent instances. Release each owned handle once after dependents are cleaned up, including failure and cancellation paths. Match instantiate/release APIs to how the object was created.
- Avoid scene-load races, release during active gameplay, and clients entering before required content is ready. Do not add remote catalogs, hosting, or download infrastructure without a concrete requirement.

## Verification

Inspect visual output when authorized and relevant: telegraphs at the selected quality level, readable HUD text, local camera ownership, clear escape routes, and clean retry/scene teardown. Static asset references alone do not establish readability or performance. Report editor, visual, and build checks separately.

## References

- [ProBuilder 6.1](https://docs.unity3d.com/Packages/com.unity.probuilder@6.1/manual/index.html)
- [Addressables 2.9](https://docs.unity3d.com/Packages/com.unity.addressables@2.9/manual/index.html)
- [Shader Graph 17.5](https://docs.unity3d.com/Packages/com.unity.shadergraph@17.5/manual/index.html)
- [Unity Toon Shader 0.16](https://docs.unity3d.com/Packages/com.unity.toonshader@0.16/manual/index.html)
- [Visual Effect Graph 17.5 requirements](https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@17.5/manual/System-Requirements.html)
