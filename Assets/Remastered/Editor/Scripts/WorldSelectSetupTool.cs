using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds Scenes/WorldSelect.unity from the original world select screen (Original/Scenes/3-Ed/
// worldSelectScreen.unity), never touching the original:
//   1. copies the scene text, pointing World 2's snow-globe model at the FBX conversion already in
//      the repo (World 1 and World 3's models, world1_fbx/world2_fbx, were exported from the Maya
//      files with the Maya files' GUIDs and sub-asset IDs, so their references resolve as they are);
//   2. removes the original .js components (missing scripts), the unfinished trophy room, the
//      disabled tap planes and the legacy snow-globe emitter;
//   3. adds WorldSelect to the camera and CloudDrift to the clouds, filled in from the original
//      WorldLoader / WorldSelectScreen / CloudSplashScreen values;
//   4. adds the scene to the build list after Main.
// Re-running starts again from the original.
// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod WorldSelectSetupTool.SetUp
public static class WorldSelectSetupTool
{
    const string SourcePath = "Assets/Original/Scenes/3-Ed/worldSelectScreen.unity";
    const string ScenePath = "Assets/Remastered/Scenes/WorldSelect.unity";
    const string MainScenePath = "Assets/Remastered/Scenes/Main.unity";

    // world3.mb (snow globe) -> world3_fbx.fbx: mesh "world3" 4300044 -> 4300000, clip 7400000.
    const string World3MayaGuid = "d3681bdbbfc244f53aadadb3f91c67fd";
    const string World3FbxGuid = "44f51c86127b9a74daee5c47b4b02d15";

    static readonly string[] Unused = {
        "Plane1", "Plane2", "Plane3",   // disabled tap targets (WorldLoader copies)
        "trophyPlacement", "Cube",      // trophy room stop (never finished; TrophyLoader)
        "Directional light5",           // trophy room light
        "GameObject",                   // legacy particle snow (SnowGlobe), removed in Unity 2018.3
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

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddToBuild();
        Debug.Log("WorldSelectSetup: wrote " + ScenePath);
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
