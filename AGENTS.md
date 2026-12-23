# Project layout

Keep game-owned content under `Assets/_Project/`. Keep vendor distributions, Unity template files and package-managed files in their original locations. Use Unity's AssetDatabase for moves, renames and copies. Preserve existing GUIDs on moves. Never rewrite prefab or scene YAML by hand. Update hardcoded paths, build scene entries, editor tooling and tests alongside a move.

| Folder under `Assets/_Project/` | Contents |
| --- | --- |
| `Art/Environment/` | Project-owned models, textures, materials and shader dependencies for Castle, Woodlands and Sky Ruins |
| `Art/Materials/`, `Art/Shaders/`, `Art/UI/` | Shared materials, shaders and UI art |
| `Prefabs/Environment/` | Placeable architecture, interiors, props, terrain, foliage and assembled level pieces |
| `Prefabs/PushPullTargets/` | Interactive gameplay prefabs, including metal props |
| `Prefabs/` | Player, camera, managers, hazards, pickups and UI prefabs, grouped by system |
| `Animation/`, `Audio/`, `VFX/` | Animation clips and controllers, sound and visual effects |
| `Scenes/`, `Settings/`, `Input/` | Levels, rendering configuration and input actions |
| `ScriptableObjects/` | Game configuration and data assets |
| `Scripts/` | Runtime code by system. Separate pure logic, gameplay, data and UI responsibilities. Keep editor-only tools in Editor folders. |
| `Tests/EditMode/`, `Tests/PlayMode/` | Unit tests and integration tests |

Use placeable prefabs from the project library when building levels. Keep modular pivots, scale and LOD groups intact. Check traversal colliders, layer masks and clearances before treating scenery as playable. Keep decorative versions available for dense sets. Use `PushPullTargetVisuals` on interactive roots and retain the shared highlight renderer feature in each URP renderer. Moving targets need a Rigidbody and restart support. Hanging props need an attachment that moves with the placement root.

After changing the library, check for missing references, unintended vendor dependencies, scene paths and compilation errors. Run affected EditMode and PlayMode tests.

## Environment prefab organization

Under `Assets/_Project/Prefabs/Environment/`, file individual pieces and vendor-authored structures by source pack. Use `Polyart - Dreamscape Castle/` and `TriForge - Fantasy Forest/`. Keep the pack's category structure and put project variants beside their source equivalents.

Group custom combinations from any pack under `Assemblies/` by use. Choose `Buildings/`, `Interiors/`, `Floating Islands/`, `Platforms/`, `Bridges/` or `Decorations/`. Keep shared fog and cloud prefabs in `Atmosphere/`, breakables in `Breakable/` and environmental hazards in `Hazards/`. Interactive metal variants belong in `Prefabs/PushPullTargets/Metal/`.

Do not recreate the Sky Ruins prefab folder. The existing `Art/Environment/Castle/`, `Woodlands/` and `Sky Ruins/` folders store art dependencies separately. Keep `LEVEL_KIT.md` and the Level Kit browser filters aligned with prefab folder changes.

## Metal push/pull aiming

For each metal `PushPullTarget`, including each movable chain link, keep its original collider and add a direct child named `Aim Hitbox` at local identity on `PushPullNoGround`. Add a trigger BoxCollider with Exclude Layers set to Everything so it participates only in queries. Center it on the original collider and extend its bounds by at least 0.5 m per side, with a minimum world size of 2 m on each axis at prefab scale. Keep the trigger on the moving target, clear of the suspension pivot. Leave the Rigidbody and targeting components on the original target.

Use trigger-inclusive aiming and prefer direct hits over expanded hitboxes. Use `PushPullTarget.AimPoint` for direction, range and visibility. It defaults to the aim-box center. For an intentional offset, enable Override Aim Point and set Local Aim Point relative to the target pivot. Keep the hitbox and physics geometry unchanged. Verify near misses, occlusion, offsets and unchanged physical collision with `MetalKitTests`.

# Asset sourcing

Never use generative AI to create or edit game assets or promotional content, including placeholders. Use only human-made assets created by the developer or obtained from licensed sources. Check downloaded assets for AI use and licensing before adopting them. If provenance is unclear, flag it and leave the asset out.

The existing AI-generated Sky Ruins panorama in Level01 may remain temporarily. Do not reuse it in new levels or marketing. Replace it before Steam submission.

1. First, look for a suitable asset already in the Kinetic Rush project and reuse it when available.
   For sound effects, always search `C:\Users\mikae\Desktop\Gamedev\Sound` recursively before sourcing any new clip elsewhere. Verify licensing and human authorship before importing. Copy only the needed clips into `Assets/_Project/Audio/SFX/<sound type>/` and leave the library originals untouched. Group clips by what they sound like, regardless of source pack or editing tool. Record source and attribution separately.
2. If the project has no suitable match, check the Unity Asset Store. Get approval before purchasing or importing an external package.
3. If neither source has a suitable match, flag the gap for the developer to create or source the asset.

# Imported asset packs

Whenever asked to use, edit, or revamp an asset from an imported pack (including POLYGON), first copy it into the appropriate folder under `Assets/_Project/` using Unity. If a project-owned copy already exists, reuse it. Make all edits and assign all project references to the copy. Apply the same rule to pack dependencies such as materials and textures. Never edit the originals in the imported pack's folder.
