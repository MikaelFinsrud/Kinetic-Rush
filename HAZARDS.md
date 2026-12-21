# Hazard setup

Keep each hazard's visuals, emitters, colliders and behaviour under a single placement root.
Use separate children for the area that affects the player and the solid part the coin can hit.

## Player contact

- For lethal contact, add `Hazard` to a collider and choose its death cause. Both solid and trigger contacts work.
- For movement effects, add a trigger collider and `HazardMotionVolume` to the same child. Include Player in Affected Layers. The component accepts only the player motor's capsule.
- Velocity Change applies once on entry in local m/s. Acceleration applies on each trigger stay in local m/s². Rotate the child to aim the effect. Zero disables either setting.
- Control Lock Seconds suspends steering, jump, new slides, push/pull and coin firing. Look, gravity, collisions and external motion continue. Overlapping locks use the latest expiry.

For position-dependent effects, submit world-space changes to `KineticPlayerMotor.AddVelocityChange` once or `AddAcceleration` every physics step. The motor integrates acceleration and consumes the sum after ground projection. Do not multiply acceleration by the timestep before submitting it.

## Wind

Place [Wind](Assets/_Project/Prefabs/Environment/Hazards/Wind.prefab) and resize its Box Collider to fit the route. The default zone is 6 m wide, 4 m high and 10 m long. A cyan arrow shows the force when selected.

- **Direction** is local to the prefab. Use (0, 0, 1) for forward, (0, 1, 0) for up, or rotate the whole zone. The vector length has no effect.
- **Strength** is constant acceleration in m/s², initially 30. Zero strength or zero direction turns off the force and trails.
- **Visibility** controls trail density, width, length and opacity. At 50% you get the original trails. At 100% the wind is much more prominent. At 0% the wind still pushes the player.

The player retains momentum on exit. Wind adds to normal movement, gravity and other forces, so an updraft must overcome gravity. Each zone uses project-owned copies of the trail effect and dependencies from [Vefects Wind VFX – URP](https://assetstore.unity.com/packages/vfx/wind-vfx-urp-398182).

## Black holes

Place [Black Hole](<Assets/_Project/Prefabs/Environment/Hazards/Black Hole.prefab>) at the centre of the pull. Keep the root at unit scale. Select it to see the attraction radius in cyan and the lethal core radius in red. Tune the Black Hole component on the root rather than the generated collider dimensions.

| Inspector field | Default | Behaviour |
| --- | --- | --- |
| Attraction Radius | 12 m | Outer limit for the player capsule centre. Also expands the gold ring and distortion independently of the lethal trigger. Doubling the default radius makes both effects about 41% larger. |
| Attraction Strength | 60 m/s² | Acceleration before the curve multiplier |
| Strength Curve | Smooth falloff | X runs from centre (0) to edge (1). Y multiplies the pull, with negative values clamped to zero. |
| Lethal Core Radius | 1 m | Contact with the black sphere kills the player. The gold ring and lens scale with it. |

The pull adds to existing velocity and acts through scenery. Keep a clear route around the core. The lens bends the opaque background using the URP Opaque Texture option, enabled on the PC pipeline. Adjust Light Bending and Swirl on the Gravitational Lens material. The gold particles come from the project copy of Eric VFX Studio’s FX_Magic Door_Gold.

## Lava

Edit [Lava Base](<Assets/_Project/Prefabs/Environment/Hazards/Lava Base.prefab>) to change both variants. It owns the Lava Volume child, material, box trigger and death cause. Keep the centred unit cube and its collider together. Place the static or rising variant in a level.

Place [Static Lava](<Assets/_Project/Prefabs/Environment/Hazards/Static Lava.prefab>) with its root at the desired surface height. At unit scale the pool covers 8 × 8 m and extends 2 m down. Scale the root to resize the visible volume and lethal trigger together. Keep it level. The trigger affects the Player layer only. The pool stays active across restarts.

Choose one of the six [lava materials](Assets/_Project/Art/Environment/Lava/Materials) on the Lava Volume renderer. Flow X and Y control world X and Z speed in metres per second. Use Metres per tile for the crust size, Flow distortion for movement within the flow, Heat variation for pulse strength and the HDR emission tint for brightness. Adjacent pools using the same material share the same surface pattern. Duplicate a material in Unity before tuning a single pool independently.

The source is Rob luo’s [Stylized Lava materials](https://assetstore.unity.com/packages/2d/textures-materials/stylized-lava-materials-180943). The project copies use a URP shader. Lava04 and Lava05 use the corresponding emission textures from Lava01 and Lava03.

### Rising lava

Place [Rising Lava](<Assets/_Project/Prefabs/Environment/Hazards/Rising Lava.prefab>) at the initial surface height. It fills upward from a fixed bottom. Keep the root level with positive scale. Select the root to see the maximum surface outlined in orange in Scene view with Gizmos enabled.

| Inspector field | Behaviour |
| --- | --- |
| Rise Speed | World metres per second, initially 1 |
| Maximum Height | Metres above the starting surface, initially 10 |
| Start Delay | Seconds after activation, initially 2 |
| Activation Trigger | Leave empty for automatic activation, or assign a player trigger in the scene |

For triggered starts, place [Hazard Activation Trigger](<Assets/_Project/Prefabs/Environment/Hazards/Hazard Activation Trigger.prefab>) along the route, size its Box Collider and drag the trigger into the pool’s Activation Trigger slot. One zone can start multiple pools. Leaving the zone does not stop the rise. Restart restores the initial volume and clears the delay and activation. A player spawning inside the zone activates it immediately.

## Optional coin destruction

1. Put `CoinTarget` and `OneShotBreak` together on the placement root. Assign `Assets/_Project/ScriptableObjects/Targets/BreakableHazard.asset` as the target definition.
2. Give the body or weak point a non-trigger collider on a layer that collides with CoinPhysics. Leave a traversable gate's opening clear. The coin resolves the nearest parent target.
3. A hit deactivates the root. Use `OnDisable` to unsubscribe and cancel work owned outside the hierarchy. Implement `IResettable` for timers, moving parts and any spawned state. Restart includes inactive roots. A child disabled by its parent keeps its own active flag.

For an indestructible hazard omit both target components. Keep the shared definition free of hazard-specific presentation.

## Verification

Run `ExternalMotionTests` in EditMode and `HazardFoundationTests` and `LevelCompletionTests` in Editor PlayMode. Check the finished placement with a real coin and restart both while active and after destruction.
