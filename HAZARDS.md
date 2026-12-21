# Hazard setup

Keep each hazard's visuals, emitters, colliders and behaviour under a single placement root.
Use separate children for the area that affects the player and the solid part the coin can hit.

## Player contact

- For lethal contact, add `Hazard` to a collider and choose its death cause. Both solid and trigger contacts work.
- For movement effects, add a trigger collider and `HazardMotionVolume` to the same child. Include Player in Affected Layers. The component accepts only the player motor's capsule.
- Velocity Change applies once on entry in local m/s. Acceleration applies on each trigger stay in local m/s². Rotate the child to aim the effect. Zero disables either setting.
- Control Lock Seconds suspends steering, jump, new slides, push/pull and coin firing. Look, gravity, collisions and external motion continue. Overlapping locks use the latest expiry.

For position-dependent effects, submit world-space changes to `KineticPlayerMotor.AddVelocityChange` once or `AddAcceleration` every physics step. The motor integrates acceleration and consumes the sum after ground projection. Do not multiply acceleration by the timestep before submitting it.

## Optional coin destruction

1. Put `CoinTarget` and `OneShotBreak` together on the placement root. Assign `Assets/_Project/ScriptableObjects/Targets/BreakableHazard.asset` as the target definition.
2. Give the body or weak point a non-trigger collider on a layer that collides with CoinPhysics. Leave a traversable gate's opening clear. The coin resolves the nearest parent target.
3. A hit deactivates the root. Use `OnDisable` to unsubscribe and cancel work owned outside the hierarchy. Implement `IResettable` for timers, moving parts and any spawned state. Restart includes inactive roots. A child disabled by its parent keeps its own active flag.

For an indestructible hazard omit both target components. Keep the shared definition free of hazard-specific presentation.

## Verification

Run `ExternalMotionTests` in EditMode and `HazardFoundationTests` and `LevelCompletionTests` in Editor PlayMode. Check the finished placement with a real coin and restart both while active and after destruction.
