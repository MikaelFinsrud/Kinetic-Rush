# Enemy and combat authoring

Open **Assets/_Project/Scenes/Levels/Combat Showcase.unity** in Unity and press Play. This is a separate copy of the Sandbox arena. It is for testing in the Editor and has no build profile entry.

* **E** shoots a straight coin. Aim at the archer's exposed head at spawn. A blocked shot consumes the coin and pushes the enemy once.
* **Right mouse** pushes. **Left mouse** pulls. Aim at the weapon itself to disarm, or at the armored actor to move its body. A direct collider hit takes priority over an expanded aim box. Aim at an incoming arrow and push to send it back along the acquired camera direction.
* **R** restores the encounter. A reset cancels souls and active projectiles and re-equips enemies.

## Example loadouts

| Prefab | Position from spawn | What to test |
| --- | --- | --- |
| Imp Archer | Ahead | Stationary, armored torso, predictive steel arrows at 13 m. Pull the gold bow away to stop shooting. |
| Orc Raider | Left | Ground pursuit inside 12 m. Protected head and torso. Aim below the waist for a kill. Throws its axe inside 9 m or cleaves up close. Has a short unarmed claw attack after losing the axe. |
| Sky Shaman | Right | Air patrol, no metal. Fires a purple bolt with random angular error inside 14 m. |

All distances use world units. Range tests measure from Cast Point to the player's center of mass, including height. Keep actor roots at unit scale.

## Create a new enemy without code

1. In **Assets/_Project/Prefabs/Enemies**, right-click **Base Enemy** and choose **Create → Prefab Variant**. Name it and move it into **Characters**. Open the variant in Prefab Mode and drag a prefab from **Rigs** under its root. Position the rig's feet half the capsule height below the root. Place the actor's pivot half the capsule height above the ground.
2. On **Enemy Combat**, select a Model Override or keep the nested rig. Set Armor, Weapon, Attacks, Initial Delay and Energy. Pick equipment from **Weapons** and ammunition from **Projectiles**. Clear Weapon for a spellcaster. Put a melee attack above a ranged attack for a hybrid. All variants inherit the death reward from **Effects**. Edit Base Enemy for shared defaults and the variant for individual differences.
3. On **Enemy Motor**, set movement, flight, speed, turning, aggression and stopping range. Set up the waypoints on the scene instance. Place the actor above the floor for a flying enemy.
4. Select the actor with Gizmos enabled. Yellow damage boxes are protected and red boxes are vulnerable. Cyan markers show travel nodes. Fit the Capsule Collider for locomotion and contact, then adjust the section boxes separately. Move Cast Point just in front of the chest and clear of nearby walls.
5. Keep the Rigidbody, Push Pull Target and Push Pull Target Visuals on the root. Set Rigidbody mass for physical acceleration and Interaction Mass for how the impulse splits with the player. The example actors use Suspended target behavior to keep player forces from freezing the character against walls.
6. Test a shot in each region, a disarm, an armor push, death and R. Check the enemy at low and high player speeds.

## Models, equipment and animations

The example **Imp Rig**, **Orc_Male Rig** and **Puglin Rig** prefabs hold bone references separately from behavior. Drop one into **Model Override** to swap it at runtime. To see a permanent swap in the editor, replace the nested rig child in a new base prefab. Keep only one active Enemy Model child. The replacement inherits the actor's existing collider, hit bands, attack list and movement settings.

To prepare a custom model, create a visual prefab with its origin at its feet and the character facing the actor's local +Z. Preserve any rotation needed to correct the source model. Add **Enemy Model** and assign Grip to a hand or a child socket.

### Fitting and swapping armor

1. Open **Prefabs/Enemies/Rigs/Orc_Male Rig** or **Imp Rig** in Prefab Mode. Search the hierarchy for **t:ArmorMount**. The helmet is under Head, the cuirass under spine_03 and the two shoulder plates under their respective clavicles. Each is a separate renderer. The rig shows all available rigid pieces while editing.
2. Select a piece. Drag an **ArmorSO** from **ScriptableObjects/Combat/Armor** onto Armor Mount → Armor and click **Apply mesh and material** to preview. The 05_C set is fitted to the Orc and 01_A to the Imp. To add another part, create an empty child under the appropriate bone, add Armor Mount and repeat. Assign the same Section to all pieces that should light up together.
3. Use the child's local **Transform** position, rotation and scale or the Scene handles to fit it from the front and side. Save the rig for a shared fit. For a one-off change, edit the nested child in the enemy variant and leave the override there. The shared armor asset stores no model-specific offsets.
4. On **Enemy Combat → Armor**, enable the protected regions. Head controls the helmet, Body controls the cuirass and both shoulders, and Legs controls mounted leg pieces. The Imp has Body enabled. The Orc has Head and Body enabled. Play Mode applies these flags. An empty section can still provide binary damage protection but has no visual target.
5. Use **Create → Combat → Armor** to define a new part. Choose one Section, a centered mesh, a URP material, Metal and optional Interaction Mass. Mass is added once per equipped piece to the root's interaction mass. For an existing skinned piece, add Armor Mount to its own renderer and leave the asset mesh and material empty, as with Ranger Knee Pads. Never put a mount on a renderer that also contains skin or clothing you want to exclude from the glow.

### Section hitboxes

Base Enemy contains **Head Damage**, **Body Damage** and **Legs Damage**. Each owns a single physical Box Collider and a child **Aim** trigger. Adjust each collider with Edit Collider in Prefab Mode. Move the Damage transform to reposition the pair together. Edit only the Aim collider's center or size to change targeting tolerance. Fit the three damage boxes edge to edge without gaps. Check the shoulders from the front and side.

* The damage box on Ignore Raycast accepts CoinPhysics hits only. Coins, arrows and loose weapons use that layer. The root capsule excludes it. Hits use the section that actually collided, including unarmored sections.
* Aim boxes are query-only on PushPullNoGround. Only equipped metal sections qualify. Direct hits take priority over near misses. The helmet glows for Head, both shoulders and the chestplate glow together for Body, and all fitted leg armor glows for Legs. Character skin and clothing stay unlit.
* Keep all six boxes on the actor even if it wears no armor. Armor meshes need no colliders. Every push or pull still uses the actor's centered Rigidbody.

The rigid pieces are derived from project copies of Polytope Studio's Low Poly Modular Armors Free (Standard Unity Asset Store EULA). The shoulder meshes and chest sections were separated from the body models. The project uses the copied base texture with URP Lit. The original pack's custom shader and its color controls are not required.

Assign **Enemy Pose** for animation. The examples use a four-limb procedural driver, an angular impulse on the capsule and constrained swinging limbs during knockdown. Recovery rights the capsule and blends the limbs back in. This is a lightweight ragdoll with one physical collider. For authored animation, assign an Animator with float **Speed**, bool **Down** and optional trigger parameters matching your attacks. Provide transitions for movement, falling, getting up and attacking. Disable root motion so the motor owns movement. The example FBXs have no embedded attack clips.

### Weapons and projectiles

Duplicate **Steel Arrow**, **Iron Axe**, **Sun Bow** or **Void Bolt**. Replace only the visible child and adjust the physical collider. Match the pivot to the hand. Grip Offset uses hand space. Grip Rotation uses the actor's rotation by default, or the socket rotation with Use Hand Rotation checked. The projectile travels along its local +Z at launch.

* Keep a metal item's target kind set to Coin. The example Rigidbody mass is 0.09. The free coin force path uses Rigidbody mass directly. Lower masses give faster redirects. Pull Force Multiplier adjusts pulls separately.
* Keep a physical collider on the root. Fit the direct child **Aim Hitbox** to it on PushPullNoGround at local identity, with a trigger Box Collider excluding everything. Center it on the original collider. Add at least 0.5 m per side and keep every dimension at least 2 m at prefab scale.
* Clear Metal for magic that cannot be pushed or pulled. Hostile projectiles kill on impact. Metal ammunition turns into loose equipment after a world impact. A redirected shot can hit its original shooter. Held weapons stop granting their required attacks when they are thrown or disarmed.
* Shots Per Attack sets the number of prewarmed projectiles per ranged entry. Set it above lifetime divided by the total attack cycle for uninterrupted fire. A full pool skips the shot. Lifetime zero disables timeout. Keep an eye on anchored projectiles that stay active while held.

## Attacks and navigation

Create an asset via **Create → Combat → Enemy Attack** or duplicate a preset under **Assets/_Project/ScriptableObjects/Combat**. Editing a shared asset changes every actor using it. The first eligible attack wins. Eligibility checks range, line of sight and required weapon. Windup delays release and Cooldown is shared by that actor's attack list. Losing sight, being knocked down or changing to another eligible attack cancels a windup.

| Field | Behavior |
| --- | --- |
| Melee | Checks distance and forward half-angle at release. |
| Projectile | Fires the assigned Combat Item. Requires Weapon can require a bow or staff. |
| Throw Weapon | Throws the actual held item. Include a weapon-free follow-up. |
| Tracking | Turns the aim vector toward the player's center by Degrees Per Second. |
| Predictive | Solves the constant-speed interception using current 3D velocity. Falls back to direct aim if interception is impossible. |
| Scatter | Snaps to the player and samples a random error inside Miss Degrees at release. |

Movement and Flying are independent. Static actors still receive impulses. Patrol loops through world-axis offsets from the spawn position. Follow starts within Aggro Radius and brakes near Stop Distance. Flying followers aim to stay Flight Height above the player.

For ground pathfinding, add a NavMesh Surface to the level, select the default agent, include walkable geometry and bake. Exclude actors and projectiles. The motor reads corners and steers its Rigidbody. It cannot automatically jump gaps or climb links. Without a reachable NavMesh sample, and for flight, it first tests a clear route and then searches the waypoint graph. Place intermediate points with line of sight around corners, including vertical clearance for fliers. A blocked route with no connected nodes makes the enemy wait. On unbaked levels check for ledges manually. The showcase uses the open floor of Sandbox without a baked surface.

## Tuning hits and rewards

* Set **Player Combat** on the Player prefab. Fire Speed uses full 3D speed, including falls. Fire Grace keeps contact kills active after slowing down. Fire protects against touching an enemy. It does not block attacks, projectiles, hazards or incoming metal.
* Metal Kill Speed uses world speed. Watch for fast returning weapons and coins. A slow recovered coin disappears and leaves the cooldown alone.
* **Coin Shooter** controls the normal cooldown. Enemy death resets it immediately. **Coin** controls minimum damaging impact speed. A shot into an uncovered section kills and consumes the shot. If a shot contacts armor and an exposed section in the same physics step, armor wins. The coin breaks and delivers one centered push without a kill or cooldown reset. Armor has no durability.
* **Enemy Motor** controls Knockdown Speed (the velocity change from a single impulse), Recover Seconds and Fatal Drop. Hazards use the same death receiver interface as the player. Kills from any cause reward the player once.
* **Soul Burst** plays a pop and a colliding burst, then homes four energy orbs toward the player. Each arrival grants a share of the enemy's Energy setting. Adjust Flight Time and the child particle system for timing, size, gravity and lifetime. Clearing Reward makes the energy grant immediate.

## Asset sources and checks

Characters and weapons use project-local copies from Quaternius [Fantasy Races](https://quaternius.itch.io/characters-fantasy-races), [Dungeon Monsters](https://quaternius.itch.io/bestiary-dungeon-monsters-kit), [Modular Outfits](https://quaternius.itch.io/modular-character-outfits-fantasy) and [Medieval Weapons](https://quaternius.itch.io/lowpoly-medieval-weapons). Keep the [Quaternius license](https://quaternius.com/license.html) in mind when sharing source files. The effects and sounds reuse existing project assets.

Run **CombatMathTests** in Edit Mode and **CombatTests** in Play Mode. Also run **MetalKitTests** and **PushPullTargetLockTests** after changes to targeting or forces. The gameplay scripts live in Scripts/Combat, the math in Scripts/Core/Logic/Physics and the shared shot response in Scripts/Targets/Logic/Coin.
