# 07 — Plan: playable first

Revised 2026-12-16. The goal changed from "restore all 60 levels to original playability" to **get a playable game up quickly**: every tool working and as many levels as possible, without close fidelity to the original. The earlier full-fidelity plan (Phases 0–7) is in git history at `a6dc252`. Its later phases (device release, rendering, art, modernisation) are kept below under "Later", in shorter form.

## Ground rules

- **Behaviour comes from the code.** The original's behaviour is read from the pristine `.js` scripts in `Original/KobotoU4/KobotoU4/Assets` (not the repo's `Assets/Original`, which has edited copies; doc 08). Scene data provides each level's parameters. There is no plan to record all 60 levels. The Unity 5.6 copy (doc 03) is used only to look at a specific level or mechanic when the code is unclear.
- **Close enough is fine.** Port what a mechanic does, not its exact numbers. The original ran at 10× scale, 25 Hz and different gravity, so values are converted roughly and then tuned by feel.
- **Some levels will need tuning.** Converted levels are expected to need adjustments (positions, forces, gaps) before they can be completed, and those adjustments are fine to make.
- **Skip levels that depend on missing assets.** A level is skipped when it depends on a missing asset for gameplay (collision or a creature or mechanic that cannot work without it). A missing *visual* is replaced by a simple stand-in or removed, and the level stays in.
- **Do the cheapest levels first.** Order levels by the new mechanics they need, not by build order. A level that needs an expensive one-off goes last or is skipped.

## Decisions

| # | Decision | Status |
|---|---|---|
| D1 | Level scope | **As many of the 60 as practical.** Order and skip list below |
| D2 | Reference for behaviour | **The original code** (pristine `.js`), not recordings. Use the Unity 5.6 copy only for spot checks |
| D9 | Physics target | **Gravity −15** (Ed, 2026-12-18, after play-testing the converted levels). Gravity is tunable in `PhysicsSettings.asset` and live with F2. History: on 2026-12-16 it went back to the original's −9.08 (−90.81 at the remaster's 0.1× scale), because the remaster's −15 had only been tried on the first few levels; play-testing levels 11–60 brought it back to −15. Only gravity changes: the timestep stays at the remaster's 100 Hz |
| D11 | First playable platform | **Unity editor and a Windows desktop build**, keyboard (and gamepad if cheap). iOS comes later, so D6 (Mac), D7 (controls) and D8 (minimum iOS) wait until then |
| D4 | Render pipeline | **Stay on Built-in** until the game is playable |
| D5 | Front end | **A plain level list** covering every playable level, plus the existing World 1 map. World 2/3 maps, tutorials and trophy room come later |
| D10 | Maya | **Maya 2017/2018 is installed** (found 2026-12-17). It was used to export the 13 missing models from their original Maya files (below), so no level is skipped for a missing model any more |

## Missing models: which levels they affect

The 13 models with no FBX were checked against how each level scene uses them (component types referencing the model, 2026-12-16). Only one of them is used for collision. **All 13 were recovered on 2026-12-17** (see below), so they no longer block or degrade any level.

| Model | Levels | How the scene uses it | Treatment (2026-12-17) |
|---|---|---|---|
| `hungry_caterpillar` | 48, 49, 57 (W3-8, W3-9, W3-17) | Skinned, animated creature that drives the caterpillar mechanic | **Recovered with its rig, skin and `walk`/`eat` clips. The three levels are no longer skipped**; they need the caterpillar mechanic ported (wave 4) |
| `jetPakIceMonsta` | 27 (W2-7) | Mesh and **mesh collider** for the ice-monster chaser (the movement comes from a script; the model has no animation) | **Recovered**, collider meshes included. No stand-in needed |
| `chase_slope` | 39 (W2-19) | Mesh, no collider | **Recovered**. No stand-in needed |
| `CAVE1/2/3` | 25 (W2-5) | Meshes, no collider | **Recovered**. No stand-in needed |
| `snow1/2/3`, `snow1_lb` | 22, 37 (W2-2, W2-17) | Meshes, no collider | **Recovered** |
| `bambooA` | 17 World 3 levels | Animated scenery | **Recovered**, with its clip |
| `w1_bgTree` | 20 (W1-20) | Background mesh | **Recovered** |
| `tutorialSign1@On` | 58 (W3-18) | Animation clip | **Recovered**, with its clip |

The "animation" earlier listed for `jetPakIceMonsta`, `chase_slope` and the caves is only the empty legacy `Animation` component that every Unity 4 model import added; none of those Maya files is animated.

The other 33 models needed by the levels have FBX files in the repo and are fixed by GUID remap (Stage 1). Butterfly wing animation is lost (scenery only).

How the 13 were recovered (2026-12-17):

- Sources: the original `.mb` files, which survive in the git-ignored Unity 5.6 copy (`Original/KobotoU4_unity56/Assets/Local Assets/Models/...`). They were exported headless with Maya 2018 (`mayapy`, FBX plugin, animation baked over the playback range, no embedded textures, Y up, cm), the same method as the world select models. Each is written next to the other conversions as `Assets/Original/Local Assets/Models/<same subfolder>/<name>_fbx.fbx`; `tutorialSign1@On` became `tutorialSign1_On_fbx.fbx` to avoid Unity's `model@clip` file-name convention.
- References: each `.meta` takes over the Maya file's GUID and the Unity 4 sub-asset IDs. The IDs come from the Unity 4 metas' `textMetaNamesToFileIDs` table, which lists the exact ID of every game object, transform, renderer, mesh filter, skinned renderer and `Animation` component, plus the mesh and clip IDs. The level scenes need no remapping, and `tools/level_missing_assets.py` no longer lists any of the 13.
- Import settings: Legacy animation; unit conversion off, so 1 Maya cm = 1 unit (the other level FBXs give the same numbers: they are labelled metres and imported with conversion on); materials not imported (the scenes' renderers carry their own, and the `.mat` files are already in the repo); normals and animation compression as in the Unity 4 metas.
- Caterpillar: 44 joints, 23 skinned meshes (22 hairs and the head), and 24 rigid body parts and legs parented to joints. The Unity 4 clip split is kept: `walk` (frames 1–52) and `eat` (53–105), under the IDs the levels' `Animation` components list. Unity 6 numbers the repeated joint names (`joint11`, `joint11 1` … `joint11 5`) the same way Unity 4 did, so the clip paths match the scene objects. The old `idle` clip had already been dropped from the Unity 4 import; only the test scene `colorTest2` still lists it.
- `chase_slope.mb` now holds only `polySurface1`, the one mesh its level uses (the Unity 4 meta also named three meshes since deleted from the file).
- Checked: Unity 6 imports all 13 without errors. Their vertices are identical to the Unity 4 project's own import cache (`Library/metadata`, 2013), including pivot handling, except 2 of 24 vertices of one jetPakIceMonsta collider, which differ by rounding. All 898 scene objects across the original scenes that link to the 13 models find an imported object of the right type, name and parent. Transforms that are not animated match the scenes exactly; the caterpillar scenes store a mid-animation pose on the animated joints.

## Stages

```
Stage 1  Repo whole + Unity 6 ──► Stage 2  Playable loop ──► Stage 3  All tools ──► Stage 4  Level pipeline + creatures ──► Stage 5  Levels in waves
```

Stages 3 and 4 can overlap once Stage 2 is done.

### Stage 1 — Make the repo whole and move to Unity 6 (S–M)

Recover the assets the levels need (all from the Unity 4 folder, with their `.meta` files so GUIDs resolve; doc 08):

- The eight physics materials; `fireworks.js` and `Button.js` (needed later for shims); the two missing music tracks.
- **Fix the 33 models that have FBX files** by remapping `guid:` references in scene and prefab YAML from the Maya file to the matching `*_fbx.fbx`. For the 24 with identical sub-asset IDs, the GUID alone is enough. The 9 with different IDs (`token`, the three houses, `butterfly`, `treeguy`, `falltree`, `owlFace`, `sky1`) also need a per-model ID table. `tools/level_missing_assets.py` measures progress: its "maya" column should fall to the 13 above.
- Add `level08`, `Level09`, `Level10` to the build list and fix the `level08` case (R2, R3).

Then upgrade the engine, **directly to Unity 6 LTS** (no intermediate hops):

- First delete the legacy Image Effects, `Assets/Original/Editor`, and the unused packages (R7).
- Open in Unity 6, let the API updater run, and fix compile errors (`SetVertexCount`, `EnumMaskPopup`, `FindObjectOfType`, physics renames).
- Leave the `.js` files and their `.meta` files in place, because their GUIDs are needed for the shims in Stage 4.
- Play levels 1–10 and fix whatever broke. Feel will differ slightly after the PhysX change, which is acceptable.
- If the upgrade gets stuck for more than a few days, go back to 2019.1 for Stages 2–4 and upgrade afterwards. The work in those stages does not depend on the engine version.

Exit: Unity 6 compiles cleanly; levels 1–10 load and can be completed in the editor; the 60 level scenes have no unresolved mesh references except the 13 models above.

### Stage 2 — A playable loop on desktop (S)

The smallest set of fixes that lets someone play from the menu through every live level and keep their progress:

- Input works outside the editor: enable keyboard in player builds (I1) and add gamepad if the legacy Input Manager makes it cheap. Tilt stays as it is until the iOS work.
- Progression: last-level save crash, wrong unlock index, world indexing, crossing into the next world, end of game (P1–P5).
- Gameplay crashes and visible bugs: bonus-token lookup (G1), tool removal skipping `OnRemoveFromKoboto` (G3), null guards with clear messages for converted levels (G8, G9).
- Strip per-frame `Debug.Log` from physics paths (G11), because it costs frame time even on desktop.
- **Tunable gravity (D9).** Today gravity is set in exactly one place, `ProjectSettings/DynamicsManager.asset` (−15), and no code overrides it. Move it into a small physics-settings asset that the game applies to `Physics.gravity` at startup, defaulting to −9.08. Add a debug control (keys, or an on-screen slider in development builds) to change it live during play, so values can be compared in the same level without rebuilding. Then replay levels 1–10 at −9.08 and retune whatever was tuned for −15. Jumps, springs and parachute timing are likely to need the most work.
- **Level list menu**: a simple screen listing every live level in `GameData`, grouped by world. Locked/unlocked status can come later, and a debug "all unlocked" switch is useful.
- A Windows build that boots to the menu.

Exit: a Windows build that plays levels 1–10 in sequence at the original gravity, with progress saved across restarts and no exceptions in the player log.

### Stage 3 — All tools working (M)

The tools are the core of the game, and every later level depends on them. Do this before converting levels at scale.

- **Tool sandbox scene**: one level where every tool can be toggled, with a short course built to exercise each one (gap, ramp, steep hill, wind zone, magnetic block, breakable wall, high drop, jetpack pickups). This is where tools are tuned and tested, at the original gravity.
- **Check the 8 existing tools against the original code.** For each one (`Wheels`, `DoubleWheels`, `Spring`, `Magnet`, `Propellor`, `Parachute`, `Hammer`, `Jetpack`), read the original addon `.js` and note what it does (forces, timings, conditions, interactions with other tools), then fix gaps in the C# version. Remember the naming swap: original `DoubleWheels` = remastered `Wheels`, original `QuadWheels` = remastered `DoubleWheels`.
- **Catapult** (missing): port from the original code. It is needed by levels 19 and 35.
- **Jetpack starting count** per level (G6). The values are 0, 1, 2, 4, 25 or 99, read from `UIEditor.components`.
- **Tools placed in the level** (`Addon` in 8 scenes): a tool already attached at spawn or lying in the level to be picked up.
- **Tool counts** (two creatures sharing "DoubleWheels ×2" and similar): the HUD shows how many of each tool remain.
- Move tool tuning constants into serialised fields (G12) so they can be tuned in the inspector, and later per creature.

Exit: every tool works in the sandbox and in each ported level that offers it, with behaviour matching what the original code describes (not its exact numbers).

### Stage 4 — Level pipeline and creatures (M–L)

The tooling that turns an original scene into a remastered one. This is the core of the earlier plan's Phase 5a/5b, kept largely unchanged because it is the fastest route to many levels.

- **GUID-preserving data shims.** For each original script used in the 60 levels, add a fields-only C# `MonoBehaviour` that takes over the `.js` file's `.meta` (same GUID, same class and field names, taken from the pristine `.js`). Unity then loads the original component data into the shim, with no scene editing. Put them in a `Kubrik.Legacy` namespace and their own assembly, and delete that assembly once all levels are converted. Nested data classes need `[System.Serializable]`.
- **Level converter.** Extend `Remastered/UpdateLevel` into a batch tool that reads an original scene and writes a new remastered scene, never modifying the original. It maps spawn points and creature type, tool list and jetpack count, death zones, house, bonus tokens, camera zones, splines and platforms, rotators, pickups, wind, physics materials, world theme, world bounds and, as mechanics are added, everything else. It removes or replaces the missing-model visuals listed above.
- **Per-level report** from the converter: legacy components not converted, references still unresolved, and a status (ready / needs mechanic X / skip). Keep a combined table in `Docs` so the remaining work is always visible.
- **Creature variants** (48 of 60 levels need one): Rushton-Blue/Yellow, Fisheye, tvBunny-Blue/Yellow, Poyo, ShoeBox. Each is a prefab plus per-creature parameters read from the original `Juncore` values. The face animation (`Anibox`) is optional; a static face is fine for now.
- **Multi-creature play** (11 levels): switch the selected creature, one creature per house, finish when every creature is home.
- **Smoke test**: a play-mode test that loads every converted level, spawns creatures and runs a few seconds without exceptions. Cheap, and it catches broken conversions immediately.

Exit: the converter turns any of the 60 scenes into a remastered scene plus a report; creature variants and two-creature play work.

### Stage 5 — Levels in waves (L)

Order levels by what they still need. Each wave adds a few mechanics, converts its levels, and tunes them until they can be completed. Mechanics are ported from the original `.js`, with the same "close enough" rule as the tools. Level numbers are build order (doc 04).

| Wave | Needs | Levels | Running total |
|---|---|---|---|
| Already ported | — | 1–10 | 10 |
| **1** | Creature variants and multi-creature (converted as "ready", Stage 4); stompers (ported 2026-12-18) | 11, 12, 13, 15, 16, 17, 20, 21, 22, 25, 28, 30, 33, 37, 41, 43, 46, 50, 54, 56, 59 | 31 |
| **2** | Chase / Chase2 | 14, 27, 34, 39, 53 | 36 |
| **3** | Physics props (plane-locked rigidbodies, custom gravity, collision layers for `NoWorldCollision` and the like); rolling shell; switches, buttons, doors (including rigidbody `DoorRB`) and triggers; spiky roller; magnetic props; scales | 23, 24, 26, 31, 32, 36, 38, 40, 42, 44, 45, 47, 51, 52, 60 | 51 |
| **4** | One-offs: catapult levels, `RuntimeConnector`, `MountPoint`, `tipOver`, `Falltree`, `DominoControl`, `Floaty`; the caterpillar (`Caterpiller`, `CaterpillerControl`, `CaterpillerFood`; model recovered 2026-12-17) | 18, 19, 29, 35, 48, 49, 55, 57, 58 | 60 |

Notes:

- Mechanics that only affect presentation (`Interest` camera zones, `Anger`, `ReflectionManager`, `RollSound`, `AnimatedObject`, clouds, butterflies) do not block a level. Add them later.
- `Button.js` is used by 6 levels that the table cannot show yet (the script is missing from the repo, so it does not appear in the scene scan). The converter report will reveal them once the shim exists, and they move to wave 3.
- A wave-4 level whose one-off turns out to be expensive can be skipped and its mechanic replaced or cut later. Domino (55) and `RuntimeConnector` (18, 29) are the likeliest candidates.
- Level 6 is already ported, with `LevelObjectBreakable` standing in for its physics props.

Per-level acceptance:

- It loads with no exceptions and no missing references.
- It can be completed with the tools it offers, after tuning.
- Bonus tokens can be collected and are saved.
- Restart and pause leave no stale state.
- It is listed in `GameData`, the build list and the level menu.

Exit: every non-skipped level passes acceptance in the Windows build.

## Later (after the game is playable)

These are the earlier plan's Phases 2–4 and 6–7, kept for when the playable version exists. Details are in git history at `a6dc252`.

- **iOS**: Mac or cloud build service (D6); tilt with sensitivity, dead zone and orientation handling, plus a touch alternative (I2, I3, D7); safe areas and aspect ratios (V4); player settings (R4, R5); device tuning.
- **Front end**: World 2/3 maps, tutorial overlay (`Tutorial2` data via shims, S6), settings screen. (World select done 2026-12-17, see below; the trophy room stop on it is left out.)
- **Presentation**: interest zones, creature face animation, shadows, per-world fog and colours (V3), scenery animation, sounds and death reactions (G7).
- **Fidelity pass**, if wanted: compare against the Unity 5.6 copy level by level. (The 13 missing models were recovered on 2026-12-17, so the caterpillar levels are no longer skipped.)
- **Modernisation**: project restructure, assembly definitions, ScriptableObject catalogues instead of `Resources.Load`, static event clean-up (G10), Input System, hardened save format (P8), more tests.
- **Rendering and art**: URP (D4), shader rewrite, texture upscale, UI rebuild, audio mixer.
- **Release**: performance, QA, store requirements.

## Relative effort

| Stage | Size | Main driver |
|---|---|---|
| 1 Repo whole + Unity 6 | S–M | GUID remap script; upgrade errors |
| 2 Playable loop | S | Small, known bug list |
| 3 All tools | M | Reading 9 original tool scripts; catapult; sandbox tuning |
| 4 Pipeline + creatures | M–L | Shims for several dozen scripts (mechanical work); the converter; creature variants |
| 5 Levels | L | Wave 3's physics-prop system is the largest single item; per-level tuning throughout |

## Main risks

| Risk | Mitigation |
|---|---|
| Converted levels cannot be completed under the new physics | Expected. Tune per level, and adjust geometry where needed. The sandbox fixes tool feel first, so tuning per level is mostly positions and gaps |
| The Unity 6 jump stalls | Fall back to 2019.1 for Stages 2–4; none of them depends on the engine |
| GUID remap points a reference at the wrong sub-mesh | Remap only where ID tables match; hand-check the 9 mismatched models; the smoke test and a visual check of each level |
| The original code is unclear about a mechanic | Run that level in the Unity 5.6 copy (doc 03) for that one question |
| Shim field mismatches silently drop data | Spot-check shim values against the raw YAML for a few scenes |
| Physics props (wave 3) are harder than expected | Wave 3 levels are independent; ship waves 1–2 first and skip any wave-3 level that resists |
| The gravity decision is reopened after many levels are tuned to −9.08 | Where it is natural, express tool constants and level tweaks relative to gravity (for example a jump height rather than a raw spring force), so a later change costs a retune pass, not a rewrite. Decide at the end of wave 2, when about 35 levels give a fair sample |

## Next steps

1. Finish Stage 2: play the Windows build from the splash through level 10 by hand, and confirm progress survives a restart.
2. Finish Stage 3: play the tool test level and tune each tool by feel ([09](09-tools.md)). Check the catapult model's orientation.
3. Stage 5, wave 1: play the 21 ready levels and tune them. World 1's (since 2026-12-18), World 2's (since 2026-12-19) and World 3's (since 2026-12-20) are in `GameData` with map houses. Ed reported all World 1 and 2 wave-1 levels playable on 2026-12-20.

Done so far: baseline commit and tag `baseline-2019.1` (2026-11-10); the original runs in Unity 5.6 (2026-11-11), with the joint-drive fix (2026-11-15).

Stage 1 progress (2026-12-16), before the engine upgrade:

- Eight physics materials restored to `Assets/Original/Standard Assets/Physic Materials` with their original GUIDs. The Unity 4 files are binary, so their values were decoded and written as text assets. Unity 5+ has no anisotropic friction, so `Rubber`'s second friction direction is dropped. The project's default physics material is unchanged (the original used `Ice`, which would make every collider without a material frictionless).
- `fireworks.js`, `Button.js` and the two missing music tracks copied in with their `.meta` files.
- References to the 33 Maya models that have FBX files remapped with `tools/remap_maya_to_fbx.py` (194 scene and prefab files). Six FBX importers switched to Legacy animation because legacy `Animation` components play their clips. `level_missing_assets.py` now reports only the 13 models with no FBX, the butterfly per-wing clips, and prefab-source links that do not affect rendering.
- `level08.unity` renamed to `Level08.unity`; the build list now holds levels 1–10 in order.
- Removed the unused legacy Image Effects (`Standard Assets/Effects`, `Standard Assets/Editor`), `Assets/Original/Editor`, and eight unused packages (ads, analytics, collab, HLAPI, package-manager-ui, purchasing, timeline, XR legacy input helpers). Nothing referenced them.
- Opened in Unity 2019.1 in batch mode: imports and compiles with no errors. Committed as a checkpoint (`2b50e9a`).

Unity 6 upgrade (2026-12-16), to 6000.4.4f1 directly:

- The API updater renamed `velocity` → `linearVelocity`, `drag` → `linearDamping` and `PhysicMaterial` → `PhysicsMaterial` in `Koboto.cs` and `KobotoMonoRigidbody.cs`. Unity added its default packages (uGUI, test framework, IDE support and others).
- Deprecated calls replaced by hand: `SetVertexCount` → `positionCount` (`KSpline`), `EnumMaskPopup` → `EnumFlagsField` (two inspectors; `EGameState` values are powers of two in order, so masks are unchanged), `FindObject(s)OfType` → `FindFirstObjectByType` / `FindObjectsByType` (two editor scripts).
- Components whose classes no longer exist were stripped from the remastered scenes and all prefabs with `tools/strip_removed_components.py`: `GUILayer` on cameras (removed in 2019.3) and the legacy particle system (removed in 2018.3; 16 emitters, among them the boat wake in Level 10). These have rendered nothing since 2018.3, so nothing visible changed; the effects need rebuilding with the current particle system later. The original level scenes were left as they are.
- Physics settings carried over unchanged (gravity −15, 100 Hz). Input stays on the legacy Input Manager.
- **Level smoke test** added early (planned for Stage 4): `Assets/Remastered/Editor/Tests/LevelSmokeTests.cs` boots `Main`, loads each World 1 level through `AppController`, runs it for 4 seconds, and fails on any logged error or exception. Levels 1–10 all pass. Per level it also logs renderers without a mesh (0 in every level), `Animation` components with no clips (15–57 per level, empty legacy components left from the Unity 4 model import) and missing scripts (15–45 per level, the original `.js` components that Stage 4's shims will restore). Run it with `Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode -testFilter LevelSmokeTests -testResults <xml> -logFile <log>`. It creates a save file under `Application.persistentDataPath` if none exists.
- Rendering check: the smoke test can save a screenshot of each level (set `KUBRIK_SMOKE_SHOTS` to a folder and run without `-nographics`). All ten levels render with no missing shaders. Clouds in levels 4 and 5 show edge-on as thin slivers; the original `Cloud` script that faced them to the camera was never ported.
- Play-tested by Ed in the Unity 6 editor (2026-12-16): levels 1–10 mostly play correctly. Fixed along the way: bonus tokens showed as already collected in every level (G1, G2), Level 2's third token could not be collected, and there was no music because the mixer's Music group had been turned down to −44.3 dB in 2018 (G14).

Stage 2 progress (2026-12-16):

- Input: keyboard and gamepad work in player builds (I1).
- Progression: P1–P5 fixed. Finishing a world's last level saves; the next world's first level unlocks; resume picks the right world; world and level numbers count live entries only; after a world's last level the next world's map loads, and after the very last level the level list says the game is finished.
- Gameplay: G3, G8 and G9 fixed; G11's per-frame logging removed.
- Gravity (D9): `Assets/Remastered/Resources/Settings/PhysicsSettings.asset` sets gravity (−9.08) before the first scene loads; `DynamicsManager` is also −9.08 to match. In the editor and development builds, F2 opens a panel with a slider, buttons for the original (−9.08) and old remaster (−15) values, and (editor only) *Save as default*; `[` and `]` change gravity by 0.25 while playing. Not retuned yet.
- Level list: a *Levels (L)* button on the world map lists every live level by world, with completion and tokens collected. Development builds add *Play locked levels* and *Unlock all in save*.
- Windows build: *Koboto ▸ Build Windows (development/release)*, or `-executeMethod BuildWindows.BuildDevelopment` in batch mode, writes `Builds/Windows/Koboto.exe` (about 170 MB). Two command-line options help automated checks: `-skip-splash` skips the Play button, and `-play-level <world> <level>` opens a level once the map has loaded.
- Checked: the smoke test passes for levels 1–10 and now also asserts that gravity comes from the settings asset. The development build, started with `-play-level 1 N` for each of levels 1–10, loads each level, reaches the Play state and logs no exceptions in 15 seconds. That run found the Level 10 camera bug (see G9 in [06](06-known-issues.md)).
- World 1 map: houses for levels 7–10 added and the original level buttons hidden (G15). When a wave makes more World 1 levels live, run `MapHouseTool.AddHousesForLiveLevels` (see Stage 5 progress below); the map test fails until it is run.
- Ed played levels 1–10 at both −9.08 and −15: all still playable, so few levels relied on the higher gravity. Gravity stays at −9.08 and the retune is a polish pass rather than a blocker.
- Not checked yet: playing the build by hand from the splash (input, finishing levels, saving across restarts).

Stage 3 progress (2026-12-16), details in [09](09-tools.md):

- Compared the eight tools with the original code. Fixed: the hammer now swings by itself near breakables with a cooldown (it had stopped breaking anything one second after being attached, G16); the magnet pulls towards creatures and links two creatures by the original's rule; the spring shoves loose physics objects; the parachute stays closed near the ground; the propeller feels wind. Tool constants are inspector fields (G12).
- Catapult ported, on a new back mount. Its prefab and HUD button are built by `ToolSetupTool` (*Koboto ▸ Tools*).
- Levels have a starting jetpack count (G6) and optional per-tool limits shown on the HUD. Tab or clicking switches creatures on multi-creature levels (part of G5, brought forward from Stage 4).
- The `Addon` objects in 8 scenes are leftovers, not placed tools, so no support is needed.
- Tool test level: `Scenes/Test/ToolTest.unity`, built by the same tool from a copy of Level 6. Open it from the level list (*Tool test level*, debug only) or with `-play-tool-test`.
- Checked: the project compiles; the smoke tests (11) and the new tool tests (4) pass. They show every tool runs on two creatures without errors, the magnet links creatures, the catapult throws, and the hammer breaks walls. The development build opens levels 1–10 and the test level with no exceptions. Found along the way: creatures are on an unnamed layer that the sensors cannot see (G18).
- Not checked: how any tool feels. That needs playing the test level by hand.

World select screen (2026-12-17), from the Later list, brought forward at Ed's request:

- `Scenes/WorldSelect.unity` is the original `3-Ed/worldSelectScreen`, rebuilt by *Koboto ▸ World Select ▸ Set Up World Select Scene* (`WorldSelectSetupTool`, also `-executeMethod WorldSelectSetupTool.SetUp`). It copies the original scene, removes the original scripts, the unfinished trophy-room stop and the legacy snow particles, and adds `WorldSelect` (port of `WorldSelectScreen.js` and `WorldLoader.js`) and `CloudDrift` (port of `CloudSplashScreen.js`). It also widens the backdrop for 16:9 screens (the original was framed for 3:2). Re-running starts again from the original scene.
- Models: `world1.mb` and `world2.mb` had no FBX. They were exported from the pristine Maya files in the Unity 4 project folder with Maya 2018 (`mayapy`, FBX plugin) to `Assets/Original/Local Assets/Models/WorldSelect/world1_fbx.fbx` and `world2_fbx.fbx`. Their `.meta` files take over the Maya files' GUIDs and sub-asset IDs, so the original scene's references resolve unchanged. `world3_fbx.fbx` (the snow globe) already existed; the setup tool remaps its references. All three import as Legacy animation with unit conversion off (1 Maya cm = 1 unit, the scale the scene was laid out in).
- Flow: splash → world select → a world's map → levels. The map has a *< Worlds* button (and Escape) back to world select. Finishing a world's last level returns to world select, which shows the next world lighting up and its LOCKED sign going (`ProgressManager.TakePendingWorldUnlock`). Worlds that are not live in `GameData` (Snow, Jungle) always show locked. Left/right (arrow keys, A/D, on-screen arrows) move between worlds; Enter, Space or clicking the world in view plays its bounce and opens its map.
- Light intensities are doubled from the original's 0.45 to 0.9 (Unity 4 lit surfaces at twice the light intensity).
- Checked: `WorldSelectTests` (boots to world select, World 1 open and lit, worlds 2–3 locked and dark, choosing World 1 opens its map, back returns) plus the smoke, tool and progress tests: 17 of 17 pass. With `KUBRIK_SMOKE_SHOTS` set it saves a picture of each world. The development build boots through world select into a level with no exceptions.
- Not done: the snow globe's falling snow (legacy particles, removed in Unity 2018.3; would need a new particle system), the worlds' face animation (`Anibox`), and the trophy room.

Stage 4 progress (2026-12-17), level table in [10](10-level-conversion.md):

- **Shims.** `Docs/tools/gen_legacy_shims.py` generated a fields-only C# class for each of the 162 original `.js` scripts (`Assets/Original/Legacy`, namespace and assembly `Kubrik.Legacy`), with the fields of both the repo's edited copy and the pristine copy (the edited copies had commented out fields the scenes still hold, such as `SplineFollow.buttons`). Each shim's `.meta` took the `.js` file's GUID and the `.js.meta` got a new one; the `.js` files stay in place as text. `check_legacy_shims.py` compared 5,048 stored components in the 60 levels and the original prefabs with their shims: no field is dropped. Not shimmed: `Stomper 1.js` and `Stomper 2.js` (no level uses them; the names are not class names).
- **Creatures.** `EKobotoType` has every original creature (TreeGuy, Poyo, Rushton Blue/Yellow/Pink, Fisheye, tvBunny Blue/Yellow/Pink, ShoeBox); its values are stored in scenes, so only append to it. *Koboto ▸ Creatures ▸ Build Creature Variants* (`CreatureSetupTool`) copies the TreeGuy prefab and swaps in each original creature's model, materials and animation. The originals share TreeGuy's `Juncore` values except mass (Poyo and ShoeBox are twice as heavy) and ShoeBox's size (about twice TreeGuy's), which carry over. The face is static (no `Anibox`). The remaster had re-imported TreeGuy and the tool models at scale 0.1 but not the other creatures, so their FBX files now import at 0.1 too.
- **Multi-creature play.** Tab or clicking switched creatures already (Stage 3). A house now takes one creature, as `EndGate.occupied` did, so a two-creature level needs both houses.
- **Converter.** *Koboto ▸ Levels* (`LevelConverter`, batch `-executeMethod LevelConverter.ConvertFromCommandLine -levels all`) copies an original scene to `Scenes/World<w>/Level<slot>.unity` and converts the copy. It never touches the original scenes or the hand-ported levels 1–10, and adds each converted scene to the build list. It handles:
  - everything under a `Root` with `Level` at 0.1 scale; level objects that use the creature or tool models are scaled back up 10× to undo the re-import;
  - the remastered Game, LevelCam, IntroCam (path from the house to the start) and, in World 1, W1Lights (worlds 2–3 keep their lights at double intensity);
  - spawn points and creature types; tools, jetpack count, and per-tool limits on multi-creature levels;
  - houses: World 1 houses are replaced by the remastered house; the igloo and nut hut are kept as scenery around an invisible remastered house;
  - bonus tokens and jetpack pickups, replaced by their remastered prefabs;
  - death zones; camera offset, forbidden and block zones; rotators; spline platforms and their triggers; wind streams; `SinY` bobbing (new `LevelObjectBob`); stompers (new `LevelObjectStomper`, a port of `Stomper.js`: its kill zone is live only while the head comes down, as in the original; one-shot stompers, which a button fired, stomp once on their own);
  - world bounds from the level's colliders;
  - Unity 4 leftovers: instances of the missing `plant1` model are dropped, and mesh colliders on moving bodies are made convex.
- **Report.** Each conversion writes `Docs/level-conversion/LevelNN.txt`, and the combined table is [10](10-level-conversion.md): creatures, tools, status, the original components that still need a mechanic, presentation-only leftovers, and notes. Of levels 11–60, **21 are ready** (11, 12, 13, 15, 16, 17, 20, 21, 22, 25, 28, 30, 33, 37, 41, 43, 46, 50, 54, 56, 59) and 29 need mechanics, which match the waves below. The report also shows the `Button` levels the scene scan could not see (45, 51, 52, 57, 58, 60).
- **Playing them.** Converted levels are in the build but not yet in `GameData`, so they are not on the map. In the editor and development builds, the level list (*Levels (L)*) has a debug section, *Converted levels*, that plays any of them like the tool test level (nothing is saved).
- **Tests.** `ConvertedLevelTests` checks each converted scene's parts (Level, spawn points, tools, camera rig, world bounds, house, creature prefabs) and plays it from Main until after the intro plus 4 seconds, failing on any logged error, checking the creature types and that every running stomper's head moves. All 50 converted levels pass both checks (100 of 100 on 2026-12-18; with the existing smoke, tool, world select and progress tests the last full run was 117 of 117). With `KUBRIK_SMOKE_SHOTS` set it saves a picture during the intro and one in play. Screenshots looked right for the levels checked; Poyo (level 40) looks about twice TreeGuy's size, which needs checking against the original.
- Converter approximations to check when tuning:
  - platforms that moved once in the original now go back and forth;
  - wind that a button switched on is always on;
  - camera block zones' direction;
  - the intro path is a straight line from the house to the first spawn point, 40 m out from the play plane (the original's `CameraSettings.Distance`, 400 units) and raised so it looks down 11° at them, like the game camera;
  - world bounds are the colliders' box plus 10 m (30 m above);
  - the house in worlds 2 and 3 has the World 1 house's shape.
- Fixes after play-testing (2026-12-18):
  - creatures that spawned touching the intro path's end point (a cube with a box collider, there for picking in the editor) were levered onto their side; `IntroCam` now switches the path's colliders off;
  - `KobotoSensor.airBaseRotation` defaulted to an all-zero quaternion; it is now the identity;
  - Rushton Blue's model was 2.37 lower than Yellow's and Pink's (an offset on the original's `Anibox`), which sank its feet; `CreatureSetupTool` no longer copies it;
  - the intro path was 3.3 m from the play plane (a 10× misreading of levels 1–10) and is now 40 m;
  - creatures got stuck on their side after landing, especially with the spring and left or right held: one resting on its edge wasn't on the ground by the sensor, so held input kept its air tilt. `Koboto` now rights a creature to the contact normal when it touches walkable ground more than 20° off, and turns it upright when it is airborne against a wall; the spring stands to the ground normal while charging. `UprightTests` covers this (24 cases);
  - gravity raised to −15 (D9), set in `PhysicsSettings.asset`; `DynamicsManager` still says −9.08, but the asset overrides it at startup;
  - spline platforms started by a trigger (level 12's `spCube`) moved once and stopped: `LineAttachTrigger` froze the platform whenever the creature left, ignoring `freezeOnExit` (the original's `stopOnExit`). `PlatformTriggerTests` checks level 12's platform goes there and back;
  - spline platforms ran 10× too fast: the converter took the original `pathSpeed` (original units per second) over a length measured at 0.1 scale. It now scales the speed and measures the original's curve. The converted `KSpline` also takes the original's `pointsPerSection` and `tangentScale` (times 0.1, as the control points' z scale, which sets the tangents, was not shrunk), so a path that was straight lines stays straight; before, level 12's dipped about 2 m mid-trip. Levels 12, 14, 15, 16, 20, 27, 33, 36, 39, 42, 43, 46, 50, 52, 53 and 55 were reconverted (level 12's trip is now 9.25 s, was 0.92 s);
  - reconverting a level gave its scene a new GUID, and the build list kept the old one; every converted level's build-list GUID was corrected, and the converter now overwrites an existing scene file in place, so it keeps its GUID;
  - platforms from the original `platform.prefab` (levels 15, 43, 50, 54, 59) kept their cube under the spline, because objects in a prefab instance cannot be reparented: the spline took the cube for a control point and hid its renderer, and the cube followed a path through itself. The converter now unpacks such instances first; `ConvertedLevelTests` fails if a platform is under its own spline. These five were reconverted, which also gave 54 and 59 the speed fix they had missed;
  - spline platforms snapped back to the start of their line when play resumed after the map view or pause (`LevelObjectLineAttach` reset `t` on every return to Play); now only a new start or a restart does;
  - level 16's platform takes 82 s per trip (a 328 m line at 4 m/s, eased in): that is the original's data, and stays (Ed, 2026-12-18);
  - the game camera was much closer than the original's: 10 m out with a 60° field of view shows about 11.5 m of height, where the original (`GameplayParameters` camera settings, decoded from the binary prefab: Distance 400 units, FOV 30, Angle 7, Height 40) showed about 21 m from 40 m. `LevelCam`'s `GameCam` is now 40 m out at 30°, may pull out to 80 m (the original's 2× cap), with the speed pull-out scaled to match (1.6). This applies to every level, 1–10 included; the intro camera keeps its 60°;
  - the game camera then sat too high in level 16: it looked up 18° whenever the selected creature was near a ceiling (a remaster addition, now off through `GameCam.tiltUnderCeilings`), and aimed 4 m above the creature. It now aims 3 m below the creature (`aimYOffset` −3), so the creature sits above the screen centre with the floor below in view, as in Ed's grab of the original. Read literally, the original's code (`CameraManager.GameCam`) puts the focus `Height` below the centre, but its focus is the midpoint of both creatures unless they are far apart, and its camera lags behind them, so the grab is the better guide;
  - with more than one live creature the game camera now frames them all, as the original did: it aims at their middle and pulls back by 0.6 of their spread (up to the 80 m cap). When they are more than 45 m apart, or 17 m apart in height, it follows the selected creature alone, and goes back to framing them all when they are within 30 m and 16 m (the original's 450/170 and 300/160 units). The original also switched the selection to the faster creature at that point; the remaster keeps the player's selection. Picking a creature with Tab or a click no longer moves the camera while it frames them all;
  - level 14 (needs Chase) still freezes its creature in mid-air inside the `BadCloud/Monsta` trigger.
- Not done: creature face animation, tutorials (`Tutorial2`), and the creature a level starts with a tool attached (`SpawnPoint.startOffWith`, noted in the report). Presentation scripts (`Interest`, `LookAtPlayer`, clouds and others) are left in place but do nothing.

Stage 5 progress (2026-12-18):

- **World 1 wave-1 levels in `GameData`.** World 1 now lists slots 11–20 (`w1l11`–`w1l20`, scenes `World1/Level11`–`Level20`). 11, 12, 13, 15, 16, 17 and 20 are live; 14 (Chase), 18 and 19 (wave 4) are listed but not live, so switching them on later is one flag and their save IDs are already fixed. They are not tuned yet.
- **Map houses.** `MapHouseTool.AddHousesForLiveLevels` (menu *Koboto ▸ Map ▸ Add World 1 houses for live levels*, or batch `-executeMethod`) gives every live World 1 level a house named after its scene, at that level's original button, in `GameData` order; it replaces the old `AddHouses(n)`. Levels not live yet leave a gap on the path. The map test now checks the houses against the live levels by name and order.
- **Numbering.** The game numbers levels by live entries, so while 14 is not live the map shows original level 15 as "Level 14" and the level list as 1-14, and so on (20 shows as 17). Save IDs use the original slot, so this only affects the displayed number.
- **Saves from before.** A save made when fewer levels were live now unlocks the level after any passed one, and is no longer "game beaten" if the last live level isn't passed, so a player who had finished 1–10 can go on to 11. `ProgressTests` checks this; it now backs the real save up to a file, because entering play mode re-ran its set-up and had overwritten the save once.
- **Known flaky test.** Level 36 (`World2/Level16`) logs `Invalid AABB` during its intro (something's bounds become NaN); when it lands during the test's screenshot, `ConvertedLevelTests` fails on it. It was there before the righting and gravity changes. Not investigated yet.

Stage 5 progress (2026-12-19):

- **World 2 map.** `World2_Map` is built from the original `menuSnow.unity` by `WorldMapSetupTool` (menu *Koboto ▸ Map ▸ Build World 2 map*, or batch `-executeMethod WorldMapSetupTool.BuildWorld2Map`), the way `World1_Map` was made from `menu.unity`: the original scene with its scenery, its front-end camera switched off and its level buttons hidden, plus World 1's map controller (`WorldMap`, its cameras and canvases) and event system, and a house per live level at its original button. The two originals share a layout (the map turned 90°, the cameras in the same places), so the controller carries over unchanged apart from the camera start. Rebuilding overwrites the scene in place (same GUID); it follows `World1_Map` in the build list. The houses are World 1's model; the original snow map had its own button houses, which are hidden like World 1's.
- **World 2 in `GameData`.** The Snow world's placeholder rows (copies of World 1's) are replaced by slots 21–40 (`w2l1`–`w2l20`, scenes `World2/Level01`–`Level20`), and the world is live. Live: the wave-1 levels 21, 22, 25, 28, 30, 33 and 37 (`w2l1`, `w2l2`, `w2l5`, `w2l8`, `w2l10`, `w2l13`, `w2l17`); the rest wait for later waves. They are not tuned yet.
- **Unlocking.** World 2 opens when World 1's last live level is passed. A save that passed it before World 2 went live now gets World 2 and its first level unlocked on load, as the level unlocks already did.
- **Map camera.** The snow path is about 270 m long against World 1's 145 m, so the map camera now starts at the current level's house (framed as the first house is) instead of always at level 1. This applies to World 1's map too.
- **Penguins watch the creature.** The original `LookAtPlayer` (the background penguins, `W2Poyo1`, in level 21) is ported as `LookAtCreature`: it turns about its vertical axis to face the selected creature, aiming 6 m towards the camera from it as the original did (60 units), so the penguins half-face the viewer. The converter now maps it (unpacking the penguin prefab instances first) instead of listing it as presentation. Levels 21, 22, 26, 30 and 39 have penguins; all five are reconverted (in 22-39 the penguins are prefab copies, so the scenes alone do not show the script: the conversion reports do).
- **Prefab parts drawing the wrong mesh.** Many original prefabs built from a multi-part model had every part drawing one of the model's meshes: the snow tree (level 22) was seven identical branch slabs, the stomper (levels 31, 56) three head blocks. In the original project the parts were connected to the model and took their meshes from it; the values stored in the prefabs were stale, and with the connection gone they show. `MeshReferenceAudit` (Koboto > Tools > Audit Prefab Mesh References, or `-executeMethod MeshReferenceAudit.RunFromCommandLine -out <file>`) lists every prefab part named after a node of its model that draws a different mesh of that model, with the node's mesh (repeated names are told apart by their parents' names), skipping hidden collision stand-ins. Its 121 findings in 26 prefabs were applied as one-line edits (the snow tree and stomper by hand first, from their collider meshes and level 25's scene copy of the stomper). In use: double and quad wheels (the original components and the remaster's `DoubleWheels` and `WheelsOld` attachments), the propeller base, the World 2 and 3 houses and map buttons, the ramp bird props, the scales (level 32), the switches, World 1's plants, background trees, grass and tutorial sign, and the butterflies. The audit now finds none.
- **Corners prefer the floor.** A creature on wheels driven into the snow tree's trunk could stick there, tipped about 40 degrees: the ground sensor and the wheel probes took the sloping trunk for ground and turned it onto the trunk until the sensors lost the branch, then the righting turned it back to the branch, over and over. Now, while it touches walkable ground and a wall at once, it rights itself to the floor whenever its tools aim it at something steeper than walkable or it is 20 degrees or more off the floor (`Koboto.RightIfToppled`). `CornerTests` drives wheels and double wheels into the tool test level's back wall, and double wheels into the level 22 trunk from every branch (from 4 m, from the far end, and dropped tilted at the trunk); the old code stuck on one of those 18 runs.
- **Connectors: rebuilt in place, twice the points.** Connectors are the curved ground between two platforms; converted levels keep the original's data (`Kubrik.Legacy.Connector`) and its baked mesh. `Connectors > UpdateSelectedConnectors` looked only for the remaster's `Connector`, so it failed on every converted level (it also took the right end for a left one, pointed at a material path from before the move into `Assets/Original`, and rebuilt at the scene root). It now takes connectors or the platforms they join (or anything above them) and rebuilds each in place, same object, materials and collider, for both kinds; Update All works the same way. Before any change, a rebuild from the ends matched the original's saved shapes to within 0.0004 units of ~200. The remaster then doubled every connector's points (mostly 6 to 12) for smoother slopes: the converter does it as its last step (`UpdateConnectors.PointsMultiplier`), the converted levels were done once (`-executeMethod UpdateConnectors.DoublePointsInConvertedLevelsFromCommandLine`), and `Connectors > Double Points In Open Scenes` does it for a scene edited by hand (again doubles again). The builder's loop stepped `t` by adding 1/(n-1) in floats, which stops a point short at 12 and left a vertex of each row at the origin; it now counts points. Connectors whose ends are lost or are not platforms (27) are rebuilt from their own mesh: the row ends are the edges and the curve's end tangents are fitted to its inner points, which gives exactly what a rebuild from the ends does. Ten more such connectors (World 2 levels 7, 16, 19; World 3 level 5) were empty in the original, so there is nothing to build from, and stay so. `ConnectorRebuildTests` checks every converted level: each saved mesh is four sound rows of its point count, matches a rebuild (nothing it joins has moved since), and a rebuild from the mesh matches one from the ends.
- **Shadows and fireworks in every level.** The hand-ported World 1 levels brought in a shadow-casting sun (the `W1Lights` rig) and, in level 1 only, the win fireworks (`Fireworks.prefab`, `LevelObjectFireworks`). Every level now has both: fireworks under each house (11 levels have two), placed from the house as in level 1, and in worlds 2 and 3 the level's brightest directional light casts soft shadows with the rig sun's settings, keeping each world's own lighting. World 1 levels 3 and 5 lacked the rig and now have it. The converter does both for new conversions; the saved levels were brought up to date in place (`-executeMethod LevelConverter.AddShadowsAndFireworksFromCommandLine`, which skips a level that already has them), so hand edits such as level 28's are kept. World 3's ground and dirt, the Poyos, tokens and other parts use the original's `DiffuseAmb` shader, which was fixed-function (lit per vertex, Unity's own conversion of it is vertex-lit) and so could not be shadowed; it is rewritten to light exactly as Unity's conversion did, in the forward base pass where the main light's shadows fall on it, with `VertexLightGlobals` handing it the other lights. With shadows off it draws what the original did, pixel for pixel, in five sample levels (level 22: a strip of two overlapping cliff faces swaps which is in front). It also casts shadows now. `LevelPresentationTests` checks every level.
- **World 2's look and the edge shader.** World 2's lighting was tuned by hand in level 22: a darker, cooler ambient, a white sun at 1.75 and a deeper blue fill light, with the snow, edge and solid colours in their materials. `-executeMethod LevelConverter.ApplyWorld2LookFromCommandLine` copies level 22's look to the other World 2 levels (it never changes level 22, and running it again is harmless), and the converter gives new World 2 conversions the same look (`LevelConverter.World2Tuned`, which `LevelPresentationTests` checks against every World 2 level). The `ForegroundThing` shader (the hand-built land's edge and solid pieces in levels 10, 22, 25, 27 and 37) was see-through in the original: it blended with the base texture's alpha, and `W2Edge.png` imports with *Alpha from Grayscale*, so the land was 65-96% opaque, and its Transparent queue tag sat where Unity ignores it. It is now opaque and unlit, base texture x detail texture x tint, with the detail placed by object-space position as the original's `TexGen ObjectLinear` did (Unity dropped TexGen, so the detail had shown as one flat colour).
- **Water levels: sky, water and reflections.** Levels 10 and 33 use the `World1BackgroundSea` backdrop. Its sky card's `SceneryBG` shader had its own linear fog range (300000 to 400000, so no fog); Unity now ignores a shader's own range and used the scene's (0 to 300, grey), so the sky was solid fog grey. It is rewritten to apply the material's range. The `Water` shader's Transparent queue tag was inside its pass, where Unity ignores it, so the water drew among the solid objects; it now draws after them. The original's `ReflectionManager` copies (level 33's train cars, level 10's balloon) and the reflections `Juncore` made for creatures had no material: nothing in Unity 4, magenta now. They are replaced by `WaterReflection` on the water plane, which draws the listed objects and the creatures mirrored below the surface with their own materials, through the water; the converter moves the copies' objects onto it and deletes the copies. Unity 4 also drew nothing for other renderers without a material (spline path lines such as level 33's train track, some connector sides in levels 27, 36 and 39), so the converter switches those off. `-executeMethod LevelConverter.FixReflectionsAndMateriallessFromCommandLine` did both in place. `WaterReflectionTests` checks the reflections draw; `LevelPresentationTests` checks no level has an enabled renderer without a material.
- **World 2 map: slopes and houses.** The original maps joined their floor pieces with `RuntimeConnector` slopes built when the map loaded; the remaster kept only their data, so World 2's six slopes were missing and its houses, placed at the original level buttons, floated where the slopes should be. `MapHouseTool.BuildConnectorsFromCommandLine -world 2` (menu *Koboto > Map > Build World 2 map connectors*) builds each as a `Connector` in place. *Rest World N houses on platforms* (`MapHouseTool.RestHousesFromCommandLine -world N [-dryRun]`) stands each house on the floor or slope under it, sunk 0.15 into it and resting on the lowest point under it on a slope, as Ed placed World 1's houses by hand (a dry run on World 1 agrees with his placement within 0.2 and moves none along the path). World 1's map still has four unbuilt `RuntimeConnector`s.
- **World 2 map houses are igloos.** As the original level button showed in World 2: `World2_menu_house.prefab` is a variant of `World1_menu_house` with the cottage switched off and the original igloo inside the `world1_house` wrapper (the select animation drives that object by name), at the original button's size. *Koboto > Map > Make World 2 houses igloos* (`MapHouseTool.MakeWorld2HousesIgloos`) swaps the map's houses and rests them; new World 2 houses are made from the variant. The igloo looked pink everywhere, the World 2 level-end igloos too: `igloo.tif` was imported as a normal map, which Unity now stores with swizzled channels (red reads as 1); it is now a default texture.
- **World 3 map and levels.** `World3_Map` is built from the original `menuMachine.unity` by *Koboto > Map > Build World 3 map* (`WorldMapSetupTool.BuildWorld3Map`), the same way as World 2's, and then finished in the same run: its slopes built (the machine map has none; its path is seven tree-top platforms, like World 1's), its houses made nut huts, the original button's World 3 model (`World3_menu_house.prefab`; `MapHouseTool` now keeps each world's own house in one table), and rested on the platforms. The hut stands on its shadow plane, so it sits 0.02 above the floor rather than 0.15 into it, or the shadow would be hidden. The resting tool takes any piece named "...floor..." (World 3's platform tops are `butterflyFloor`). GameData: the Jungle world's placeholder rows become slots 41–60 (`w3l1`–`w3l20`, `World3/Level01`–`Level20`) and the world is live; live are the wave-1 levels 41, 43, 46, 50, 54, 56 and 59 (`w3l1`, `w3l3`, `w3l6`, `w3l10`, `w3l14`, `w3l16`, `w3l19`). World 3 opens when World 2's last live level is passed. The map's swipe camera made its list of house targets in its own `Start`, which on the World 3 map ran after `WorldMap.Start` had added the houses (a null list); the list is now made with the camera. Tests: the house test covers all three maps, `WorldMapLoads` loads Worlds 2 and 3 through `AppController`, and the world select test checks no world opens before the one before it.
- **World 3 look: sky colour, plants that overlap, butterflies** (Ed, 2026-12-20). *Sky:* World 3's levels have no skybox, so the rig's cameras cleared to the rig's dark blue; they now clear to RGB 194, 201, 132. The colour is set in one place, World 3's `levelBackground` in GameData (alpha 0 in the other worlds: the rig's colour stays), and `Level` applies it to the level's cameras when it loads, taking the world from the scene's folder. (It was first saved on each level's cameras; `World3PresentationFromCommandLine` now removes those copies.) *Overlapping plants:* the bamboo, leaf and background-tree shaders (`SceneryW3`, `SceneryW3+1`, `w3_4`) were one fixed-function pass that blended and also wrote depth over the whole quad, so a plant drawn first hid what showed through its clear areas behind it (Unity now orders transparent objects differently from Unity 4; the original's `+1` copy of the shader, drawn one step later, was a workaround). They now draw the solid part (alpha 0.5 and over) with depth and then the see-through part without (`SceneryW3Common.cginc`); fog is the scene's, as Unity applied it to the originals. World 1's background tree (`w1_bgtree2`) uses `w3_4` too. *Butterflies:* the original `butterfly.js` started a butterfly's animation after a random wait of up to 3 s, and each part (body, each wing) played its own clip, made per node from the Maya file and lost with it. The FBX has one take holding every node's curves; the converter splits it into `Animation/Butterfly/butterfly_<part>.anim` (the body without the take's 0.01 unit-scale curve) and gives each part its clip, and the new `Butterfly` component starts them together after the wait, looping. `-executeMethod LevelConverter.World3PresentationFromCommandLine` brought the 20 saved World 3 levels' butterflies up to date (54); the converter does them for new conversions. `ConvertedLevelLoadsAndRuns` now checks every butterfly wing turns while the level runs.
- **Sound: one music track, effects on the SFX bus, stompers heard where they are** (Ed, 2026-12-20). *Music:* the original chose each level's music by placing one of its music prefabs (in-game tracks 1-3, snow, panic; each world rotates through them) in the level, playing on load. The converted levels kept those, and `MusicPlayer` also played the world's track, so most levels played two at once. `AudioSetupTool` gives each level the original's choice as `Level.musicTrack` (new `MusicTrack.Snow` and `Panic`; `World1-3` are the in-game tracks) and removes the prefab; the six World 1 levels without one keep World1. `MusicPlayer` also no longer leaves a track playing when a request arrives mid-fade, and a track faded back in carries on from where it paused. *Routing:* every AudioSource plays through the mixer's Music group if its clip is a music file, else SFX, in prefabs and every scene in the build; the spring's runtime source has `bounceOutput`. Four unused original prefabs with missing scripts (`Rushton-Pink`, `Level`, `platform`, `ScalesSound`) can't be saved; their copies in scenes are routed. *Positional sounds:* the camera keeps 10-20 from the creatures, so the stomper's log rolloff to 10 left it at 10% (as loud as the creatures) everywhere in the level, and the spike block's custom curve was flat to about 400. Both are now linear: full within 15 (on screen), no doppler; the stomper at Ed's volumes by ear, 1 / 1 / 0.45 (the original's), silent from 65; the spike block 0.1, silent from 45. `-executeMethod AudioSetupTool.SetupFromCommandLine` (menu Koboto/Audio) did all of it; the converter does the music and routing for new conversions; `AudioSetupTool.CheckFromCommandLine` lists anything unrouted. `ConvertedLevelLoadsAndRuns` checks one music track plays.
- **House tool.** `MapHouseTool` now takes a world (*Add World 2 houses for live levels*, batch `MapHouseTool.AddWorld2HousesForLiveLevels`), and finds the original buttons by their `LevelSelectButton` component. The map test checks both worlds' houses, and a new test loads World 2's map through `AppController`.
