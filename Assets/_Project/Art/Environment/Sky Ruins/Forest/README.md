# Sky Ruins forest kit

Drag finished prefabs from `Assets/_Project/Prefabs/Environment/Assemblies` into a level. Local Y = 0 marks the walking surface or the base of the plinth. The long axis runs along Z.

| Assembly | Placement |
| --- | --- |
| Lantern Gate | 4 × 4 m deck with a central arch and two lights facing −Z |
| Guardian Shrine | 4 × 4 m deck with a statue and broken wall along the +Z edge |
| Broken Causeway | 4 × 8 m span centered on the pivot |
| Ivy Stair Landing | 4 m stair run from −Z up to a 4 × 4 m landing at +Z. The lower end sits 2 m below the pivot. |
| Counterweight Plinth | Place at ground level. The suspended weight is an anchored push/pull target. |

Find individual modules under `Assets/_Project/Prefabs/Environment/TriForge - Fantasy Forest` in `Ruins`, `Doodads` and `Foliage/Summer`. The deck extends from its corner pivot toward +X and −Z. Hang ivy from its top edge. The guardian and foliage are decorative. The deck, stairs and dais use Ground for collision.

## Interactive props

Use the gameplay prefabs in `Assets/_Project/Prefabs/PushPullTargets` for interactions. The coin in `Doodads` and iron parts in `Ruins` are visual sources. The assembled meshes in `Targets` use the existing target pivots and scales. Brass marks fixed anchors and silver marks movable weights.

Add `PushPullTargetVisuals` to the target root. Unity adds `PushPullTarget` if needed. Keep the targeting collider and gameplay layer appropriate to the interaction. At startup the script finds mesh and skinned mesh renderers on the root and its children. Leave their materials as authored. The PC and mobile URP renderers draw the glow through the Push Pull Highlight feature. If you create another renderer, include that feature and assign the same highlight shader.

## Sources

Models and textures are project copies from TriForge Assets' Fantasy Worlds - Forest. The shared Sky Ruins lantern uses copies of the Dreamscape Castle lantern mesh and cart atlas. Materials use URP Lit with static foliage. The target meshes combine the prison beam joint and bolt, or use the treasure coin. Make further edits to the project copies.
