using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using L = Kubrik.Legacy;

// Builds Scenes/WorldSelect.unity from the original world select screen (Original/Scenes/3-Ed/
// worldSelectScreen.unity), never touching the original:
//   1. copies the scene text, pointing World 2's snow-globe model at the FBX conversion already in
//      the repo (World 1 and World 3's models, world1_fbx/world2_fbx, were exported from the Maya
//      files with the Maya files' GUIDs and sub-asset IDs, so their references resolve as they are);
//   2. removes the original .js components (missing scripts), the unfinished trophy room, the
//      disabled tap planes and the legacy snow-globe emitter;
//   3. adds WorldSelect to the camera and CloudDrift to the clouds, filled in from the original
//      WorldLoader / WorldSelectScreen / CloudSplashScreen values;
//   4. makes the worlds' faces blink (FaceBlink) and puts the snow back in the globe (SnowGlobe);
//   5. adds the scene to the build list after Main.
// Re-running starts again from the original.
// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod WorldSelectSetupTool.SetUp
public static class WorldSelectSetupTool
{
    const string SourcePath = "Assets/Original/Scenes/3-Ed/worldSelectScreen.unity";
    const string ScenePath = "Assets/Remastered/Scenes/WorldSelect.unity";
    const string SnowMaterialPath = "Assets/Remastered/Materials/SnowGlobeFlakes.mat";
    const string MainScenePath = "Assets/Remastered/Scenes/Main.unity";

    // world3.mb (snow globe) -> world3_fbx.fbx: mesh "world3" 4300044 -> 4300000, clip 7400000.
    const string World3MayaGuid = "d3681bdbbfc244f53aadadb3f91c67fd";
    const string World3FbxGuid = "44f51c86127b9a74daee5c47b4b02d15";

    static readonly string[] Unused = {
        "Plane1", "Plane2", "Plane3",   // disabled tap targets (WorldLoader copies)
        "trophyPlacement", "Cube",      // trophy room stop (never finished; TrophyLoader)
        "Directional light5",           // trophy room light
        "GameObject",                   // legacy particle snow, removed in Unity 2018.3 (see AddSnow)
    };

    [MenuItem("Koboto/World Select/Set Up World Select Scene")]
    public static void SetUp()
    {
        CopyScene();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        foreach (var root in scene.GetRootGameObjects())
        {
            if (Unused.Contains(root.name))
            {
                Object.DestroyImmediate(root);
                continue;
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                // The original scripts, which load as classes that only hold their data.
                foreach (var old in t.GetComponents<MonoBehaviour>())
                    if (old != null && old.GetType().Namespace == "Kubrik.Legacy") Object.DestroyImmediate(old);
            }
        }

        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
        System.Func<string, Transform> find = name =>
        {
            var t = all.FirstOrDefault(x => x != null && x.name == name);
            if (t == null) throw new System.Exception("WorldSelectSetup: no '" + name + "' in " + SourcePath);
            return t;
        };
        System.Func<Transform, Animation> animIn = p => p.GetComponentsInChildren<Animation>(true).FirstOrDefault();

        var camera = find("Main Camera");
        var ws = camera.GetComponent<WorldSelect>() ?? camera.gameObject.AddComponent<WorldSelect>();

        // From the original WorldLoaders: screen order is World 1 (w1Placement), World 2, the snow
        // globe (w3Placement), World 3 (w2Placement). Unity 4 lit surfaces at twice the light
        // intensity, so the original's unlocked 0.45 becomes 0.9.
        var light1 = find("Directional light1").GetComponent<Light>();
        ws.worlds = new[]
        {
            Slot(1, find("w1Placement"), animIn, light1, null, light1.intensity, null),
            Slot(2, find("w3Placement"), animIn, find("Directional light3").GetComponent<Light>(),
                 find("Directional light4").GetComponent<Light>(), 0.9f, find("w2Lock").GetComponent<Renderer>()),
            Slot(3, find("w2Placement"), animIn, find("Directional light2").GetComponent<Light>(), null, 0.9f,
                 find("w3Lock").GetComponent<Renderer>()),
        };
        // The globe's own bounce shrinks it to a hundredth: its FBX conversion left the clip in other
        // units than the mesh. World 1's is the same bounce at the right size.
        var globe = ws.worlds[1].anim;
        globe.RemoveClip(globe.clip);
        globe.clip = ws.worlds[0].anim.clip;
        globe.AddClip(globe.clip, globe.clip.name);

        ws.snapSpeed = 7f;
        ws.arrowSound = find("kobotosound").GetComponent<AudioSource>();
        ws.chooseSound = find("startSound").GetComponent<AudioSource>();
        ws.music = camera.GetComponent<AudioSource>();
        if (ws.music != null)
        {
            ws.music.loop = true;
            ws.music.playOnAwake = true;
        }

        // CloudSplashScreen values: speed 15, wrap -400..1100; three drift along z, the one at the
        // cloud group's origin along x.
        foreach (var cloud in all.Where(t => t != null && t.name == "CloudFrontEnd"))
        {
            var drift = cloud.GetComponent<CloudDrift>() ?? cloud.gameObject.AddComponent<CloudDrift>();
            drift.speed = 15f;
            drift.min = -400f;
            drift.max = 1100f;
            drift.alongZ = cloud.localPosition != Vector3.zero;
        }

        // The original was framed for 3:2 iPhone screens: widen the backdrop (a plane on the
        // camera) so 16:9 and wider screens show no edges.
        var backdrop = camera.Find("Plane");
        if (backdrop != null)
        {
            Vector3 x = backdrop.localRotation * Vector3.right;
            Vector3 z = backdrop.localRotation * Vector3.forward;
            Vector3 s = backdrop.localScale;
            if (Mathf.Abs(x.x) > Mathf.Abs(z.x)) s.x *= 1.6f; else s.z *= 1.6f;
            backdrop.localScale = s;
        }

        AddFacesAndSnow(scene, ws);
        PlaceLockedSigns(ws);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddToBuild();
        Debug.Log("WorldSelectSetup: wrote " + ScenePath);
    }

    // Gives the scene as it is now its blinking faces and snow, keeping any changes made by hand.
    [MenuItem("Koboto/World Select/Add Blinking Faces And Snow")]
    public static void AddFacesAndSnowToScene()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        AddFacesAndSnow(scene, Object.FindAnyObjectByType<WorldSelect>());
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // Redraws the scene's "LOCKED" signs, keeping any other changes made by hand.
    [MenuItem("Koboto/World Select/Place Locked Signs")]
    public static void PlaceLockedSignsInScene()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        PlaceLockedSigns(Object.FindAnyObjectByType<WorldSelect>());
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // The original's signs were small text in Unity's default font, stretched until it blurred, and hung
    // by their top left corners beside the worlds. These are in the game's font, drawn large, and
    // centred on each world's dark shape, keeping the original's slant.
    static void PlaceLockedSigns(WorldSelect ws)
    {
        PlaceLockedSign(ws.worlds.First(w => w.worldNumber == 2), new Vector3(0f, -4f, 250f), 105f);
        PlaceLockedSign(ws.worlds.First(w => w.worldNumber == 3), new Vector3(0f, 27f, 503f), 80f);
    }

    static void PlaceLockedSign(WorldSelect.WorldSlot slot, Vector3 middle, float width)
    {
        var text = slot.lockSign.GetComponent<TextMesh>();
        text.font = Resources.Load<Font>("Fonts/AristaLarge");
        slot.lockSign.sharedMaterial = text.font.material;
        slot.lockSign.sortingOrder = 1; // over the globe's glass
        text.fontSize = 200;
        text.characterSize = 1f;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;

        Transform t = slot.lockSign.transform;
        Quaternion slant = t.rotation;
        t.position = middle;
        t.localScale = Vector3.one;
        t.rotation = Quaternion.identity;
        text.characterSize = width / slot.lockSign.bounds.size.x;
        t.rotation = slant;
        Debug.Log("WorldSelectSetup: sign " + slot.worldNumber + " character size " + text.characterSize + " bounds " + slot.lockSign.bounds);
    }

    static void AddFacesAndSnow(UnityEngine.SceneManagement.Scene scene, WorldSelect ws)
    {
        var renderers = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Renderer>(true)).ToList();
        foreach (var r in renderers)
            foreach (var old in r.GetComponents<FaceBlink>()) Object.DestroyImmediate(old);

        var source = EditorSceneManager.OpenScene(SourcePath, OpenSceneMode.Additive);
        try
        {
            foreach (var face in source.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<L.Anibox>(true)))
            {
                var at = renderers.FirstOrDefault(r => PathOf(r.transform) == PathOf(face.transform));
                var blink = at != null ? FaceBlink.Add(at.gameObject, face.faceimation) : null;
                Debug.Log("WorldSelectSetup: face " + PathOf(face.transform) + " material " + face.faceimation.materialId
                          + (blink != null ? " blinks" : " NOT ADDED"));
            }
        }
        finally { EditorSceneManager.CloseScene(source, true); }

        AddSnow(ws.worlds.First(w => w.worldNumber == 2));
    }

    static string PathOf(Transform t)
    {
        return t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }

    // The globe's flakes. The particle system only draws them: SnowGlobe moves them.
    static void AddSnow(WorldSelect.WorldSlot slot)
    {
        if (slot.snow != null) Object.DestroyImmediate(slot.snow.gameObject);
        var go = new GameObject("Snow");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, slot.placement.gameObject.scene);
        go.transform.position = slot.placement.position;

        var system = go.AddComponent<ParticleSystem>();
        var main = system.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.maxParticles = 1000;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;

        var draw = go.GetComponent<ParticleSystemRenderer>();
        draw.sharedMaterial = SnowMaterial();
        draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        draw.receiveShadows = false;
        draw.maxParticleSize = 0.25f;

        slot.snow = go.AddComponent<SnowGlobe>();
    }

    static Material SnowMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(SnowMaterialPath);
        if (mat != null) return mat;
        var original = AssetDatabase.LoadAssetAtPath<Material>("Assets/Original/Local Assets/Materials/snowFlake.mat");
        mat = new Material(Shader.Find("Koboto/SnowGlobeFlakes")) { mainTexture = original.mainTexture };
        AssetDatabase.CreateAsset(mat, SnowMaterialPath);
        return mat;
    }

    static WorldSelect.WorldSlot Slot(int number, Transform placement, System.Func<Transform, Animation> animIn,
                                      Light light, Light snow, float lit, Renderer lockSign)
    {
        return new WorldSelect.WorldSlot
        {
            worldNumber = number,
            placement = placement,
            anim = animIn(placement),
            worldLight = light,
            snowLight = snow,
            litIntensity = lit,
            lockSign = lockSign,
        };
    }

    static void CopyScene()
    {
        string text = File.ReadAllText(SourcePath);
        text = text.Replace("fileID: 4300044, guid: " + World3MayaGuid, "fileID: 4300000, guid: " + World3FbxGuid)
                   .Replace("fileID: 4300046, guid: " + World3MayaGuid, "fileID: 4300002, guid: " + World3FbxGuid)
                   .Replace("fileID: 7400000, guid: " + World3MayaGuid, "fileID: 7400000, guid: " + World3FbxGuid);
        File.WriteAllText(ScenePath, text);
        AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
    }

    static void AddToBuild()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
        int main = scenes.FindIndex(s => s.path == MainScenePath);
        scenes.Insert(main >= 0 ? main + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
