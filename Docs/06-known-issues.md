# 06 — Known issues

Found by reading code, scene data, the 2019.1 editor log and the Unity 4 project folder. Items marked **(log)** are confirmed by the editor log; the rest are from code reading and have **not been reproduced at runtime**. Line numbers are for `3e109e3`; no code has changed since. Paths are under `Assets/Remastered/Scripts/` unless they start with another folder.

Severity: **A** blocks a playable device build or loses progress; **B** wrong behaviour a player would notice; **C** latent, cosmetic or hygiene.

## Repository and configuration

| # | Sev | Issue |
|---|---|---|
| R1 | — | **Resolved 2026-11-10.** The branch was one commit behind `master`; it has been fast-forwarded to `3e109e3`. |
| R2 | A | **Resolved 2026-12-16:** levels 8–10 added to the build list. Build settings list only `Splash`, `Main`, `World1_Map`, `Level01–05`, `Level07`, `Level06`. `level08`, `Level09`, `Level10` are missing, but `GameData.asset` marks them live and `AppController.LoadLevel` loads by path, which only works for scenes in the build list. Expected result: finishing level 7 and pressing "next" fails to load. |
| R3 | B | **Resolved 2026-12-16:** renamed to `Level08.unity`. `Scenes/World1/level08.unity` is lower-case; `GameData` refers to `World1/Level08`. Harmless on Windows, a risk on case-sensitive file systems and in path lookups. |
| R4 | B | Player settings are placeholders: company `DefaultCompany`, bundle id `com.Company.ProductName`, minimum iOS 7.0, scripting backend unset, legacy .NET 3.5 runtime. |
| R5 | B | All four autorotation orientations are enabled. Tilt control reads one gravity axis and assumes a fixed landscape orientation. |
| R6 | C | `.gitignore` **resolved** — added and committed 2026-11-10 in the `baseline-2019.1` commit. Still open: no Git LFS for binaries. |
| R7 | C | **Resolved 2026-12-16:** the unused packages were removed. Seven obsolete packages in `manifest.json` (ads, analytics, purchasing, collab, UNet HLAPI, package-manager-ui, XR legacy input). |
| R8 | C | `GameData.asset` has placeholder "Snow" and "Jungle" worlds (not live) whose levels reuse World 1 UIDs (`w1l1`…) and scene paths. |

## Input

| # | Sev | Issue |
|---|---|---|
| I1 | A | **Fixed 2026-12-16:** keyboard (A/D or arrows, Shift for full tilt) and a gamepad left stick now work on every non-mobile platform; tilt stays on for phones and the editor. Was: `PlayerInput/InputManager.cs:51–54` enables the keyboard and tilt modules only inside `#if UNITY_EDITOR`. In a player build every module stays disabled, so the creature cannot be controlled. |
| I2 | B | `InputModuleTilt` returns raw `Input.gyro.gravity.x`: no sensitivity, dead zone, clamp, smoothing or calibration, and no handling of which landscape orientation the device is in. The original exposed `TiltSensitivityMultiplier`, `TiltClampValue` and a user sensitivity slider. (The `master` commit is titled "tilt changes" but refers to the creature's visual tilt; the input module is unchanged.) |
| I3 | C | **Fixed for desktop and web 2026-12-21:** touch players hold the left or right half of the screen (`HoldControls` or `MagnetControls`), or use a thumb slider (`TouchSlider`). Magnets are the default since 2026-12-22, and the settings screen chooses the style (phone apps also offer tilt there). Was: `InputModuleSwipe` is an empty class. There is no touch fallback for players who cannot or do not want to tilt, and none for simulator testing. |
| I4 | C | Input uses the legacy `UnityEngine.Input` API throughout (`gyro`, `GetKey`, `GetMouseButtonUp`). |

## Progression and scene flow

| # | Sev | Issue |
|---|---|---|
| P1 | A | **Fixed 2026-12-16:** the next level is unlocked only if there is one, so finishing a world's last level saves. Was: `App/ProgressManager.cs:156` — `MarkCurrentLevelComplete` always reads `gameProgress[world][currentLevelIndex + 1]`. On the last level of a world this is out of range and throws before `SaveToFile()`, so completing the final level is never saved. |
| P2 | B | **Fixed 2026-12-16:** the first level (`[0]`) of the next world is unlocked. Was: `ProgressManager.cs:149` — on finishing a world it unlocks index `[1]` (the second level) of the next world instead of `[0]`. |
| P3 | B | **Fixed 2026-12-16:** indexes `worldsUnlocked` by world, and a save written with fewer live worlds is padded on load. Was: `ProgressManager.cs:264` — `SetCurrentLevelToLastUnlocked` indexes `worldsUnlocked` with `currentLevelIndex + 1` where `currentWorldIndex + 1` is meant; with more than one live world the resume position is wrong. |
| P4 | B | **Fixed 2026-12-16:** `GetScenePath` and `WorldExists` use the live-only lists; each `LevelProgress` keeps its scene path. Was: `ProgressManager.cs:222, 233` — `GetScenePath`/`WorldExists` index `gameData.worldData` directly, while `gameProgress` is built only from entries flagged `live`. The two disagree as soon as a non-live world or level precedes a live one. |
| P5 | B | **Fixed 2026-12-16:** crossing into a new world loads that world's map (World 1's map stands in until the others exist); after the last level the map opens the level list with a "finished every level" message. Was: `App/AppController.cs:74–82` — when "next level" crosses into a new world the branch is an empty comment (`// Load world select`); nothing loads and the game stays in `LoadNextLevel`. At the end of the last world `AdvanceToNextLevel` does not change anything, so the last level reloads. There is no game-complete flow. |
| P6 | B | `AppController.LoadWorldMap` builds the path `World{n}_Map`; only `World1_Map` exists. There is no world-select screen. |
| P7 | C | `AppController.cs:65` compares a `Scene` struct with `null` (always false; compiler warning CS0472). `ShowLoadingScreen`/`HideLoadingScreen` are empty, so scene changes have no cover. |
| P8 | C | Save file is rewritten on every token and completion with full `Debug.Log` dumps of its contents; no versioning or corruption handling beyond the file name `kSave_v1_0.json`. |

## Gameplay

| # | Sev | Issue |
|---|---|---|
| G1 | B | **Fixed 2026-12-16:** tokens now read the current level's record. Symptom seen in play-testing: tokens showed as already collected (the faded look) in every level, because the save file had level 1's first two tokens collected. `Level/LevelObjectBonusToken.cs:50` passes `CurrentWorldNumber` as both world and level when loading collected state, so every level in world 1 reads level 1's tokens. Saving uses the right numbers. |
| G2 | B | **Fixed 2026-12-16:** each token's index is assigned at level start by position (left to right, then bottom to top, then name), and the per-level arrays grow to fit, so any number of tokens works and nothing is numbered by hand. Hand-set indices in scenes are ignored. Level 2's third token had never been converted (it had only the old `BonusToken.js`, so it showed but could not be collected); it now has the remastered component too, so Level 2 has three tokens as the original did. Bonus tokens are hard-wired to three per level (`bool[3]`), and each token's `index` must be set by hand in the scene. Original levels have varying token counts. |
| G3 | B | **Fixed 2026-12-16:** `RemoveAttachmentOfType` now calls `OnRemoveFromKoboto` before destroying the tool. Was: `Koboto/Koboto.cs:237–246` — `RemoveAttachmentOfType` (the path used when the player toggles a tool off) destroys the tool without calling `OnRemoveFromKoboto`. `AttachmentParachute` relies on that call to reset the centre of mass, so removing an open parachute leaves the creature's centre of mass shifted 3 units up. |
| G4 | B | Only `TreeGuy` exists as a remastered creature; `UpgradeLevel` assigns it to every spawn. Level 9 originally used `Rushton-Blue`. |
| G5 | B | **Partly fixed 2026-12-16:** Tab or clicking a creature now switches the selected creature ([09](09-tools.md#several-creatures)). Still open: `LevelObjectHome.isOccupied` is never set to true, so two creatures can enter one house. Was: `Level.SelectKoboto` only ever selected the first creature and nothing let the player switch. |
| G6 | B | **Fixed 2026-12-16:** `Level.startingJetpacks` sets each creature's starting count. The values for each original level (0, 1, 2, 4, 25 or 99) are filled in by the Stage 4 converter. Was: the jetpack started every level with 0 charges. |
| G7 | B | `KobotoDeath.Lost` (left the world bounds) and `Squashed` have no reaction in `Koboto.Kill` — the creature is marked dead with no animation. Creature sounds, deaths included, were restored 2026-12-22. |
| G8 | C | **Fixed 2026-12-16:** logs a warning and returns if no jetpack is attached. Was: `Koboto.cs:198` — `JetpackButtonPressed` dereferences the jetpack without a null check. |
| G9 | C | **Fixed 2026-12-16:** both cases log which level and what is missing, then stop instead of throwing. `FindTaggedInScene` also now picks the tagged object that has the wanted component, preferring the level's own scene: Level 10's camera has a child, `BlurForeground`, with the same `K_GAMECAM` tag, and in a Windows build `FindWithTag` returned it, which broke every camera in that level. The editor happened to return the right object. Was: `Level.cs:79` logs "No object with tag" and then dereferences the null object; `Level.cs:108` throws if the level has no `LevelZoneWorld`. A newly converted level fails with a null reference rather than a clear message. |
| G10 | C | `Game/KobotoMono.cs` subscribes `SetGameState` to a static event in `OnEnable` and never unsubscribes it, so destroyed objects stay referenced across scene loads. `GameEvents`, `Koboto.Events` and `UIEvents` are static and never cleared, which will also misbehave if domain reload on play is disabled. |
| G11 | C | **Fixed 2026-12-16:** the 15 per-frame and per-trigger calls are removed (zones, wind, magnet, wheel spin, ground alignment, trigger enter/exit, jetpack pickup, connector debugging). A smoke-test log fell from about 37 MB to 0.2 MB. Event-level logs (state changes, tools added) remain. Was: 68 `Debug.Log` calls, several in per-physics-step paths (`LevelZone.AffectKobotoSenses`, `LevelZoneWind`, `AttachmentMagnet`, trigger enter/exit, the wheel-spin loop, the ground-alignment code). Costly and noisy on device. |
| G13 | B | Physics is not the original's. Gravity is −15 where the scaled original is −9.08; the timestep is 100 Hz where the original ran 25 Hz; the original's default `Ice` physics material is absent. Falls are about 29% quicker than in the original. May be deliberate — needs a decision before tuning (doc 03). |
| G12 | C | **Fixed 2026-12-16:** tool constants are serialised fields on the tool prefabs, and the alignment distances are in `KobotoParameters` ([09](09-tools.md#tuning-in-the-inspector-g12)). Was: constants inside methods (magnet 400/10/12, jetpack 350 thrust / 0.9 s, alignment distances). |
| G16 | B | **Fixed 2026-12-16.** The hammer only broke things in the first second after being attached: `breakTimer` was never reset, so after that `IBreakerActive` stayed false. It now swings by itself near breakables, with a cooldown ([09](09-tools.md)). |
| G18 | B | Layer 8 has no name, but the creatures and 30 objects in Level 1 (floor and tree clones) are on it. `KobotoSensor` builds its mask from `"Default", "Koboto"`, so the sensors see only `Default`: never other creatures (a creature cannot stand on another as ground), nor Level 1's layer-8 objects. The magnet, hammer and catapult work around this with their own raycasts. To settle in Stage 4: name the layers (the original used 8 for level geometry and 9 for creatures) and move objects to match. |
| G17 | C | **Fixed 2026-12-16.** `Koboto.GetAttachmentTargetTransform` set its fallback to `null` when a creature had no mount point for a tool (`TryGetValue` overwrites the out parameter), so the tool was parented to the scene root. It now falls back to the creature. |
| G14 | B | **Fixed 2026-12-16.** No music, only sound effects. The `Music` group in `Audio/AudioMix.mixer` had been turned down to −44.3 dB (effectively silent) in a 2018 commit ("more jetpack"), apparently while working on the jetpack; it is back at 0 dB. Also, `MusicPlayer`'s fade worked out its step once from `Time.deltaTime`, so a zero first frame would have left a track silent; it now advances on unscaled time each frame. Found in play-testing after the Unity 6 upgrade, but not caused by it. |
| G15 | B | **Fixed 2026-12-16.** On the World 1 map only levels 1–6 had remastered houses (`World1_menu_house`, which carry `LevelSelector`). Levels 7–20 were still the original `LevelSelectButton` objects (`l6`–`l20`; the original numbered from 0): always visible, not clickable, and not tied to progress. Houses for levels 7–10 were added at the original buttons' places with *Koboto ▸ Map ▸ Add World 1 houses up to 10* (`Editor/Scripts/MapHouseTool.cs`), and all 15 original buttons are now inactive. A test (`World1MapHasAHouseForEveryLiveLevel`) checks that the map has one house per live level, in order, and no visible original buttons. Found by Ed in play-testing. |

## Scenes and content

| # | Sev | Issue |
|---|---|---|
| S1 | B **(log)** | Every remastered level, the world map and the splash scene carry original `.js` components as missing scripts (`SimManager`, `UIManager`, `UIEditor`, `GenericFunctions`, `Tutorial2`, `CameraManager`, `SpawnPoint`, `Connector`, `CurvedSurface`, `platform`, `SplineFollow`, …). They do nothing, but they produce warnings, and Unity 6 flags prefab instances with missing scripts more aggressively. They also still hold the original level data, so they should be converted, not blindly deleted (see doc 07). |
| S2 | A | **Resolved 2026-12-17:** the 33 models with FBX files were remapped on 2026-12-16, and the 13 with none were exported from their original Maya files with Maya 2018, keeping the Maya files' GUIDs and sub-asset IDs (doc 07, "Missing models"). **Maya model files are missing from the repo.** The original imported `.mb` files directly; they were never committed, and the FBX conversions have different GUIDs. About 2,050 mesh and 640 animation references are unresolved across the original `Levels` and `3-Ed` scene folders (145 scenes, which include all 60 levels). All 60 original level scenes are affected, plus `Level01–05`, `Level09`, `Level10`, `EasyJet` and `house.prefab` in the remaster — those objects render nothing or do not animate (token spin, house animation, butterflies), and any mesh collider built on one of these meshes has no collision shape. The broken prefab instance noted earlier (GUID `5ac905b7…`) is one of these: `plant1.mb`. 33 of the 46 models needed can be fixed by remapping to FBX files already in the repo; 13 have no FBX and must be extracted from the Unity 4 folder (docs 05, 08). |
| S7 | B | **Resolved 2026-12-16:** restored as text assets with the original GUIDs (doc 07, Stage 1 progress). Eight physics materials are missing (`Ice` is referenced by 79 files, `Metal` 24, `Rubber` 17, `SpikyRoll` 17, `sticky` 15, `Wood`, `Roll 1`, `Bouncy`). Colliders that used them fall back to default friction and bounce. Recoverable from the Unity 4 folder. |
| S8 | C | **Partly resolved 2026-12-16:** `fireworks.js` and `Button.js` are back in the repo. Two original scripts are absent from the repo, so their scene data cannot be read through shims until they are added: `fireworks.js` (on the house prefab, 59 levels) and `Button.js` (6 levels). Also missing: `Resources/GameplayParameters.prefab` and the two `kubrikGUISkin` assets. Sixteen HUD PNGs in `Resources` have different GUIDs in the repo than in the original, so original references to them do not resolve. All are in the Unity 4 folder. |
| S9 | C | `Assets/Original/Scenes/Levels/World1/World01_Level03.unity` and `3-Ed/reflectionTest.unity` were edited in place during early remaster work and are no longer faithful copies of the originals. |
| S3 | B | `TreeGuy.prefab` (remastered) still has the original `Anibox` and `MaterialSwitcher` components as missing scripts; `Anibox` drove the sprite-sheet face animation (blinking) and `MaterialSwitcher` swapped face textures, so the creature's face is static. |
| S4 | B | `Remastered/Plugins/Editor/UpgradeLevel.cs` searches for C# `SpawnPoint` and `Connector`. Original scenes use the `.js` versions under different GUIDs, which do not load in 2018.2+, so the tool no longer finds spawn points or connectors in an unconverted original scene. |
| S5 | C | Level 10 contains Boat and Windmill prefabs whose behaviour scripts are dead; needs a play-through to see what is actually missing. |
| S6 | B | Tutorial content (text and five images, configured per level in `Tutorial2` components) is not shown anywhere. By a rough count of the scene data, tutorial steps are configured well beyond the first levels (about 6 in World 1 level 1, 3–5 in levels 2, 3, 5, 7 and 9, and some in World 3), so without them new tools are introduced with no explanation. |

## Rendering and UI

| # | Sev | Issue |
|---|---|---|
| V1 | B **(log)** | **Fixed 2026-12-24:** `_Color` was declared as a texture and used as a colour too; it is a colour now. Was: Shader `MetalRef` fails to compile (`tex2D` called with a bad argument type). Materials using it render with the error shader. |
| V2 | B **(log)** | Fixed-function `TexGen` and texture-matrix warnings in `DiffuseAmbTransRef`, `DiffuseAmbTransRef2`, `ForegroundThing`, `trophyGlass`, `MetalRef`, `FX/Projector MultiplyFade`: reflection and projector-shadow effects silently do nothing. |
| V3 | B | No shadows under creatures (blob/projector shadow scripts are dead), no per-world fog/background/ground colours (the globals the scenery shaders read are never set by remastered code). |
| V4 | B | HUD canvas reference is 2208×1242 with width matching and no safe-area handling; buttons at screen edges will collide with the notch / Dynamic Island and home indicator on current phones. |
| V5 | C | HUD and menu sprites are 64–142 px sources; blurry on Retina displays. |
| V6 | C | Level cards show "Level N"; `displayName` is empty for all worlds and levels. |

## What could not be checked

- Actual play behaviour of levels 1–10 (physics feel, whether each is completable, camera framing). Needs a play-test pass in the editor.
- Whether the current HEAD compiles — the editor log predates the fast-forward. The six changed scripts are small edits and look self-consistent.
- Behaviour of the shipped game in its own engine. Unity 4.2 cannot be activated; the reference is the Unity 5.6 copy, which uses a newer physics engine (doc 03).
- How the missing meshes look in practice: which objects are invisible in the ten ported levels.
- Device behaviour of any kind; there is no iOS build environment on this machine.
- Per-creature handling differences in the original prefabs.
