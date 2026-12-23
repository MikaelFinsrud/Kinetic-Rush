# Kinetic Rush level kit

Open **Tools → Kinetic Rush → Level Kit**. Choose a category, type part of a path or filename, and drag a tile into the Scene view or Hierarchy. Click a tile to select its prefab. Use Refresh after adding assets. The search accepts spaces in place of underscores. Try `Tower Assembled`, `CastleHouse`, `Keep Interior`, `Window 4x4`, `Autumn`, or `Suspended`.

## Fireball Cannon

Drag **Fireball Cannon** from **Hazards**. Rotate the root to face the target, then adjust **Barrel Elevation (°)** on the cannon Inspector. Positive angles raise the barrel. The **Barrel** pivot carries the muzzle and moving collider. Select the cannon to see the flight path, projectile radius and blast at the first solid surface. Keep the muzzle clear of other objects.

Leave **Activation Trigger** empty for automatic fire, or drag in a **Hazard Activation Trigger** to start the delay when the player enters it. A shared trigger can start multiple cannons. The default delay is 1.5 seconds and the cooldown is 3 seconds. Speed is in metres per second, lifetime in seconds and both sizes are radii in metres. Impact Layers controls which solid surfaces detonate a shot. Damage Layers selects lethal targets inside the blast sphere, including those behind cover. Shots expire harmlessly at the lifetime limit.

**Wind Up Time** controls how many seconds before firing the barrel starts glowing. The warning fits inside the start delay or cooldown. Set it to zero to skip the glow. **Recoil Distance** and **Recoil Duration** control the kick and return. **Recoil Curve** sets the fraction of travel over normalized time. The default peaks at 8% and eases back to rest over the remaining 92%. **Spark Count** sets the muzzle burst size.
A coin breaks the cannon. Existing shots continue until impact, expiry or restart. Restart also restores the cannon and resets its timer and trigger.

## Start with an assembly

Under `Prefabs/Environment/Assemblies`, find High Gallery and Vaulted Crossing in `Interiors`, Watch House and Lookout in `Buildings`, and Orchard Isle in `Floating Islands`. Place the root at walking height. Dimensions in the names describe the nominal footprint in metres. Trim, foliage and rocks can extend past the edge.

| Prefab | Layout |
| --- | --- |
| High Gallery | A hall with a central route, stairs on both sides, 4 m galleries and three hanging chandeliers. Allow 16 m of vertical clearance. |
| Vaulted Crossing | A four-way room with a hanging brazier. Align corridors to its paired arches. |
| Watch House | Small building with a 4 m roof. The entrance is offset from the centre. |
| Lookout | Tower with a 12 m roof, partial intermediate landings and low parapets. |
| Orchard Isle | Floating island prototype with a level stone deck, cliff underside and foliage. Reserve about 19 m across and 13 m below the root. |

The Watch House, Lookout and Orchard Isle include a **Clear landing** transform. Use it to align a future encounter or landing. Provide your own route to the roofs using adjacent buildings, movement powers or stairs. No enemy logic is attached.

## Choose components

Paths below are relative to `Assets/_Project/Prefabs/Environment`.

| Folder | What to look for |
| --- | --- |
| `Polyart - Dreamscape Castle/BuildingsFull` | Small and medium homes, store, cathedral, catacombs and keep. Start with the Interior variant for a furnished space. Interior and Exterior versions share geometry, so placing both at the same coordinates causes overlapping surfaces. |
| `Polyart - Dreamscape Castle/Building` | Church and shop sections, modular floors, walls, stairs, bridges and tower assemblies. NoInterior variants suit distant buildings. |
| `TriForge - Fantasy Forest/Ruins/Interior` | Doors, windows, halls, cells, stairs and modular rooms. Pick matching nominal widths and heights. Check the pivot before snapping. |
| `TriForge - Fantasy Forest/Ruins/Structures` | Ruined towers, gates and a keep. |
| `Polyart - Dreamscape Castle/Stones`, `TriForge - Fantasy Forest/Rocks`, `TriForge - Fantasy Forest/Trees` | Cliffs, outcrops and seasonal vegetation. Use the Terrain and Foliage filters for related pieces. |
| `Polyart - Dreamscape Castle/Props`, `TriForge - Fantasy Forest/Doodads` | Decorative furnishings and small objects. Choose interactive equivalents from the metal categories. |
| `Assemblies` | Custom Buildings, Interiors, Floating Islands, Platforms, Bridges and Decorations. Use the Assemblies filter to browse all six folders. |
| `Atmosphere` | Fog and cloud effects. |

The kit uses copies of Polyart Dreamscape Castle and TriForge Fantasy Worlds – Forest. Matching geometry keeps its original scale and pivot. The project uses cooler masonry and restrained greens, with original seasonal variants. Keep the temporary Level01 panorama out of new scenes.

## Metal interactions

Drag a complete prefab from `Prefabs/PushPullTargets/Metal` in place of a decorative prop. Avoid stacking the interactive and decorative versions. The centre pivot on a physics prop can differ from its visual source.

| Category | Placement and interaction |
| --- | --- |
| Fixed | Solid anchor for moving the player. Doorways have an acquisition trigger and separate solid frame colliders. |
| Loose | Movable Rigidbody. Place just above a solid surface. The decorative coin variants are loose props. The gameplay coin remains in `Prefabs/PushPullTargets/Coin.prefab`. |
| Suspended | Place the root at the ceiling or beam. Leave a clear swing arc. Move the parent, keeping its scale uniform. The articulated chain uses individual links and costs more physics time than the single-body hanging props. |

Keep `PushPullTarget`, `PushPullTargetVisuals` and the targeting collider together. Gameplay uses PushPullGround for these props and Ground for traversable architecture. The shared URP highlight handles the meshes without requiring emission on each material.

## Before shipping a level

Test the route in Play Mode. Check stair lips, doors, thin railings, landing clearance, loose prop contact and reset. Complex buildings can contain thousands of renderers and colliders. Profile the furnished versions and replace inaccessible scenery with exterior-only pieces when appropriate. Decorative foliage and background pieces do not guarantee walkable collision.
