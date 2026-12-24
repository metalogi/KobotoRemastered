using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using L = Kubrik.Legacy;

// Turns an original level scene into a remastered one (Stage 4, doc 07).
//
// The original scene is copied to Scenes/World<w>/Level<slot>.unity and converted in the copy; the
// original is never changed. The original .js components load into the Kubrik.Legacy shims, so
// their data is read directly. The converter:
//   - puts everything under a "Root" with Level, scaled 0.1 (the original ran at 10x scale),
//   - adds the remastered rig (Game, LevelCam, IntroCam with a path from the house to the start, W1Lights
//     in World 1, else shadows from the level's own sun), and fireworks at the house for the win,
//   - spawn points and creature types (SpawnPoint), tools and jetpack count (UIEditor),
//   - the house (EndGate), bonus tokens, jetpack pickups (replaced by the remastered prefabs),
//   - death zones, camera offset zones, forbidden zones, rotators, spline platforms and their
//     triggers, jet streams (Jetstream), and the world bounds,
// and writes a report: the original components it did not convert, and a status (ready / needs X).
// The combined table is Docs/10-level-conversion.md.
//
// Menu: Koboto > Levels. Batch: -executeMethod LevelConverter.ConvertFromCommandLine -levels 11,13,15
// (or -levels all, which converts every level except the hand-ported 1-10).
public static class LevelConverter
{
    public class LevelSpec
    {
        public int number, world, slot;
        public string original;
        public string OriginalPath { get { return "Assets/Original/Scenes/" + original + ".unity"; } }
        public string ScenePath { get { return string.Format("Assets/Remastered/Scenes/World{0}/Level{1:00}.unity", world, slot); } }
        // GameData / AppController scene path (relative to Assets/Remastered/Scenes, no extension).
        public string GameScenePath { get { return string.Format("World{0}/Level{1:00}", world, slot); } }
        public bool HandPorted { get { return number <= 10; } }
    }

    // Build order of the 60 levels (doc 04).
    static readonly string[] Originals = {
        "Levels/World1/World01_Level01", "Levels/World1/World01_Level02", "Levels/World1/World01_Level03",
        "Levels/World1/World01_Level04", "Levels/World1/World01_Level05", "Levels/World1/World01_Level06",
        "Levels/World1/World01_Level07", "Levels/World1/World01_Level08", "Levels/World1/World01_Level09",
        "3-Ed/reflectionTest", "3-Ed/easyJet", "3-Ed/springEasy", "3-Ed/JetPackTut", "3-Ed/badCloud1", "3-Ed/propPlat",
        "3-Ed/springMag", "3-Ed/2_Tutorial0", "3-Ed/2_Tutorial", "3-Ed/easyCatapult", "3-Ed/easySpringMag",
        "3-Ed/easy_SpringWheels", "3-Ed/easy_snow", "3-Ed/SnowScaleSimple", "3-Ed/mah", "3-Ed/cave", "3-Ed/movables",
        "3-Ed/jetPack_IceMonsta2", "3-Ed/easy_wheelsProp2", "3-Ed/ed_013", "3-Ed/coulpling", "3-Ed/probMagfixed",
        "3-Ed/floatingScales", "3-Ed/mediumSpringMag", "3-Ed/badCloudFree", "3-Ed/introducingQuadWheels0",
        "3-Ed/snowScales", "3-Ed/snow1", "3-Ed/movables2", "3-Ed/chase_slope", "3-Ed/snowScalePoyo",
        "3-Ed/W3_00A", "3-Ed/W3_000", "3-Ed/W3_01", "3-Ed/barrier", "3-Ed/W3_shoeHelper", "3-Ed/W3_para",
        "3-Ed/spikyRollHammer", "3-Ed/catapiller", "3-Ed/catapiller2", "3-Ed/spikyRollJetPacks",
        "3-Ed/spikyRollSwitches", "3-Ed/W3_chase", "3-Ed/W3_chase2", "3-Ed/W3_prop", "3-Ed/dominos", "3-Ed/stompas",
        "3-Ed/cacterpiller3", "3-Ed/ed_003", "3-Ed/huntForJetPacks", "3-Ed/ed_010_W3_v2",
    };

    public static readonly LevelSpec[] Levels = Originals.Select((o, i) => new LevelSpec {
        number = i + 1, world = i / 20 + 1, slot = i % 20 + 1, original = o }).ToArray();

    public static LevelSpec Get(int number) { return Levels[number - 1]; }

    const string GamePrefab = "Assets/Remastered/Resources/Game.prefab";
    const string LevelCamPrefab = "Assets/Remastered/Resources/LevelCam.prefab";
    const string IntroCamPrefab = "Assets/Remastered/Resources/IntroCam.prefab";
    const string HousePrefab = "Assets/Remastered/Resources/Prefabs/LevelObjects/house.prefab";
    const string W1LightsPrefab = "Assets/Remastered/Prefabs/W1Lights.prefab";
    const string FireworksPrefab = "Assets/Remastered/Prefabs/Fireworks.prefab";
    const string WindmillPrefab = "Assets/Original/Prefabs/LevelObject/Windmill.prefab";
    // Wind zone and its particles, copied from the hand-built windmills of World 1 level 10.
    const string WindmillWindPrefab = "Assets/Remastered/Prefabs/WindmillWind.prefab";
    const string JetStreamSteamPrefab = "Assets/Remastered/Prefabs/JetStreamSteam.prefab";
    // Where level 1 (hand-ported) has its fireworks: the prefab's root, from the house, in world units.
    static readonly Vector3 FireworksFromHouse = new Vector3(0f, 13.66f, -279.05f);
    const string TokenPrefab = "Assets/Original/Prefabs/LevelObject/BonusToken.prefab";
    const string PickupPrefab = "Assets/Original/Prefabs/Components/JetpackPickUp.prefab";
    public const string ReportFolder = "Docs/level-conversion";
    const string ReportDoc = "Docs/10-level-conversion.md";
    const float Scale = 0.1f;

    // Original scripts the converter turns into remastered components.
    static readonly HashSet<string> Converted = new HashSet<string> {
        "SpawnPoint", "UIEditor", "EndGate", "BonusToken", "PickUpComponent", "DeathZone", "CameraOffsetZone",
        "ForbiddenZone", "BlockCamera", "rotateZ", "Spline", "SplineFollow", "platform", "TriggerSpline", "Jetstream",
        "SinY", "Stomper", "LookAtPlayer", "Interest", "Anger",
        "Chase", "Chase2", "SetChaseSpeed", "ShatterBlast",
    };
    // Scripts whose job the remastered systems already do, or leftovers with no effect in a level.
    static readonly HashSet<string> Covered = new HashSet<string> {
        "UIManager", "GenericFunctions", "SimManager", "CameraManager", "ZoneOfInterest", "GeneralReset", "PauseAction",
        "fireworks", "Connector", "CurvedSurface", "Addon", "AddonLeaf", "SoundManagerScript", "MagnetBeam", "ParaSwapper",
        "HammerMuscle", "CatapultMuscle", "JetPack", "propellerSoundControl", "Dust", "FadeOut", "Juncore",
        "MaterialSwitcher", "ProjShadow", "StopGoLight", "KobotoSounds",
        // Their data stays in the level, and FaceBlink, CableLine and CloudDrift use it as the level starts.
        "Anibox", "cable", "Cloud",
    };
    // Presentation only (doc 07: they do not block a level; added later).
    static readonly HashSet<string> Presentation = new HashSet<string> {
        "Tutorial2", "TutTrigger", "InterestingObject", "ReflectionManager",
        "RollSound", "AnimatedObject", "butterfly", "OceanFloat",
    };

    public class Report
    {
        public LevelSpec spec;
        public List<string> creatures = new List<string>();
        public List<string> tools = new List<string>();
        public SortedDictionary<string, int> needs = new SortedDictionary<string, int>();
        public SortedDictionary<string, int> presentation = new SortedDictionary<string, int>();
        public List<string> notes = new List<string>();
        public List<string> problems = new List<string>();
        public string Status
        {
            get
            {
                if (problems.Count > 0) return "broken";
                if (needs.Count > 0) return "needs mechanics";
                return "ready";
            }
        }
    }

    // ---------------------------------------------------------------- entry points

    [MenuItem("Koboto/Levels/Convert All Original Levels (11-60)")]
    public static void ConvertAllMenu()
    {
        if (!EditorUtility.DisplayDialog("Convert levels", "Convert levels 11-60 from the original scenes? Existing converted scenes are replaced.", "Convert", "Cancel"))
            return;
        ConvertMany(Levels.Where(l => !l.HandPorted).Select(l => l.number));
    }

    [MenuItem("Koboto/Levels/Convert Level Of Open Scene Again")]
    public static void ConvertOpenSceneMenu()
    {
        string path = SceneManager.GetActiveScene().path;
        var spec = Levels.FirstOrDefault(l => l.ScenePath == path || l.OriginalPath == path);
        if (spec == null) { Debug.LogError("LevelConverter: the open scene is not one of the 60 levels"); return; }
        ConvertMany(new[] { spec.number });
    }

    [MenuItem("Koboto/Levels/Rebuild Conversion Report")]
    public static void WriteReportDocMenu() { WriteReportDoc(); }

    // -executeMethod LevelConverter.ConvertFromCommandLine -levels 11,13,15 | all
    public static void ConvertFromCommandLine()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-levels");
        IEnumerable<int> numbers;
        if (i < 0 || i + 1 >= args.Length || args[i + 1] == "all")
            numbers = Levels.Where(l => !l.HandPorted).Select(l => l.number);
        else
            numbers = args[i + 1].Split(',').Select(s => int.Parse(s.Trim()));
        ConvertMany(numbers);
    }

    public static void ConvertMany(IEnumerable<int> numbers)
    {
        foreach (int n in numbers)
        {
            var spec = Get(n);
            if (spec.HandPorted)
            {
                Debug.LogWarning("LevelConverter: level " + n + " was ported by hand; not converting it");
                continue;
            }
            try
            {
                var report = Convert(spec);
                WriteLevelReport(report);
                Debug.Log(string.Format("LevelConverter: level {0} -> {1}: {2}", n, spec.ScenePath, report.Status));
            }
            catch (System.Exception e)
            {
                Debug.LogError("LevelConverter: level " + n + " failed: " + e);
            }
        }
        WriteReportDoc();
        AssetDatabase.SaveAssets();
    }

    // ---------------------------------------------------------------- conversion

    public static Report Convert(LevelSpec spec)
    {
        var report = new Report { spec = spec };
        string dir = Path.GetDirectoryName(spec.ScenePath).Replace('\\', '/');
        EnsureFolder(dir);
        // Converting again overwrites the scene file in place, so it keeps its .meta and GUID (the
        // build list and anything else that refers to it stay valid).
        if (File.Exists(spec.ScenePath))
        {
            File.Copy(spec.OriginalPath, spec.ScenePath, true);
            AssetDatabase.ImportAsset(spec.ScenePath, ImportAssetOptions.ForceUpdate);
        }
        else if (!AssetDatabase.CopyAsset(spec.OriginalPath, spec.ScenePath))
            throw new System.Exception("could not copy " + spec.OriginalPath);
        var scene = EditorSceneManager.OpenScene(spec.ScenePath, OpenSceneMode.Single);

        // Everything under one scaled root.
        var rootGo = new GameObject("Root");
        Transform root = rootGo.transform;
        foreach (var go in scene.GetRootGameObjects())
            if (go != rootGo) go.transform.SetParent(root, true);
        root.localScale = Vector3.one * Scale;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = 0;

        // Instances of prefabs that no longer exist (plant1, a scenery model with no FBX) stop the
        // scene opening cleanly; they are scenery, so they go.
        var missing = root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject)
            .Where(go => PrefabUtility.IsPrefabAssetMissing(go) && PrefabUtility.GetOutermostPrefabInstanceRoot(go) == go).ToList();
        foreach (var go in missing) Object.DestroyImmediate(go);
        if (missing.Count > 0) report.notes.Add(missing.Count + " instances of a missing prefab (scenery) removed");

        // The original game imported every model at scale 1. The remaster imports the creatures and
        // tools at 0.1 (they live outside the 0.1-scaled Root), so level objects built from those
        // models, such as the Poyo statues in World 2, are scaled back up. Primitive colliders on
        // the same object were sized for the old mesh and are scaled down to match.
        // Pickups and tokens are replaced by remastered prefabs below, so they are left alone.
        var importScales = new Dictionary<Mesh, float>();
        int rescaled = 0;
        var rescaledMeshes = new SortedSet<string>();
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = mf.sharedMesh;
            if (mesh == null) continue;
            if (mf.GetComponentInParent<L.PickUpComponent>(true) != null || mf.GetComponentInParent<L.BonusToken>(true) != null
                || (mf.transform.parent != null && mf.transform.parent.GetComponentInChildren<L.BonusToken>(true) != null)) continue;

            if (!importScales.TryGetValue(mesh, out float s))
            {
                var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh)) as ModelImporter;
                s = importer != null ? importer.globalScale : 1f;
                importScales[mesh] = s;
            }
            // 0.1 is the remaster's own change (every such model was at 1 in the shipped game);
            // other scales, such as H250's 0.01, are as the original levels were built.
            if (!Mathf.Approximately(s, 0.1f)) continue;
            float k = 10f;

            var t = mf.transform;
            t.localScale *= k;
            foreach (Transform child in t) { child.localPosition /= k; child.localScale /= k; }
            foreach (var box in t.GetComponents<BoxCollider>()) { box.size /= k; box.center /= k; }
            foreach (var sphere in t.GetComponents<SphereCollider>()) { sphere.radius /= k; sphere.center /= k; }
            foreach (var cap in t.GetComponents<CapsuleCollider>()) { cap.radius /= k; cap.height /= k; cap.center /= k; }
            rescaled++;
            rescaledMeshes.Add(mesh.name);
        }
        if (rescaled > 0) report.notes.Add(rescaled + " objects scaled up for models the remaster imports at 0.1 (" + string.Join(", ", rescaledMeshes) + ")");








        Level level = rootGo.AddComponent<Level>();
        level.musicTrack = spec.world == 1 ? MusicTrack.World1 : spec.world == 2 ? MusicTrack.World2 : MusicTrack.World3;
        // The original's music prefab names the level's track; MusicPlayer plays it instead.
        string music = AudioSetupTool.ApplyOriginalMusic(root, level);
        if (music != null) report.notes.Add(music);

        // The original cameras are replaced by the rig below.
        foreach (var cam in root.GetComponentsInChildren<Camera>(true))
        {
            cam.enabled = false;
            var listener = cam.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = false;
        }
        Lights(spec, root);

        ConvertSpawnPoints(root, level, report);
        ConvertTools(root, level, report);
        Transform house = ConvertHouse(root, report);
        AddFireworks(root);
        ReplaceAll<L.BonusToken>(root, TokenPrefab, bt => bt.transform.parent != null && bt.transform.parent.name.StartsWith("BonusToken") ? bt.transform.parent : bt.transform, report, "bonus token");
        ReplaceAll<L.PickUpComponent>(root, PickupPrefab, p => p.transform, report, "jetpack pickup");
        ConvertStompers(root, report); // before the death zones: each stomper switches its own
        ConvertDeathZones(root, report);
        ConvertCameraZones(root, report);
        ConvertRotators(root, report);
        ConvertSplines(root, ConvertChasers(root, report), report); // after the death zones: a chaser carries its own
        ConvertShatters(root, report);
        ConvertJetstreams(root, report);
        ScaleLines(root);
        AddWindmillWind(root, report);
        ConvertInterest(root, report);
        ConvertBobbers(root, report);
        ConvertLookAts(root, report);
        ConvertButterflies(root, report);
        SmoothConnectors(root, report); // last of the changes to the level's ground: built from where it is
        ConvertReflections(root, report);


        // Rig: HUD and input (Game), cameras (LevelCam), intro path, world bounds.
        Instantiate(GamePrefab, null);
        var levelCam = Instantiate(LevelCamPrefab, null);
        level.cameraController = levelCam.GetComponentInChildren<CameraController>(true);
        AddWorldBounds(root, level, house, report);
        AddIntroCam(root, level, house, report);
        int hidden = HideMaterialless(scene.GetRootGameObjects().Select(g => g.transform));
        if (hidden > 0) report.notes.Add(hidden + " renderers without a material switched off");

        // After everything is added: Unity 5+ only lets a moving rigidbody use a convex mesh
        // collider (Unity 4 allowed any). Level 36 has its house standing on a balance scale.
        int madeConvex = 0;
        foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true))
        {
            var body = mc.GetComponentInParent<Rigidbody>(true);
            if (!mc.convex && body != null && !body.isKinematic) { mc.convex = true; madeConvex++; }
        }
        if (madeConvex > 0) report.notes.Add(madeConvex + " mesh colliders on moving bodies made convex");

        AudioSetupTool.Route(scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<AudioSource>(true)));
        AudioSetupTool.TuneLevelSounds(scene.GetRootGameObjects().Select(g => g.transform));
        Survey(root, report);


        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddToBuildSettings(spec.ScenePath);
        return report;
    }

    static void Lights(LevelSpec spec, Transform root)
    {
        if (spec.world == 1)
        {
            // World 1 levels use the remastered light rig, like levels 1-10.
            foreach (var light in root.GetComponentsInChildren<Light>(true))
                if (light.type == LightType.Directional) Object.DestroyImmediate(light.gameObject.GetComponents<Component>().Length <= 2 && light.transform.childCount == 0 ? (Object)light.gameObject : light);
            Instantiate(W1LightsPrefab, root);
        }
        else
        {
            // Unity 4 lit surfaces at twice the light intensity.
            foreach (var light in root.GetComponentsInChildren<Light>(true))
                light.intensity *= 2f;
            CastShadows(root);
            if (spec.world == 2) ApplyLook(World2Tuned, new[] { root });
        }
    }

    // World 2's look, tuned by hand in level 22: the ambient, the shadow-casting sun and the
    // fill light (the directional light without shadows). The snow and edge colours are in
    // their materials. ApplyWorld2LookFromCommandLine copies level 22's look to the others; keep
    // these values in step with it (LevelPresentationTests checks).
    public struct Look
    {
        public Color ambient, subtractiveShadow, sun, fill;
        public float sunIntensity;
        public override string ToString() => $"ambient {ambient}, subtractive shadow {subtractiveShadow}, sun {sun} x{sunIntensity}, fill {fill}";
    }

    public static readonly Look World2Tuned = new Look
    {
        ambient = new Color(0.17777778f, 0.17777778f, 0.2f, 1f),
        subtractiveShadow = new Color(0.467451f, 0.512734f, 0.627451f, 1f),
        sun = new Color(1f, 1f, 1f, 1f),
        sunIntensity = 1.75f,
        fill = new Color(0.30129f, 0.53258765f, 0.726f, 1f),
    };

    public const int World2Reference = 22;

    static bool SameColor(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.003f;

    public static Light Sun(IEnumerable<Transform> roots) => roots.SelectMany(r => r.GetComponentsInChildren<Light>(true))
        .FirstOrDefault(l => l.type == LightType.Directional && l.enabled && l.shadows != LightShadows.None);

    public static IEnumerable<Light> Fills(IEnumerable<Transform> roots) => roots.SelectMany(r => r.GetComponentsInChildren<Light>(true))
        .Where(l => l.type == LightType.Directional && l.shadows == LightShadows.None);

    // The open scene's look. Its fill is the first fill light's colour (clear if it has none).
    public static Look ReadLook(IEnumerable<Transform> roots)
    {
        var sun = Sun(roots);
        var fill = Fills(roots).FirstOrDefault();
        return new Look
        {
            ambient = RenderSettings.ambientSkyColor,
            subtractiveShadow = RenderSettings.subtractiveShadowColor,
            sun = sun != null ? sun.color : Color.clear,
            sunIntensity = sun != null ? sun.intensity : 0f,
            fill = fill != null ? fill.color : Color.clear,
        };
    }

    // Gives the open scene the look. Returns what it changed.
    static List<string> ApplyLook(Look look, IEnumerable<Transform> roots)
    {
        var changes = new List<string>();
        if (!SameColor(RenderSettings.ambientSkyColor, look.ambient) || !SameColor(RenderSettings.subtractiveShadowColor, look.subtractiveShadow))
        {
            RenderSettings.ambientSkyColor = look.ambient;
            RenderSettings.subtractiveShadowColor = look.subtractiveShadow;
            changes.Add("ambient");
        }
        var sun = Sun(roots);
        if (sun != null && (!SameColor(sun.color, look.sun) || Mathf.Abs(sun.intensity - look.sunIntensity) > 0.001f))
        {
            sun.color = look.sun;
            sun.intensity = look.sunIntensity;
            EditorUtility.SetDirty(sun);
            changes.Add("sun");
        }
        foreach (var fill in Fills(roots))
        {
            if (look.fill.a == 0f || SameColor(fill.color, look.fill)) continue;
            fill.color = look.fill;
            EditorUtility.SetDirty(fill);
            changes.Add("fill");
        }
        return changes;
    }

    // Copies level 22's look to the other converted World 2 levels, in place, and logs it (to
    // copy into World2Tuned). Saves the levels it changes.
    //   -executeMethod LevelConverter.ApplyWorld2LookFromCommandLine
    public static void ApplyWorld2LookFromCommandLine()
    {
        var reference = EditorSceneManager.OpenScene(Get(World2Reference).ScenePath);
        var look = ReadLook(reference.GetRootGameObjects().Select(g => g.transform));
        var log = new StringBuilder("World 2 look from level " + World2Reference + ": " + look + "\n");
        foreach (var spec in Levels.Where(s => s.world == 2 && s.number != World2Reference))
        {
            if (!File.Exists(spec.ScenePath)) continue;
            var scene = EditorSceneManager.OpenScene(spec.ScenePath);
            var changes = ApplyLook(look, scene.GetRootGameObjects().Select(g => g.transform));
            if (changes.Count == 0) { log.AppendLine("  " + spec.ScenePath + ": already has it"); continue; }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("  " + spec.ScenePath + ": " + string.Join(", ", changes));
        }
        Debug.Log(log);
    }

    // The original's reflections were copies of each reflected object (ReflectionManager) without
    // a material. The water plane they name gets a WaterReflection that draws those objects, and
    // the creatures, mirrored; the copies, and their cable copies, are removed. A copy whose
    // object or plane is gone (level 10's balloon, already so in the original) is just removed.
    // Any plane tagged reflectionPlane reflects the creatures, as Juncore did.
    static int ConvertReflections(Transform root, Report report)
    {
        int moved = 0;
        var remove = new HashSet<GameObject>();
        foreach (var rm in root.GetComponentsInChildren<L.ReflectionManager>(true))
        {
            var copy = rm.transform.parent != null && rm.transform.parent.name.EndsWith("_reflection")
                       && rm.transform.parent.GetComponent<LineRenderer>() != null ? rm.transform.parent.gameObject : rm.gameObject;
            remove.Add(copy);
            var real = rm.real != null ? rm.real.GetComponent<Renderer>() : null;
            if (rm.refPlane == null || real == null) continue;
            var water = Reflector(rm.refPlane);
            if (!water.reflected.Contains(real)) { water.reflected.Add(real); moved++; }
        }
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.CompareTag("reflectionPlane")) Reflector(t.gameObject);
        foreach (var go in remove) if (go != null) Object.DestroyImmediate(go);
        if (remove.Count > 0) report.notes.Add(remove.Count + " reflection copies replaced by WaterReflection (" + moved + " objects reflected)");
        return remove.Count;
    }

    static WaterReflection Reflector(GameObject plane)
    {
        var water = plane.GetComponent<WaterReflection>();
        if (water == null) { water = plane.AddComponent<WaterReflection>(); water.hideBelow = 2f * Scale; }
        return water;
    }

    // Unity 4 drew nothing for a renderer without a material; Unity now draws it magenta. The
    // original left some that way: spline platforms' path lines, the reflection copies, empty
    // connectors' sides. Switches off each renderer whose materials are all missing.
    static int HideMaterialless(IEnumerable<Transform> roots)
    {
        int n = 0;
        foreach (var r in roots.SelectMany(t => t.GetComponentsInChildren<Renderer>(true)))
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            var mats = r.sharedMaterials;
            if (mats.Length > 0 && mats.Any(m => m != null)) continue;
            if (mats.Length == 0 && !(r is LineRenderer) && !(r is TrailRenderer)) continue; // draws nothing already
            r.enabled = false;
            n++;
        }
        return n;
    }

    // Brings saved levels up to date in place: reflections and renderers without a material, as
    // above. Saves the levels it changes.
    //   -executeMethod LevelConverter.FixReflectionsAndMateriallessFromCommandLine
    public static void FixReflectionsAndMateriallessFromCommandLine()
    {
        var log = new StringBuilder("Reflections and renderers without a material:\n");
        foreach (var spec in Levels)
        {
            if (!File.Exists(spec.ScenePath)) continue;
            var scene = EditorSceneManager.OpenScene(spec.ScenePath);
            var roots = scene.GetRootGameObjects().Select(g => g.transform).ToList();
            var report = new Report();
            int copies = roots.Sum(r => ConvertReflections(r, report));
            int hidden = HideMaterialless(roots);
            if (copies == 0 && hidden == 0) continue;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("  " + spec.ScenePath + ": " + string.Join("; ", report.notes) + (hidden > 0 ? " " + hidden + " switched off" : ""));
        }
        Debug.Log(log);
    }

    // Worlds 2 and 3 keep their own lights: the brightest directional one casts shadows, as the
    // World 1 rig's sun does, with the same settings.
    static bool CastShadows(Transform root)
    {
        var lights = root.GetComponentsInChildren<Light>(true).Where(l => l.type == LightType.Directional && l.enabled).ToList();
        if (lights.Count == 0 || lights.Any(l => l.shadows != LightShadows.None)) return false;
        var sun = lights.OrderByDescending(l => l.intensity).First();
        var rigSun = AssetDatabase.LoadAssetAtPath<GameObject>(W1LightsPrefab).GetComponentsInChildren<Light>(true)
            .First(l => l.shadows != LightShadows.None);
        sun.shadows = rigSun.shadows;
        sun.shadowStrength = rigSun.shadowStrength;
        sun.shadowBias = rigSun.shadowBias;
        sun.shadowNormalBias = rigSun.shadowNormalBias;
        sun.shadowNearPlane = rigSun.shadowNearPlane;
        RenderSettings.sun = sun;
        return true;
    }

    // The fireworks that go off when the level is won, at each house as in level 1 (the original
    // had them on the house prefab). They go under the house, so they move with it.
    static int AddFireworks(Transform root)
    {
        int added = 0;
        foreach (var home in root.GetComponentsInChildren<LevelObjectHome>(true))
        {
            Transform house = home.transform.parent != null && home.transform.parent.name.StartsWith("house") ? home.transform.parent : home.transform;
            var fw = Instantiate(FireworksPrefab, house);
            fw.transform.position = home.transform.position + FireworksFromHouse;
            fw.transform.rotation = Quaternion.identity;
            fw.transform.localScale = Vector3.one * (Scale / house.lossyScale.x);
            fw.transform.SetAsLastSibling();
            added++;
        }
        return added;
    }

    // Brings levels converted (or hand-ported) before these were added up to date, in place:
    // fireworks at the house where a level has none, and a shadow-casting light (the World 1 rig
    // in World 1, else the level's brightest light). Saves the levels it changes.
    // A world's sky colour behind its levels is GameData's WorldData.levelBackground, applied by
    // Level when it loads. The World 3 levels first had it saved on each camera; this takes those
    // copies off the rig's cameras (an override of the LevelCam prefab) so GameData is the one place.
    static bool RemoveSavedBackground(UnityEngine.SceneManagement.Scene scene)
    {
        bool changed = false;
        foreach (var cam in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)))
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(cam)) continue;
            var colour = new SerializedObject(cam).FindProperty("m_BackGroundColor");
            if (colour == null || !colour.prefabOverride) continue;
            PrefabUtility.RevertPropertyOverride(colour, InteractionMode.AutomatedAction);
            changed = true;
        }
        return changed;
    }

    // Brings the saved World 3 levels up to date: background colour (see RemoveSavedBackground),
    // and butterflies (see ConvertButterflies). Keeps hand edits.
    //   -executeMethod LevelConverter.World3PresentationFromCommandLine
    public static void World3PresentationFromCommandLine()
    {
        var log = new StringBuilder("World 3 presentation:\n");
        foreach (var spec in Levels.Where(s => s.world == 3))
        {
            if (!File.Exists(spec.ScenePath)) continue;
            var scene = EditorSceneManager.OpenScene(spec.ScenePath);
            var level = Object.FindFirstObjectByType<Level>(FindObjectsInactive.Include);
            if (level == null) { log.AppendLine("  " + spec.ScenePath + ": no Level"); continue; }
            var changes = new List<string>();
            if (RemoveSavedBackground(scene)) changes.Add("saved background removed");
            var report = new Report();
            int butterflies = ConvertButterflies(level.transform, report);
            if (butterflies > 0) changes.Add(butterflies + " butterflies");
            if (changes.Count == 0) continue;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("  " + spec.ScenePath + ": " + string.Join(", ", changes));
        }
        Debug.Log(log.ToString());
    }

    //   -executeMethod LevelConverter.AddShadowsAndFireworksFromCommandLine
    public static void AddShadowsAndFireworksFromCommandLine()
    {
        var log = new StringBuilder("Shadows and fireworks:\n");
        foreach (var spec in Levels)
        {
            if (!File.Exists(spec.ScenePath)) continue;
            var scene = EditorSceneManager.OpenScene(spec.ScenePath);
            var level = Object.FindFirstObjectByType<Level>(FindObjectsInactive.Include);
            if (level == null) { log.AppendLine("  " + spec.ScenePath + ": no Level"); continue; }
            Transform root = level.transform;
            var changes = new List<string>();
            if (Object.FindObjectsByType<LevelObjectFireworks>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 0)
            {
                int n = 0;
                foreach (var go in scene.GetRootGameObjects()) n += AddFireworks(go.transform);
                if (n > 0) changes.Add(n + " fireworks");
            }
            bool shadows = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Any(l => l.type == LightType.Directional && l.enabled && l.shadows != LightShadows.None);
            if (!shadows)
            {
                if (spec.world == 1)
                {
                    foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (light.type == LightType.Directional) Object.DestroyImmediate(light.gameObject.GetComponents<Component>().Length <= 2 && light.transform.childCount == 0 ? (Object)light.gameObject : light);
                    var rig = Instantiate(W1LightsPrefab, root);
                    RenderSettings.sun = rig.GetComponentsInChildren<Light>(true).First(l => l.shadows != LightShadows.None);
                    changes.Add("World 1 light rig");
                }
                else
                {
                    bool done = false;
                    foreach (var go in scene.GetRootGameObjects()) done |= CastShadows(go.transform);
                    if (done) changes.Add("shadows from " + RenderSettings.sun.name);
                }
            }
            if (changes.Count == 0) continue;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("  " + spec.ScenePath + ": " + string.Join(", ", changes));
        }
        Debug.Log(log);
    }

    static void ConvertSpawnPoints(Transform root, Level level, Report report)
    {
        var infos = new List<KobotoSpawnInfo>();
        foreach (var sp in root.GetComponentsInChildren<L.SpawnPoint>(true))
        {
            EKobotoType type = EKobotoType.TreeGuy;
            string name = sp.coreType != null ? sp.coreType.name : "(none)";
            if (!KobotoFactory.OriginalNames.TryGetValue(name, out type))
                report.problems.Add("unknown creature " + name);
            else if (AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Remastered/Resources/Prefabs/Kobotos/" + type + ".prefab") == null)
                report.problems.Add("no prefab for creature " + type + " (Koboto > Creatures > Build Creature Variants)");
            report.creatures.Add(type.ToString());
            if (sp.startOffWith != null)
                report.notes.Add("spawn " + name + " starts with " + sp.startOffWith.name + " (not supported)");
            infos.Add(new KobotoSpawnInfo { kobotoType = type, spawnPoint = sp.transform });
            Object.DestroyImmediate(sp);
        }
        if (infos.Count == 0) report.problems.Add("no spawn point");
        level.kobotoSpawnInfo = infos.ToArray();
    }

    static readonly Dictionary<string, EAttachmentType> ToolNames = new Dictionary<string, EAttachmentType> {
        // Original DoubleWheels (two wheels) = remastered Wheels; QuadWheels = remastered DoubleWheels.
        { "DoubleWheels", EAttachmentType.Wheels }, { "QuadWheels", EAttachmentType.DoubleWheels },
        { "Spring", EAttachmentType.Spring }, { "Magnet", EAttachmentType.Magnet }, { "Propellor", EAttachmentType.Propellor },
        { "Parachute", EAttachmentType.Parachute }, { "Hammer", EAttachmentType.Hammer }, { "JetPack", EAttachmentType.Jetpack },
        { "Catapult", EAttachmentType.Catapult },
    };

    static void ConvertTools(Transform root, Level level, Report report)
    {
        level.availableAttachments = new List<EAttachmentType>();
        level.toolLimits = new List<ToolLimit>();
        var editor = root.GetComponentsInChildren<L.UIEditor>(true).FirstOrDefault();
        if (editor == null || editor.components == null) { report.problems.Add("no UIEditor (tool list)"); return; }
        int creatures = level.kobotoSpawnInfo.Length;
        foreach (var c in editor.components)
        {
            string name = c.childPrefab != null ? c.childPrefab.name : null;
            EAttachmentType tool;
            if (name == null || !ToolNames.TryGetValue(name, out tool))
            {
                report.problems.Add("unknown tool " + (name ?? "(none)"));
                continue;
            }
            if (level.availableAttachments.Contains(tool)) continue;
            level.availableAttachments.Add(tool);
            if (tool == EAttachmentType.Jetpack)
            {
                level.startingJetpacks = c.count;
                report.tools.Add("Jetpack x" + c.count);
                continue;
            }
            report.tools.Add(c.count == 1 ? tool.ToString() : tool + " x" + c.count);
            if (creatures > 1 && c.count < creatures)
                level.toolLimits.Add(new ToolLimit { tool = tool, count = Mathf.Max(0, c.count) });
        }
    }

    // The house: the remastered house prefab goes where each original house was. The original
    // houses carry EndGate, or (World 1, from the original house prefab, which the early remaster
    // work edited) LevelObjectHome already. A World 1 house is replaced outright; the igloo and nut
    // hut of worlds 2 and 3 stay as scenery, and the remastered house there is invisible.
    static Transform ConvertHouse(Transform root, Report report)
    {
        var hosts = root.GetComponentsInChildren<L.EndGate>(true).Select(g => g.transform)
            .Concat(root.GetComponentsInChildren<LevelObjectHome>(true).Select(h => h.transform))
            .Distinct().ToList();
        Transform result = null;
        int houses = 0;
        foreach (Transform host in hosts)
        {
            if (host == null) continue;
            Transform houseRoot = host;
            if (houseRoot.parent != null && houseRoot.parent.Find("EndCamPosition") != null) houseRoot = houseRoot.parent;
            var mf = host.GetComponent<MeshFilter>();
            bool world1Model = mf == null || mf.sharedMesh == null || mf.sharedMesh.name.StartsWith("world1_house");
            var house = Instantiate(HousePrefab, houseRoot.parent);
            CopyLocal(houseRoot, house.transform);
            house.transform.SetSiblingIndex(houseRoot.GetSiblingIndex());
            if (world1Model)
            {
                Object.DestroyImmediate(houseRoot.gameObject);
            }
            else
            {
                report.notes.Add("house model " + mf.sharedMesh.name.Split(':')[0] + " kept as scenery");
                foreach (var c in houseRoot.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var mb in houseRoot.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) Object.DestroyImmediate(mb);
                foreach (var r in house.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }
            houses++;
            if (result == null) result = house.transform;
        }
        if (houses > 1) report.notes.Add(houses + " houses");
        if (result == null) report.problems.Add("no house (EndGate)");
        return result;
    }

    // SinY: bobbing up and down.
    static void ConvertBobbers(Transform root, Report report)
    {
        foreach (var s in root.GetComponentsInChildren<L.SinY>(true))
        {
            var bob = s.gameObject.AddComponent<LevelObjectBob>();
            bob.amplitude = s.amp * Scale; // original world units
            bob.frequency = s.freq;
            var rb = s.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = true;
            Object.DestroyImmediate(s);
        }
    }

    // LookAtPlayer: turns to watch the selected creature (the World 2 penguins).
    static void ConvertLookAts(Transform root, Report report)
    {
        foreach (var s in root.GetComponentsInChildren<L.LookAtPlayer>(true))
        {
            UnpackPrefabInstance(s.gameObject); // the penguins are W2Poyo1 prefab instances
            var look = s.gameObject.AddComponent<LookAtCreature>();
            look.towardsCamera = 60f * Scale; // the original aims 60 units towards the camera
            Object.DestroyImmediate(s);
        }
    }

    // Butterflies (World 3). The original butterfly.js started a butterfly's animation after a random
    // wait; Butterfly does that, looping. Each part (body, each wing) has its own Animation, which in
    // the original played that part's own clip: the Maya file was imported with a clip per node
    // ("Take 001 //// leftWing"), and those were lost with it. The FBX made from it has one take
    // with every node's curves (the body's at its root, named after the file); ButterflyClip splits
    // it back into the per-node clips.
    static int ConvertButterflies(Transform root, Report report)
    {
        int n = 0;
        foreach (var s in root.GetComponentsInChildren<L.butterfly>(true))
        {
            UnpackPrefabInstance(s.gameObject);
            var go = s.gameObject;
            Object.DestroyImmediate(s);
            if (go.GetComponent<Butterfly>() == null) go.AddComponent<Butterfly>();
            foreach (var anim in go.GetComponentsInChildren<Animation>(true))
            {
                AnimationClip clip = ButterflyClip(anim.gameObject.name);
                if (clip == null) { report.problems.Add("butterfly " + go.name + ": no curves for " + anim.gameObject.name); continue; }
                anim.clip = clip;
                var list = new List<AnimationClip> { clip };
                AnimationUtility.SetAnimationClips(anim, list.ToArray());
                anim.playAutomatically = false; // Butterfly starts it
            }
            n++;
        }
        if (n > 0) report.notes.Add(n + " butterflies animated");
        return n;
    }

    const string ButterflyModel = "Assets/Original/Local Assets/Models/World/GayWorld/butterfly_fbx.fbx";
    const string ButterflyClips = "Assets/Remastered/Animation/Butterfly";

    // The clip of one node of the butterfly model: its curves from the model's take, at the node
    // itself. Made once, as an asset.
    static AnimationClip ButterflyClip(string node)
    {
        string path = ButterflyClips + "/butterfly_" + node + ".anim";
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null) return existing;
        AnimationClip take = AssetDatabase.LoadAllAssetsAtPath(ButterflyModel).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (take == null) return null;
        var clip = new AnimationClip { name = "butterfly_" + node, legacy = true, wrapMode = WrapMode.Loop, frameRate = take.frameRate };
        int curves = 0;
        foreach (var b in AnimationUtility.GetCurveBindings(take))
        {
            string last = b.path.Contains("/") ? b.path.Substring(b.path.LastIndexOf('/') + 1) : b.path;
            if (last == "") last = "butterfly"; // the take's root is the body
            if (last != node) continue;
            // The take's root carries the FBX's unit scale (0.01) as a scale curve; the parts keep
            // their own sizes.
            if (b.propertyName.StartsWith("m_LocalScale")) continue;
            var binding = b;
            binding.path = "";
            AnimationUtility.SetEditorCurve(clip, binding, AnimationUtility.GetEditorCurve(take, b));
            curves++;
        }
        if (curves == 0) return null;
        if (!AssetDatabase.IsValidFolder(ButterflyClips))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(ButterflyClips).Replace('\\', '/'), Path.GetFileName(ButterflyClips));
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    // Connectors (the curved ground between two platforms) keep the original's data and mesh. The
    // remaster uses twice the points along each curve for smoother slopes, so they are rebuilt here.
    static void SmoothConnectors(Transform root, Report report)
    {
        int done, all;
        UpdateConnectors.MultiplyPoints(root.GetComponentsInChildren<L.Connector>(true).Select(c => c.gameObject),
            UpdateConnectors.PointsMultiplier, out done, out all);
        if (all > 0) report.notes.Add(done + " of " + all + " connectors rebuilt with " + UpdateConnectors.PointsMultiplier + "x the points");
    }

    // Stomper: a piston with a kill zone under its head that is live only while it comes down.
    static void ConvertStompers(Transform root, Report report)
    {
        int oneShots = 0;
        // Taken now, as the zones lose track of their stompers once these are replaced.
        var zones = root.GetComponentsInChildren<L.Anger>(true).ToDictionary(z => z,
            z => (z.Stompers ?? new L.Stomper[0]).Where(s => s != null).Select(s => s.gameObject).ToList());
        foreach (var s in root.GetComponentsInChildren<L.Stomper>(true))
        {
            if (s.shaft == null || s.head == null || s.headP == null)
            {
                report.problems.Add("stomper " + s.name + " is missing its shaft, head or head placement");
                continue;
            }
            var st = s.gameObject.AddComponent<LevelObjectStomper>();
            st.on = s.on;
            st.startDelay = s.startDelay;
            st.oneShot = s.oneShot;
            st.shaft = s.shaft;
            st.head = s.head;
            st.headPlacement = s.headP;
            st.antip = s.antip;
            st.antipTime = s.antipTime;
            st.stompRange = s.stompRange;
            st.stompOverShoot = s.stompOverShoot;
            st.stompSpeed = s.stompSpeed;
            st.idleTime = s.idleTime;
            st.downTime = s.downTime;
            st.upSpeed = s.upSpeed;
            CopyAnger(s, st);
            st.upSound = s.upSound;
            st.downSound = s.downSound;
            st.stompSound = s.stompSound;
            if (s.deathZone != null)
            {
                var kill = s.deathZone.gameObject.AddComponent<Killzone>();
                kill.deathType = KobotoDeath.Squashed;
                var cols = s.deathZone.GetComponents<Collider>();
                foreach (var col in cols) { col.isTrigger = true; col.enabled = false; }
                st.killColliders = cols;
                Object.DestroyImmediate(s.deathZone);
            }
            if (s.oneShot) oneShots++;
            Object.DestroyImmediate(s);
        }
        foreach (var zone in zones)
        {
            AddAngerZone(zone.Key.gameObject, zone.Value.Select(g => g.GetComponent<LevelObjectStomper>()));
            Object.DestroyImmediate(zone.Key);
        }
        if (oneShots > 0) report.notes.Add(oneShots + " one-shot stomper" + (oneShots > 1 ? "s" : "") + " (each stomps once; a button fired them in the original)");
    }

    static void CopyAnger(L.Stomper from, LevelObjectStomper to)
    {
        to.angryStompSpeed = from.angrySpeed;
        to.angryIdleTime = from.angryIdle;
        to.angryDownTime = from.angryDownTime;
        to.angryUpSpeed = from.angryUpSpeed;
    }

    static void AddAngerZone(GameObject zone, IEnumerable<LevelObjectStomper> stompers)
    {
        var anger = zone.GetComponent<LevelObjectAngerZone>();
        if (anger == null) anger = zone.AddComponent<LevelObjectAngerZone>();
        anger.stompers = stompers.Where(s => s != null).ToArray();
        foreach (var col in zone.GetComponents<Collider>()) col.isTrigger = true;
    }

    // For levels converted before there were anger zones: adds the open level's, reading which stompers
    // each one angers, and how, from the original scene. Changes nothing else, and leaves saving to you.
    [MenuItem("Koboto/Levels/Add Stomper Anger Zones To Open Level")]
    public static void AddAngerZonesToOpenLevel()
    {
        var scene = SceneManager.GetActiveScene();
        var spec = Levels.FirstOrDefault(s => s.ScenePath == scene.path);
        if (spec == null) { Debug.LogError("Not a converted level: " + scene.path); return; }

        var stompers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LevelObjectStomper>(true)).ToList();
        var zones = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<L.Anger>(true)).ToList();
        var source = EditorSceneManager.OpenScene(spec.OriginalPath, OpenSceneMode.Additive);
        int added = 0;
        try
        {
            foreach (var old in source.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<L.Anger>(true)))
            {
                var zone = zones.FirstOrDefault(z => Same(z.transform, old.transform));
                if (zone == null) { Debug.LogError("No anger zone at " + old.transform.position * Scale); continue; }
                var angered = new List<LevelObjectStomper>();
                foreach (var s in old.Stompers.Where(s => s != null))
                {
                    var st = stompers.FirstOrDefault(x => Same(x.transform, s.transform));
                    if (st == null) { Debug.LogWarning("No stomper at " + s.transform.position * Scale); continue; }
                    CopyAnger(s, st);
                    EditorUtility.SetDirty(st);
                    angered.Add(st);
                }
                AddAngerZone(zone.gameObject, angered);
                Object.DestroyImmediate(zone);
                added++;
            }
        }
        finally { EditorSceneManager.CloseScene(source, true); }
        if (added > 0) EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Anger zones added to " + scene.path + ": " + added);
    }

    static bool Same(Transform converted, Transform original)
    {
        return converted.name == original.name && Vector3.Distance(converted.position, original.position * Scale) < 0.5f;
    }

    static void ReplaceAll<T>(Transform root, string prefabPath, System.Func<T, Transform> target, Report report, string what) where T : Component
    {
        int n = 0;
        foreach (var c in root.GetComponentsInChildren<T>(true))
        {
            if (c == null) continue;
            Transform old = target(c);
            var go = Instantiate(prefabPath, old.parent);
            CopyLocal(old, go.transform);
            go.SetActive(old.gameObject.activeSelf);
            go.transform.SetSiblingIndex(old.GetSiblingIndex());
            Object.DestroyImmediate(old.gameObject);
            n++;
        }
        if (n > 0) report.notes.Add(n + " " + what + (n > 1 ? "s" : ""));
    }

    static void ConvertDeathZones(Transform root, Report report)
    {
        foreach (var dz in root.GetComponentsInChildren<L.DeathZone>(true))
        {
            var kill = dz.gameObject.AddComponent<Killzone>();
            kill.deathType = dz.drown ? KobotoDeath.Drowned : dz.stomp ? KobotoDeath.Squashed : KobotoDeath.Imapaled;
            foreach (var col in dz.GetComponents<Collider>()) col.isTrigger = true;
            Object.DestroyImmediate(dz);
        }
    }

    // Camera zones become LevelZones on a child at the trigger's centre, axis-aligned, with the
    // trigger's extent (the remastered zones are tested in the zone's own axes).
    static void ConvertCameraZones(Transform root, Report report)
    {
        foreach (var z in root.GetComponentsInChildren<L.CameraOffsetZone>(true))
        {
            var zone = ZoneFromCollider<LevelZoneCameraModifier>(z.gameObject, "CamZone", Quaternion.identity);
            if (zone == null) { report.notes.Add("camera offset zone without a collider skipped"); continue; }
            CopyOffset(z, zone);
        }
        foreach (var z in root.GetComponentsInChildren<L.ForbiddenZone>(true))
        {
            if (ZoneFromCollider<LevelZoneCameraForbidden>(z.gameObject, "CamForbidden", Quaternion.identity) == null)
                report.notes.Add("forbidden zone without a collider skipped");
        }
        foreach (var z in root.GetComponentsInChildren<L.BlockCamera>(true))
        {
            Vector3 up = z.blockDirection.sqrMagnitude > 0 ? -z.blockDirection.normalized : Vector3.up;
            Quaternion rot = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, up).sqrMagnitude > 0.01f ? Vector3.ProjectOnPlane(Vector3.forward, up) : Vector3.right, up);
            if (ZoneFromCollider<LevelZoneCameraForbidden>(z.gameObject, "CamBlock", rot) == null)
                report.notes.Add("camera block without a collider skipped");
            else
                report.notes.Add("camera block zone: check its direction");
        }
    }

    static void CopyOffset(L.CameraOffsetZone from, LevelZoneCameraModifier to)
    {
        to.setsOffset = true;
        to.offset = from.offset * Scale;
        to.speed = from.speed;
        to.camDistance = 0f;
    }

    // Gives the camera zones of levels already converted the original zones' offset and speed, and
    // adds the zones the hand-ported levels 1-9 lack (not 10, which has its own).
    // Zones are matched by the name and place of the object they are on, or else by the nearest left.
    public static void CameraOffsetZonesFromCommandLine()
    {
        foreach (var spec in Levels)
        {
            if (spec.number == 10 || !File.Exists(spec.ScenePath)) continue;
            var scene = EditorSceneManager.OpenScene(spec.ScenePath);
            var roots = scene.GetRootGameObjects();
            var left = roots.SelectMany(g => g.GetComponentsInChildren<LevelZoneCameraModifier>(true)).ToList();
            var source = EditorSceneManager.OpenScene(spec.OriginalPath, OpenSceneMode.Additive);
            int set = 0, added = 0;
            try
            {
                var olds = source.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<L.CameraOffsetZone>(true))
                    .Where(z => z.GetComponent<Collider>() != null).ToList();
                var pairs = new Dictionary<L.CameraOffsetZone, LevelZoneCameraModifier>();
                foreach (var old in olds)
                {
                    var zone = left.FirstOrDefault(z => z.transform.parent != null && Same(z.transform.parent, old.transform));
                    if (zone != null) { pairs[old] = zone; left.Remove(zone); }
                }
                foreach (var old in olds.Where(o => !pairs.ContainsKey(o)))
                {
                    Bounds b = WorldBounds(old.GetComponent<Collider>());
                    Vector3 at = b.center * Scale;
                    var zone = left.OrderBy(z => Vector3.Distance(z.transform.position, at)).FirstOrDefault();
                    if (zone != null)
                    {
                        left.Remove(zone);
                        Debug.Log("Camera zones: " + spec.ScenePath + ": the zone at " + zone.transform.position + " taken for the original at " + at);
                    }
                    else if (spec.HandPorted)
                    {
                        var go = new GameObject("CamZone");
                        SceneManager.MoveGameObjectToScene(go, scene);
                        go.transform.SetParent(roots.Select(r => r.GetComponentInChildren<Level>(true)).First(l => l != null).transform, false);
                        go.transform.position = at;
                        go.transform.rotation = Quaternion.identity;
                        zone = go.AddComponent<LevelZoneCameraModifier>();
                        zone.extentHPos = zone.extentHNeg = b.extents.z * Scale;
                        zone.extentVPos = zone.extentVNeg = b.extents.y * Scale;
                        added++;
                    }
                    else { Debug.LogWarning("Camera zones: " + spec.ScenePath + ": none for the original at " + at); continue; }
                    pairs[old] = zone;
                }
                foreach (var pair in pairs)
                {
                    float before = pair.Value.camDistance;
                    if (!spec.HandPorted && !pair.Value.setsOffset && Mathf.Abs(before - pair.Key.offset.magnitude * Scale) > 0.01f)
                        Debug.LogWarning("Camera zones: " + spec.ScenePath + ": pull-back had been changed by hand to " + before);
                    CopyOffset(pair.Key, pair.Value);
                    EditorUtility.SetDirty(pair.Value);
                    set++;
                    Debug.Log("Camera zones: " + spec.ScenePath + " " + pair.Value.transform.position + " offset " + pair.Value.offset + " speed " + pair.Value.speed + " active " + pair.Value.gameObject.activeInHierarchy);
                }
                // Copies made by hand of a converted zone.
                foreach (var z in left.ToList())
                {
                    var old = olds.FirstOrDefault(o => !z.setsOffset && z.camDistance > 0f && Mathf.Abs(z.camDistance - o.offset.magnitude * Scale) < 0.01f);
                    if (old == null) continue;
                    CopyOffset(old, z);
                    EditorUtility.SetDirty(z);
                    left.Remove(z);
                    set++;
                    Debug.Log("Camera zones: " + spec.ScenePath + ": copy at " + z.transform.position + " offset " + z.offset);
                }
            }
            finally { EditorSceneManager.CloseScene(source, true); }
            foreach (var z in left) Debug.LogWarning("Camera zones: " + spec.ScenePath + ": no original for the zone at " + z.transform.position);
            if (set == 0) continue;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Camera zones: " + spec.ScenePath + " saved: " + set + " set, " + added + " of them new");
        }
    }

    static T ZoneFromCollider<T>(GameObject host, string name, Quaternion rotation) where T : LevelZone
    {
        var col = host.GetComponent<Collider>();
        if (col == null) return null;
        Bounds b = WorldBounds(col);
        var go = new GameObject(name);
        go.transform.SetParent(host.transform, false);
        go.transform.position = b.center;
        go.transform.rotation = rotation;
        var zone = go.AddComponent<T>();
        Vector3 e = Quaternion.Inverse(rotation) * b.extents;
        float h = Mathf.Abs(e.z), v = Mathf.Abs(e.y);
        zone.extentHPos = zone.extentHNeg = h;
        zone.extentVPos = zone.extentVNeg = v;
        return zone;
    }

    static void ConvertRotators(Transform root, Report report)
    {
        foreach (var r in root.GetComponentsInChildren<L.rotateZ>(true))
        {
            Transform t = r.trans != null ? r.trans : r.transform;
            var rot = t.gameObject.AddComponent<LevelObjectRotator>();
            // The original turned about its own z; the remastered one turns about a world axis.
            rot.axis = t.forward;
            rot.speed = r.speed;
            rot.stateMask = EGameState.Play;
            Object.DestroyImmediate(r);
        }
    }

    // Spline platforms: KSpline on the Spline object (its control points become its only children,
    // in the original order), LevelObjectLineAttach on each follower, LineAttachTrigger on triggers.
    // The chasers (see ConvertChasers) follow splines too, but in their own way.
    static void ConvertSplines(Transform root, Dictionary<L.SplineFollow, LevelObjectChaser> chasers, Report report)
    {
        var attaches = new Dictionary<L.SplineFollow, LevelObjectLineAttach>();
        foreach (var f in root.GetComponentsInChildren<L.SplineFollow>(true))
        {
            if (chasers.ContainsKey(f)) continue;
            if (f.spline == null) { report.notes.Add("spline follower " + f.name + " has no spline"); continue; }
            // Objects inside a prefab instance (the original platform.prefab has the follower under
            // its spline) cannot be reparented, so the follower would stay under the spline, become a
            // control point and have its renderer hidden. Unpack such instances first.
            UnpackPrefabInstance(f.gameObject);
            UnpackPrefabInstance(f.spline.gameObject);
            KSpline line = MakeKSpline(f.spline, report);
            if (line == null) continue;
            // A follower under its spline would count as a control point.
            if (f.transform.IsChildOf(f.spline.transform))
                f.transform.SetParent(f.spline.transform.parent, true);
            var attach = f.gameObject.AddComponent<LevelObjectLineAttach>();
            attach.line = line;
            attach.t = Mathf.Clamp01(f.startT);
            float length = SplineLength(f.spline);
            // pathSpeed is in original units per second (10x the converted level's); the original
            // took sLength / pathSpeed per trip.
            float speed = Mathf.Abs(f.pathSpeed) * Scale;
            attach.moveTime = speed > 0.001f ? length / speed : (f.moveTime > 0 ? f.moveTime : 4f);
            attach.pauseTime = f.endHoldTime;
            attach.cycle = f.cycle && !f.pingPong;
            attach.pingPong = f.pingPong;
            attach.startFrozen = !f.onAtStart;
            attach.startState = f.pathSpeed < 0 ? LevelObjectLineAttach.MovePhase.MoveDown : LevelObjectLineAttach.MovePhase.MoveUp;
            if (!f.cycle && !f.pingPong) report.notes.Add("platform " + f.name + " moved once in the original; it now goes back and forth");
            if (f.buttons != null && f.buttons.Any(b => b != null)) report.needs["Button (starts a platform)"] = Get(report.needs, "Button (starts a platform)") + 1;
            attaches[f] = attach;
        }
        foreach (var trig in root.GetComponentsInChildren<L.TriggerSpline>(true))
        {
            LevelObjectLineAttach attach;
            LevelObjectChaser chaser;
            if (trig.target != null && chasers.TryGetValue(trig.target, out chaser))
            {
                var ct = trig.gameObject.AddComponent<LevelObjectChaseTrigger>();
                ct.chaser = chaser;
                ct.delay = trig.delay;
                chaser.waitForTrigger = !trig.target.onAtStart;
                foreach (var col in trig.GetComponents<Collider>()) col.isTrigger = true;
                Object.DestroyImmediate(trig);
                continue;
            }
            if (trig.target == null || !attaches.TryGetValue(trig.target, out attach))
            {
                report.notes.Add("spline trigger " + trig.name + " has no converted target");
                continue;
            }
            var lt = trig.gameObject.AddComponent<LineAttachTrigger>();
            lt.lineAttach = attach;
            lt.onceOnly = trig.onceOnly;
            lt.freezeOnExit = trig.stopOnExit;
            foreach (var col in trig.GetComponents<Collider>()) col.isTrigger = true;
            Object.DestroyImmediate(trig);
        }
        foreach (var f in attaches.Keys.Concat(chasers.Keys).ToList()) Object.DestroyImmediate(f);
        foreach (var p in root.GetComponentsInChildren<L.platform>(true)) Object.DestroyImmediate(p);
    }

    // Bad clouds: Chase (along a spline) and Chase2 (straight at the creature) become
    // LevelObjectChaser, and SetChaseSpeed its speed zones. Speeds and distances are in original
    // units; the catch-up is speed per distance, so it needs no scaling. Returns the spline
    // followers that are chasers.
    static Dictionary<L.SplineFollow, LevelObjectChaser> ConvertChasers(Transform root, Report report)
    {
        var followers = new Dictionary<L.SplineFollow, LevelObjectChaser>();
        var chasers = new Dictionary<L.Chase, LevelObjectChaser>();
        foreach (var c in root.GetComponentsInChildren<L.Chase>(true))
        {
            var f = c.GetComponent<L.SplineFollow>();
            if (f == null || f.spline == null) { report.problems.Add("chaser " + c.name + " has no spline"); continue; }
            UnpackPrefabInstance(f.gameObject);
            UnpackPrefabInstance(f.spline.gameObject);
            KSpline line = MakeKSpline(f.spline, report);
            if (line == null) { report.problems.Add("chaser " + c.name + ": its spline has too few points"); continue; }
            if (f.transform.IsChildOf(f.spline.transform)) f.transform.SetParent(f.spline.transform.parent, true);
            var chaser = AddChaser(c.gameObject, c.defaultSpeed, c.speedComp, c.distanceThreshold);
            chaser.line = line;
            chaser.turnAlongLine = f.animateRotation;
            // A bare marker that set off the speed zones (by its tag, monsta, which is not kept).
            Transform point = c.transform.Find("Col");
            if (point != null)
            {
                chaser.speedPoint = point;
                foreach (var col in point.GetComponents<Collider>()) Object.DestroyImmediate(col);
            }
            followers[f] = chaser;
            chasers[c] = chaser;
        }
        foreach (var z in root.GetComponentsInChildren<L.SetChaseSpeed>(true))
        {
            LevelObjectChaser chaser;
            if (z.chase == null || !chasers.TryGetValue(z.chase, out chaser)) { report.notes.Add("chase speed zone " + z.name + " has no chaser"); continue; }
            var zone = z.gameObject.AddComponent<LevelObjectChaseSpeed>();
            zone.chaser = chaser;
            zone.speed = z.newSpeed * Scale;
            zone.catchUp = z.newSpeedComp;
            foreach (var col in z.GetComponents<Collider>()) col.isTrigger = true;
            Object.DestroyImmediate(z);
        }
        foreach (var c in chasers.Keys.ToList()) Object.DestroyImmediate(c);
        int free = 0;
        foreach (var c in root.GetComponentsInChildren<L.Chase2>(true))
        {
            UnpackPrefabInstance(c.gameObject);
            AddChaser(c.gameObject, c.defaultSpeed, c.speedComp, c.distanceThreshold);
            Object.DestroyImmediate(c);
            free++;
        }
        if (chasers.Count > 0) report.notes.Add(chasers.Count + " bad cloud" + (chasers.Count > 1 ? "s" : "") + " chasing along a line");
        if (free > 0) report.notes.Add(free + " bad cloud" + (free > 1 ? "s" : "") + " flying straight at the creature");
        return followers;
    }

    static LevelObjectChaser AddChaser(GameObject go, float speed, float catchUp, float distance)
    {
        var chaser = go.AddComponent<LevelObjectChaser>();
        chaser.speed = speed * Scale;
        chaser.catchUp = catchUp;
        chaser.catchUpDistance = distance * Scale;
        chaser.stateMask = EGameState.Play;
        var rb = go.GetComponent<Rigidbody>();
        if (rb != null) { rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate; }
        // A rigidbody hears its children's triggers too, so a kill zone on the cloud itself would
        // also kill in the camera interest zone it carries. It goes on a child with its trigger.
        var kill = go.GetComponent<Killzone>();
        if (kill != null)
        {
            var child = new GameObject("KillZone");
            child.transform.SetParent(go.transform, false);
            foreach (var sphere in go.GetComponents<SphereCollider>())
            {
                var copy = child.AddComponent<SphereCollider>();
                copy.isTrigger = true;
                copy.center = sphere.center;
                copy.radius = sphere.radius;
                Object.DestroyImmediate(sphere);
            }
            child.AddComponent<Killzone>().deathType = kill.deathType;
            Object.DestroyImmediate(kill);
        }
        return chaser;
    }

    // ShatterBlast: floors the hammer smashes.
    static void ConvertShatters(Transform root, Report report)
    {
        int n = 0;
        foreach (var s in root.GetComponentsInChildren<L.ShatterBlast>(true))
        {
            UnpackPrefabInstance(s.gameObject);
            var shatter = s.gameObject.AddComponent<LevelObjectShatter>();
            shatter.whole = s.keyComponent;
            shatter.delay = s.delay;
            shatter.mainCollider = s.GetComponent<BoxCollider>();
            shatter.stateMask = EGameState.Play;
            if (s.keyComponent != null)
                foreach (Transform child in s.transform)
                {
                    var r = child.GetComponent<Renderer>();
                    if (r != null) r.enabled = child.gameObject == s.keyComponent;
                }
            // The prefab names its clip by an ID from Unity 4, which is lost: take it from the model.
            var anim = s.GetComponent<Animation>();
            if (anim != null && anim.clip == null)
            {
                AnimationClip clip = ShatterClip(s.transform);
                if (clip == null) report.problems.Add("no falling animation for " + s.name);
                else
                {
                    AnimationUtility.SetAnimationClips(anim, new[] { clip });
                    anim.clip = clip;
                    anim.playAutomatically = false;
                }
            }
            Object.DestroyImmediate(s);
            n++;
        }
        if (n > 0) report.notes.Add(n + " floor" + (n > 1 ? "s" : "") + " the hammer smashes");
    }

    const string ShatterModel = "Assets/Original/Local Assets/Models/World/H250.fbx";

    // The model's falling clip, if it moves this floor's fragments, from where they are.
    static AnimationClip ShatterClip(Transform floor)
    {
        foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(ShatterModel).OfType<AnimationClip>().Where(c => c.legacy && !c.name.StartsWith("__preview__")))
        {
            var bindings = AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(Transform)).ToList();
            int found = bindings.Select(b => b.path).Distinct().Count(path => path != "" && floor.Find(path) != null);
            Debug.Log("LevelConverter: shatter clip " + clip.name + " " + clip.length + " s moves " + found + " of " + floor.childCount
                + " parts; root curves " + bindings.Count(b => b.path == "") + "; "
                + string.Join(", ", bindings.Where(b => b.path.EndsWith("frag_01") && b.propertyName.StartsWith("m_LocalPosition"))
                    .Select(b => b.propertyName + " " + AnimationUtility.GetEditorCurve(clip, b).Evaluate(0f) + " to " + AnimationUtility.GetEditorCurve(clip, b).Evaluate(clip.length)))
                + "; saved at " + (floor.Find("H250_Dml__Dml__frag_01") != null ? floor.Find("H250_Dml__Dml__frag_01").localPosition.ToString("F3") : "none"));
            if (found > 0) return clip;
        }
        return null;
    }

    static void UnpackPrefabInstance(GameObject go)
    {
        if (!PrefabUtility.IsPartOfPrefabInstance(go)) return;
        GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
        if (root != null)
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
    }

    static int Get(SortedDictionary<string, int> d, string k) { int v; return d.TryGetValue(k, out v) ? v : 0; }

    static KSpline MakeKSpline(L.Spline spline, Report report)
    {
        var existing = spline.GetComponent<KSpline>();
        if (existing != null) return existing;
        var points = (spline.splinePoints ?? new Transform[0]).Where(p => p != null).ToList();
        if (points.Count < 2)
        {
            report.notes.Add("spline " + spline.name + " has fewer than two points");
            return null;
        }
        // Anything else under the spline object moves to its parent, then points go in order.
        foreach (Transform c in spline.transform.Cast<Transform>().ToList())
            if (!points.Contains(c)) c.SetParent(spline.transform.parent, true);
        for (int i = 0; i < points.Count; i++)
        {
            if (points[i].parent != spline.transform) points[i].SetParent(spline.transform, true);
            points[i].SetSiblingIndex(i);
        }
        if (spline.GetComponent<LineRenderer>() == null) spline.gameObject.AddComponent<LineRenderer>().enabled = false;
        var k = spline.gameObject.AddComponent<KSpline>();
        k.showLine = false;
        // The original's curve: its sampling (1 point per section is straight lines) and tangents.
        // Tangents come from the control points' local z scale, which the 0.1 level scale leaves as
        // it was, so they shrink with Scale here to keep the curve's shape.
        k.pointsPerSection = Mathf.Max(1, spline.pointsPerSection);
        k.tangentScale = spline.tangentScale * Scale;
        k.rebuildCurve = spline.rebuildCurve;
        k.rebuildPoints = spline.rebuildPoints > 1 ? spline.rebuildPoints : 32;
        return k;
    }

    // Length of the original's curve (Spline.WriteLUT then GetLength) at the converted level's
    // scale: positions are already 0.1 scale, tangents are scaled to match.
    static float SplineLength(L.Spline spline)
    {
        var pts = (spline.splinePoints ?? new Transform[0]).Where(p => p != null).ToArray();
        int perSection = Mathf.Max(1, spline.pointsPerSection);
        float tangentScale = spline.tangentScale * Scale;
        float len = 0;
        Vector3 prev = pts.Length > 0 ? pts[0].position : Vector3.zero;
        for (int seg = 0; seg < pts.Length - 1; seg++)
        {
            Vector3 p0 = pts[seg].position, p1 = pts[seg + 1].position;
            Vector3 m0 = pts[seg].forward * pts[seg].localScale.z * tangentScale;
            Vector3 m1 = pts[seg + 1].forward * pts[seg + 1].localScale.z * tangentScale;
            for (int i = 1; i <= perSection; i++)
            {
                float t = (float)i / perSection, t2 = t * t, t3 = t2 * t;
                Vector3 p = (2 * t3 - 3 * t2 + 1) * p0 + (t3 - 2 * t2 + t) * m0 + (-2 * t3 + 3 * t2) * p1 + (t3 - t2) * m1;
                len += Vector3.Distance(prev, p);
                prev = p;
            }
        }
        return len;
    }

    // Jet streams: the original pushed along its up axis over lngth, wdth to each side, in its own
    // units whatever the object's scale (some sit under a platform's scaled cube).
    static void ConvertJetstreams(Transform root, Report report)
    {
        foreach (var j in root.GetComponentsInChildren<L.Jetstream>(true))
        {
            var go = new GameObject("Wind");
            go.transform.SetParent(j.transform, false);
            Vector3 dir = j.transform.up;
            Vector3 side = Vector3.Cross(Vector3.right, dir).sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.right, dir) : Vector3.up;
            go.transform.rotation = Quaternion.LookRotation(dir, side);
            var stream = go.AddComponent<LevelZoneJetStream>();
            stream.extentHPos = j.lngth * Scale;
            stream.extentHNeg = 0f;
            stream.extentVPos = stream.extentVNeg = j.wdth * Scale;
            stream.lift = j.JetForce / LevelZoneJetStream.OriginalWeight;
            stream.steamPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(JetStreamSteamPrefab);
            // The original's 'on' was only its live state: a stream without buttons was always on.
            if (j.buttons != null && j.buttons.Any(b => b != null)) report.needs["Button (switches wind)"] = Get(report.needs, "Button (switches wind)") + 1;
            Object.DestroyImmediate(j);
        }
    }

    // Line widths are in world units, so the level's 0.1 scale did not shrink them.
    static void ScaleLines(Transform root)
    {
        foreach (var line in root.GetComponentsInChildren<LineRenderer>(true)) line.widthMultiplier *= Scale;
    }

    // Builds the jet streams' steam from the original JetStream prefab's particle emitter (removed
    // from Unity in 2018.3; the values are from the 2019 baseline), at a tenth of its size.
    //   -executeMethod LevelConverter.MakeJetStreamSteamPrefabFromCommandLine
    public static void MakeJetStreamSteamPrefabFromCommandLine()
    {
        var go = new GameObject("JetStreamSteam");
        var steam = go.AddComponent<ParticleSystem>();
        var main = steam.main;
        main.loop = true;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.7f);
        main.startSpeed = 0f; // given below, with its random part
        main.startSize = 25f * Scale;
        main.startColor = Color.white;
        main.gravityModifier = 0f;
        main.maxParticles = 100;

        var emission = steam.emission;
        emission.rateOverTime = 100f;

        var shape = steam.shape;
        shape.shapeType = ParticleSystemShapeType.Circle; // flat across the stream, which blows along z
        shape.radius = 10f * Scale;
        shape.radiusThickness = 1f;

        var velocity = steam.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        float spread = 25f * Scale, speed = 250f * Scale;
        velocity.x = new ParticleSystem.MinMaxCurve(-spread, spread);
        velocity.y = new ParticleSystem.MinMaxCurve(-spread, spread);
        velocity.z = new ParticleSystem.MinMaxCurve(speed - spread, speed + spread);

        var colour = steam.colorOverLifetime;
        colour.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] {
                new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0x85 / 255f, 0.25f), new GradientAlphaKey(0x5E / 255f, 0.5f),
                new GradientAlphaKey(0x17 / 255f, 0.75f), new GradientAlphaKey(0f, 1f)
            });
        colour.color = gradient;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Original/Local Assets/Materials/jet.mat");
        renderer.maxParticleSize = 0.25f;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        PrefabUtility.SaveAsPrefabAsset(go, JetStreamSteamPrefab);
        Object.DestroyImmediate(go);
        Debug.Log("Made " + JetStreamSteamPrefab);
    }

    // Windmills. The original's Windmill script (taken off the prefab in 2018, when the blades got a
    // plain spinner) pushed a koboto flying a propeller along the blades' axis: from the hub out to
    // lngth 200, up to wdth 70 off the axis (original units), on from the start. Only the push along
    // the level counted, so a windmill turned to face the camera pushed nothing. The original prefab
    // stood turned +90 degrees about Y, the 2018 one -90: a windmill that kept the prefab's turn gets
    // the original's back.
    static int AddWindmillWind(Transform root, Report report)
    {
        int added = 0;
        foreach (var t in root.GetComponentsInChildren<Transform>(true).ToList())
        {
            if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) continue;
            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) != WindmillPrefab) continue;
            if (t.GetComponentInChildren<LevelZoneWind>(true) != null) continue;
            Transform blades = t.Find("windmill_propeller");
            if (blades == null) { report.problems.Add("windmill " + t.name + " has no blades"); continue; }
            var mods = PrefabUtility.GetPropertyModifications(t.gameObject) ?? new PropertyModification[0];
            var sourceTransform = PrefabUtility.GetCorrespondingObjectFromSource(t);
            bool ownTurn = mods.Any(m => m.target == sourceTransform && (m.propertyPath == "m_LocalRotation.y" || m.propertyPath == "m_LocalRotation.w"));
            if (!ownTurn) t.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Vector3 dir = Vector3.ProjectOnPlane(blades.right, Vector3.right); // Windmill.js pushed along the blades' right
            if (dir.magnitude < 0.5f) { report.notes.Add("windmill " + t.name + " faces the camera: no wind, as in the original"); continue; }
            dir.Normalize();

            var wind = Instantiate(WindmillWindPrefab, t);
            wind.transform.position = blades.position;
            wind.transform.rotation = Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up);
            var zone = wind.GetComponent<LevelZoneWind>();
            zone.extentHPos = 200f * Scale;
            zone.extentHNeg = 0f;
            zone.extentVPos = zone.extentVNeg = 70f * Scale;
            // The particles scale with their own transform only: make them travel the zone's length.
            var main = wind.GetComponent<ParticleSystem>().main;
            main.startLifetime = zone.extentHPos / (main.startSpeed.constant * wind.transform.localScale.z);
            added++;
        }
        if (added > 0) report.notes.Add(added + " windmill wind zones (propeller and parachute)");
        return added;
    }

    // Camera interest zones: the original's Interest (on the InterestZone prefab and on its own) becomes
    // LevelObjectInterest on the same object, keeping its trigger and its enter and exit switches.
    // (ZoneOfInterest, which steered the camera's InterestingObjects, did nothing in the original.)
    static int ConvertInterest(Transform root, Report report)
    {
        int n = 0;
        foreach (var old in root.GetComponentsInChildren<L.Interest>(true))
        {
            UnpackPrefabInstance(old.gameObject);
            var go = old.gameObject;
            var zone = go.GetComponent<LevelObjectInterest>();
            if (zone == null) zone = go.AddComponent<LevelObjectInterest>();
            zone.enter = old.enter;
            zone.exit = old.exit;
            zone.stateMask = EGameState.Play;
            Object.DestroyImmediate(old);
            if (go.GetComponent<Collider>() == null || !go.GetComponent<Collider>().isTrigger)
                report.notes.Add("interest on " + go.name + " has no trigger, so a creature never sets it off (nor in the original)");
            n++;
        }
        if (n > 0) report.notes.Add(n + " camera interest zones");
        return n;
    }

    // Turns the saved levels' Interest into LevelObjectInterest (see ConvertInterest). Keeps hand edits.
    //   -executeMethod LevelConverter.InterestZonesFromCommandLine
    public static void InterestZonesFromCommandLine()
    {
        var log = new StringBuilder("Interest zones:\n");
        int total = 0;
        foreach (var spec in Levels)
        {
            if (!File.Exists(spec.ScenePath)) continue;
            var scene = EditorSceneManager.OpenScene(spec.ScenePath);
            var report = new Report();
            int n = 0;
            foreach (var go in scene.GetRootGameObjects()) n += ConvertInterest(go.transform, report);
            if (n == 0) continue;
            total += n;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("  " + spec.ScenePath + ": " + n);
        }
        log.AppendLine("  total " + total);
        Debug.Log(log);
    }

    // Copies World 1 level 10's windmill wind (zone and particles) to WindmillWindPrefab.
    //   -executeMethod LevelConverter.MakeWindmillWindPrefabFromCommandLine
    public static void MakeWindmillWindPrefabFromCommandLine()
    {
        EditorSceneManager.OpenScene("Assets/Remastered/Scenes/World1/Level10.unity");
        var source = Object.FindObjectsByType<LevelZoneWind>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(w => w.GetComponent<ParticleSystem>() != null)
            .OrderBy(w => Quaternion.Angle(w.transform.localRotation, Quaternion.identity)).First();
        var copy = Object.Instantiate(source.gameObject);
        copy.name = "WindmillWind";
        copy.transform.localPosition = Vector3.zero;
        copy.transform.localRotation = Quaternion.identity;
        copy.transform.localScale = source.transform.localScale;
        PrefabUtility.SaveAsPrefabAsset(copy, WindmillWindPrefab);
        Object.DestroyImmediate(copy);
        Debug.Log("WindmillWind prefab from " + source.name + " under " + source.transform.parent.name);
    }

    // Adds windmill wind (see AddWindmillWind) to the saved levels.
    //   -executeMethod LevelConverter.WindmillWindFromCommandLine
    public static void WindmillWindFromCommandLine()
    {
        var log = new StringBuilder("Windmill wind:\n");
        foreach (var spec in Levels)
        {
            if (!File.Exists(spec.ScenePath)) continue;
            if (!File.ReadAllText(spec.ScenePath).Contains(AssetDatabase.AssetPathToGUID(WindmillPrefab))) continue;
            var scene = EditorSceneManager.OpenScene(spec.ScenePath);
            var level = Object.FindFirstObjectByType<Level>(FindObjectsInactive.Include);
            if (level == null) { log.AppendLine("  " + spec.ScenePath + ": no Level"); continue; }
            if (Object.FindObjectsByType<LevelZoneWind>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(w => w.GetComponent<ParticleSystem>() != null))
            { log.AppendLine("  " + spec.ScenePath + ": has windmill wind already"); continue; }
            var report = new Report();
            int n = 0;
            foreach (var go in scene.GetRootGameObjects()) n += AddWindmillWind(go.transform, report);
            log.AppendLine("  " + spec.ScenePath + ": " + n + " added; " + string.Join("; ", report.notes.Concat(report.problems)));
            if (n == 0) continue;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        Debug.Log(log);
    }

    // World bounds from the level's solid colliders, the spawn points and the house, with room above.
    static void AddWorldBounds(Transform root, Level level, Transform house, Report report)
    {
        bool any = false;
        Bounds b = new Bounds();
        System.Action<Bounds> add = x => { if (!any) { b = x; any = true; } else b.Encapsulate(x); };
        foreach (var col in root.GetComponentsInChildren<Collider>(true))
        {
            if (col.isTrigger || !col.gameObject.activeInHierarchy) continue;
            Bounds cb = WorldBounds(col);
            if (cb.size.z > 2000f || cb.size.y > 2000f) continue; // backdrops
            add(cb);
        }
        foreach (var s in level.kobotoSpawnInfo) add(new Bounds(s.spawnPoint.position, Vector3.one));
        if (house != null) add(new Bounds(house.position, Vector3.one * 2));
        if (!any) { report.problems.Add("no colliders for the world bounds"); return; }
        var go = new GameObject("WorldBounds");
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3(0, b.center.y, b.center.z);
        go.transform.rotation = Quaternion.identity;
        var zone = go.AddComponent<LevelZoneWorld>();
        zone.extentHPos = zone.extentHNeg = b.extents.z + 10f;
        zone.extentVNeg = b.extents.y + 10f;
        zone.extentVPos = b.extents.y + 30f;
    }

    // Intro: the camera travels from the house to the first spawn point, as in levels 1-10.
    static void AddIntroCam(Transform root, Level level, Transform house, Report report)
    {
        var intro = Instantiate(IntroCamPrefab, root);
        intro.transform.localPosition = Vector3.zero;
        intro.transform.localRotation = Quaternion.identity;
        intro.transform.localScale = Vector3.one;
        if (house == null || level.kobotoSpawnInfo.Length == 0) return;
        // The intro camera looks along -x, tilted down 11 degrees (the same view as the game camera).
        // The original ended its intro at CameraSettings.Distance, 400 original units = 40 m out;
        // levels 1-10 put the path 25-50 m out. Raise the path so the target is in the middle of the view.
        const float IntroDistance = 40f, Tilt = 11f;
        Vector3 offset = new Vector3(Mathf.Cos(Tilt * Mathf.Deg2Rad), Mathf.Sin(Tilt * Mathf.Deg2Rad), 0f) * IntroDistance;
        Vector3 start = house.position + offset;
        Vector3 end = level.kobotoSpawnInfo[0].spawnPoint.position + offset;
        var spline = intro.GetComponentInChildren<KSpline>(true);
        if (spline == null) { report.problems.Add("IntroCam prefab has no KSpline"); return; }
        Transform s = spline.transform.Find("splinePointStart"), m = spline.transform.Find("splinePointMiddle0"), e = spline.transform.Find("splinePointEnd");
        if (s == null || m == null || e == null) { report.problems.Add("IntroCam path points not found"); return; }
        s.position = start;
        e.position = end;
        m.position = Vector3.Lerp(start, end, 0.5f) + Vector3.up * 4f;
        Vector3 dir = (end - start).sqrMagnitude > 0.01f ? (end - start).normalized : Vector3.forward;
        foreach (var p in new[] { s, m, e }) p.rotation = Quaternion.LookRotation(dir, Vector3.up);
    }

    // Legacy components that are left: classified for the report.
    static void Survey(Transform root, Report report)
    {
        var counts = new Dictionary<string, int>();
        foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null) continue;
            var type = mb.GetType();
            if (type.Namespace != "Kubrik.Legacy") continue;
            string n = type.Name;
            counts[n] = (counts.ContainsKey(n) ? counts[n] : 0) + 1;
        }
        foreach (var kv in counts)
        {
            if (Converted.Contains(kv.Key) || Covered.Contains(kv.Key)) continue;
            if (Presentation.Contains(kv.Key)) report.presentation[kv.Key] = kv.Value;
            else report.needs[kv.Key] = kv.Value;
        }
        // Creatures whose prefab exists are fine; list the types in the notes.
        var missing = root.GetComponentsInChildren<Transform>(true).Count(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0);
        if (missing > 0) report.notes.Add(missing + " objects with missing scripts");
    }

    // ---------------------------------------------------------------- reports

    static void WriteLevelReport(Report r)
    {
        Directory.CreateDirectory(ReportFolder);
        var sb = new StringBuilder();
        sb.AppendLine("number: " + r.spec.number);
        sb.AppendLine("original: " + r.spec.original);
        sb.AppendLine("scene: " + r.spec.ScenePath);
        sb.AppendLine("status: " + r.Status);
        sb.AppendLine("creatures: " + string.Join(", ", r.creatures));
        sb.AppendLine("tools: " + string.Join(", ", r.tools));
        sb.AppendLine("needs: " + string.Join(", ", r.needs.Select(kv => kv.Key + (kv.Value > 1 ? " x" + kv.Value : ""))));
        sb.AppendLine("presentation: " + string.Join(", ", r.presentation.Select(kv => kv.Key + (kv.Value > 1 ? " x" + kv.Value : ""))));
        sb.AppendLine("problems: " + string.Join("; ", r.problems));
        sb.AppendLine("notes: " + string.Join("; ", r.notes));
        File.WriteAllText(Path.Combine(ReportFolder, string.Format("Level{0:00}.txt", r.spec.number)), sb.ToString());
    }

    public static void WriteReportDoc()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# 10 — Level conversion report");
        sb.AppendLine();
        sb.AppendLine("Generated by `LevelConverter` (*Koboto ▸ Levels*) from `Docs/level-conversion/LevelNN.txt`; do not edit by hand. Levels 1–10 were ported by hand and are not converted. See doc 07, Stage 4.");
        sb.AppendLine();
        sb.AppendLine("**Status**: *ready* = everything gameplay-relevant was converted (it may still need tuning); *needs mechanics* = original components with no remastered version yet, listed under Needs; *broken* = the conversion hit a problem.");
        sb.AppendLine();
        sb.AppendLine("| # | W-S | Original | Status | Creatures | Tools | Needs | Presentation only | Problems and notes |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
        int ready = 0, needs = 0, broken = 0;
        foreach (var spec in Levels)
        {
            string file = Path.Combine(ReportFolder, string.Format("Level{0:00}.txt", spec.number));
            if (spec.HandPorted)
            {
                sb.AppendLine(string.Format("| {0} | {1}-{2} | `{3}` | ported by hand | | | | | |", spec.number, spec.world, spec.slot, spec.original));
                continue;
            }
            if (!File.Exists(file))
            {
                sb.AppendLine(string.Format("| {0} | {1}-{2} | `{3}` | not converted | | | | | |", spec.number, spec.world, spec.slot, spec.original));
                continue;
            }
            var d = File.ReadAllLines(file).Where(l => l.Contains(": ")).ToDictionary(l => l.Substring(0, l.IndexOf(": ")), l => l.Substring(l.IndexOf(": ") + 2));
            string status = d.ContainsKey("status") ? d["status"] : "?";
            if (status == "ready") ready++; else if (status == "broken") broken++; else needs++;
            string pn = string.Join("; ", new[] { d.ContainsKey("problems") ? d["problems"] : "", d.ContainsKey("notes") ? d["notes"] : "" }.Where(x => x.Length > 0));
            sb.AppendLine(string.Format("| {0} | {1}-{2} | `{3}` | {4} | {5} | {6} | {7} | {8} | {9} |", spec.number, spec.world, spec.slot, spec.original,
                status == "ready" ? "**ready**" : status, Cell(d, "creatures"), Cell(d, "tools"), Cell(d, "needs"), Cell(d, "presentation"), pn.Replace("|", "/")));
        }
        sb.AppendLine();
        sb.AppendLine(string.Format("Converted: {0} ready, {1} need mechanics, {2} broken.", ready, needs, broken));
        File.WriteAllText(ReportDoc, sb.ToString());
    }

    static string Cell(Dictionary<string, string> d, string k) { return d.ContainsKey(k) ? d[k].Replace("|", "/") : ""; }

    // ---------------------------------------------------------------- helpers

    static GameObject Instantiate(string prefabPath, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) throw new System.Exception("prefab not found: " + prefabPath);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    static void CopyLocal(Transform from, Transform to)
    {
        to.localPosition = from.localPosition;
        to.localRotation = from.localRotation;
        to.localScale = from.localScale;
    }

    static Bounds WorldBounds(Collider col)
    {
        // Inactive colliders report empty bounds; work from the shape instead.
        if (col.enabled && col.gameObject.activeInHierarchy && col.bounds.size != Vector3.zero) return col.bounds;
        var box = col as BoxCollider;
        if (box != null) return TransformBounds(col.transform, new Bounds(box.center, box.size));
        var mc = col as MeshCollider;
        if (mc != null && mc.sharedMesh != null) return TransformBounds(col.transform, mc.sharedMesh.bounds);
        var r = col.GetComponent<Renderer>();
        return r != null ? r.bounds : new Bounds(col.transform.position, Vector3.zero);
    }

    static Bounds TransformBounds(Transform t, Bounds local)
    {
        var b = new Bounds(t.TransformPoint(local.center), Vector3.zero);
        Vector3 e = local.extents;
        for (int i = 0; i < 8; i++)
            b.Encapsulate(t.TransformPoint(local.center + Vector3.Scale(e, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1))));
        return b;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static void AddToBuildSettings(string path)
    {
        // Converting again makes a new scene asset with a new GUID, so an existing entry is
        // replaced in place (same position) to keep its GUID current.
        var scenes = EditorBuildSettings.scenes.ToList();
        var entry = new EditorBuildSettingsScene(path, true);
        int i = scenes.FindIndex(s => s.path == path);
        if (i >= 0) scenes[i] = entry; else scenes.Add(entry);
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
