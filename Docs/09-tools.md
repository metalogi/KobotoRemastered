# 09 — Tools: original behaviour and the remaster

Written 2026-12-16 for Stage 3 of the plan ([07](07-upgrade-plan.md)). For each tool it records what the original code does (`Assets/Original/Plugins/Juncore.js` and the `*Muscle.js` components), what the remaster did, and what changed in Stage 3. Distances, speeds and forces in the original are at 10× the remaster's scale. Where the original's units do not convert cleanly (its custom gravity and per-tool force scales), the remaster keeps its own values, and these are tuned by feel.

Naming: original `DoubleWheels` = remastered **Wheels**; original `QuadWheels` = remastered **DoubleWheels**.

## Summary

| Tool | Original | Remaster before Stage 3 | Stage 3 |
|---|---|---|---|
| Wheels | Tilt drives along the ground up to a top speed; a slope force (`floorTangent·floorNormal.z·3000`) helps on hills | Drive force with an acceleration curve, frictionless on the ground, air response | Unchanged. The slope force is a candidate if hills feel too hard |
| DoubleWheels | As Wheels, plus `roofGrab`: sticks to a ceiling within 6 (0.6 m), unless the ceiling is a physics block; slower when the creature also has a magnet | Ground and ceiling drive, turns to meet ceilings | Ceiling hold force is an inspector field. Not ported: the physics-block exception and the magnet slow-down |
| Spring | Bounces when the ground is within 10 and falling; first bounce 0.8× preferred speed; later bounces settle towards it (damping 0.6); keeps some forward speed; adds a moving platform's velocity; shoves a hit physics object down (0.5·vy·mass); bounces a passenger | Charges briefly on landing, then bounces towards a preferred speed (settle 0.8) | **Shoves loose physics objects on landing.** **Coil animation and boing restored:** the prefab pointed at the old Maya file for its clip, so it never played; the coil now squashes on landing and stretches on launch using the keys from the model's Take 001 (scaled about the coil top), and plays spring.wav (the original springBoing) on launch. All constants are inspector fields. Its launch is kept apart from the forces of the other tools (2026-12-24): with DoubleWheels or the propeller, their force was added to the launch as speed and shot the creature off at over 100 m/s. Not ported: platform velocity |
| Magnet | Pulls up towards a creature, or a surface tagged `magnetic`, within 60 (6 m), harder when closer; within 25 (2.5 m) of a creature it **links**: a creature with no tools, or with QuadWheels and not on a ceiling, rides on top; otherwise the magnet creature hangs 15 (1.5 m) below. A hanging creature lets go when it lands | Pull towards `magnetic` surfaces within 12 m only; no creatures | **Pulls towards creatures and links them**, with the original's rule for who carries whom; lets go on landing, death, rescue or removing the magnet. Pull range and force are inspector fields |
| Propeller | Hovers at a set height over ground (thrust from height error and vertical speed); tilt gives forward speed; **wind zones add to its speed**; spins down when not over ground | PD hover with a height target; tilt drive | **Wind zones push it.** `windResponse` sets how much |
| Parachute | Opens when falling faster than 35 (3.5 m/s) with no ground within 20 (2 m); closes when rising, landing or near the ground; falls at a set speed; tilt steers | Opens when falling faster than 0.2 m/s; holds a slow fall; closes on landing, ceiling or rising; wind | **Does not open within 2 m of the ground.** Thresholds and steering are inspector fields. Kept the remaster's lower opening speed |
| Hammer | Works by itself: looks ahead (1.5× detect range), down from a point ahead, and straight down; breaks `BreakableWall`/`ShatterBlast` and pushes loose objects; 45° swing in 0.15 s, then 1 s cooldown | A physical swing driven by an animation, but it only broke things in the first second after being attached (its timer never reset) | **Swings by itself whenever a breakable is ahead or below, and keeps swinging without a pause while one still is** (Ed's choice, 2026-12-24; there was a 1 s cooldown before). Each swing breaks in its active window. Breakable walls also break if the hammer is already inside them when it swings. It also smashes `ShatterBlast` floors (`LevelObjectShatter`, 2026-12-24). Not ported: pushing loose objects |
| Jetpack | Fires when attached; each jetpack burns once and is used up; the level sets how many | Each press burns for 0.9 s; counts start at 0 and pickups add one | **Levels set a starting count** (`Level.startingJetpacks`, G6). **HUD button added:** Game.prefab never had one (only a stray copy in the unused EasyJet scene), so fitted jetpacks could not be fired; Koboto ▸ Tools ▸ Add Jetpack HUD Button makes it, showing the selected creature's count. Space also fires it. Burn and thrust are inspector fields |
| Catapult | Mounted on the creature's back, works by itself: when another creature is within 14 (1.4 m) behind, it reverses a fall into a small upward speed, keeps 85% of its velocity, lifts it 8 (0.8 m) and launches it up and slightly back over the catapult; arm flips 45° and resets over 0.5 s, then 1 s before it can fire again | Missing | **Ported** (`AttachmentCatapult`). Launch speed (14 m/s) is a starting value for tuning |

## Catapult

- `EAttachmentType.Catapult` was added at the end of the enum, so existing serialised values keep their meaning. It mounts on a new `Back` attach point. Creature prefabs have only `Front`, so `Koboto` creates `Back` at runtime by mirroring it.
- `Assets/Remastered/Editor/Scripts/ToolSetupTool.cs` builds the prefab (`Resources/Prefabs/Attachments/Catapult.prefab`) from the original model `catapult_fbx.fbx` (now imported at 0.1 scale, like the hammer), a Standard-shader copy of its material, and the sound `FX/catapult_02d.wav`. The same tool adds the HUD button by copying the hammer's button with the icon `Sprites/AttachmentIcons/Catapult.png` (the original 64 px icon).
- The model's orientation on the creature's back was worked out from the original prefab without being seen. If it faces the wrong way, rotate `catapult_model` in the prefab (and flip the sign of `flipAngle` if the arm flips the wrong way).
- Like the original, it flings only creatures, and fires only while its own creature is alive.

## Several creatures

- **Switching:** on levels with more than one creature, Tab, or tapping or clicking on or near a creature, selects it (`Level.PressStarted`; where holding steers, only a quick tap does). The tool buttons and the camera follow the selected creature, and an arrow shows above it (`SelectionMarker`) while there is another to choose. When the selected one gets home, the other is selected. The steering magnet's lines go to one creature only: the one on the screen nearest the held side. Tilt moves every creature, as in the original.
- **Tool limits:** `Level.toolLimits` can cap how many creatures carry a tool at once (for "DoubleWheels ×2" and similar). The HUD button shows how many are left; tools not listed are unlimited. The values come from the original level data in Stage 4's converter.
- **Linked creatures:** a carried creature becomes kinematic and a child of its carrier, and applies no forces of its own. `Koboto.RideOn` / `StopRiding` handle this; any state change other than Alive, or removing the magnet, ends it.

## Tuning in the inspector (G12)

Tool constants are now serialised fields with tooltips on each tool prefab: magnet pull range and forces, link distance and spacing; spring preferred speed, first-bounce factor, settle, forward speed kept, push; parachute opening thresholds, steering and drag; jetpack burn time, thrust and steering; propeller wind response; hammer detect range, cooldown and swing time; DoubleWheels ceiling hold; all catapult values. The creature's turning-to-land distances moved into `KobotoParameters` (`alignToGround…`, `alignToCeiling…`), so they can differ per creature.

Changing a field in a prefab applies to every level. Per-level overrides are not supported.

## Tools placed in levels

The plan listed `Addon` objects in 8 scenes as tools placed in levels. Each turned out to be a single tool object at the scene root, left over from editing: DoubleWheels at (760, −142, −34) in several scenes, and a Parachute at the origin of `reflectionTest`. Nothing in the original code picks them up (`PickUpComponent.OnTriggerEnter` returns immediately), so they are not gameplay and need no support. The level converter can ignore them.

## Tool test level

`Assets/Remastered/Scenes/Test/ToolTest.unity`, built by *Koboto ▸ Tools ▸ Build Tool Test Level*. It is a copy of Level 6 (for its cameras, lighting and breakable walls), with a flat test strip 30 m below the level geometry. Every tool is available, there are 99 jetpacks and two creatures. Left to right:

1. Start: two creatures, 3 m apart (Magnet links, Catapult).
2. A red magnetic ceiling 5 m up (Magnet).
3. A loose box (Spring push).
4. A breakable wall copied from Level 6 (Hammer).
5. A ramp up to a 6 m ledge, then a drop (Parachute, Propeller, Jetpack, Spring).
6. A ramp into a low tunnel (DoubleWheels on the ceiling).
7. A raised edge before the end wall.

It is in the build list but not in the game's level order. To play it, press L on the world map and use the *Tool test level* button (editor and development builds only), or start a build with `-skip-splash -play-tool-test`. Opening the scene on its own and pressing Play does not start the game; start from `Main` as usual. Winning it records nothing in the save. Wind is tested in Level 10.

`Assets/Remastered/Editor/Tests/ToolTestLevelTests.cs` plays it from `Main` and checks:
- every tool fits on both creatures and runs for 1.5 s without errors;
- the jetpack starts at 99 and a burn uses one;
- a creature dropped onto a magnet creature links on and is released when the magnet comes off;
- the catapult throws a creature behind it (first run: 9.9 m up, about the same height as a spring bounce);
- the hammer breaks the test wall.

Run it with `-runTests -testPlatform EditMode -testFilter ToolTestLevelTests`. EditMode tests only enter play mode when the test method itself yields `EnterPlayMode`, not a helper coroutine.

## Layers

Creatures are on layer 8, which has no name in the project. The creature sensors ask for the layers `Default` and `Koboto`, and since no layer is called `Koboto` they see `Default` only. So they never see other creatures, or the layer-8 objects in Level 1 (30 objects, including `w1p1-floor` and tree clones). The magnet, hammer and catapult do their own raycasts on all layers. Naming layer 8 would change what the sensors see in Level 1, so it is left for the Stage 4 converter to settle (G18). The original used layer 8 for level geometry and 9 for creatures.

## Not done

- Wheels slope force; DoubleWheels physics-block exception and magnet slow-down; spring platform velocity; hammer pushing loose objects.
- The original's per-level tool counts and jetpack counts still have to be read from the original scenes (Stage 4 converter). Until then every ported level keeps its current tools with no limits and 0 jetpacks.
