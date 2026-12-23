using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Boots the game from Main, loads each World 1 level through AppController the way the menu does,
// and lets it run for a few seconds. Any error or exception logged during that time fails the test.
// Also logs, per level, how many renderers have no mesh and how many objects carry missing scripts,
// so asset recovery can be tracked ("[LevelSmoke]" lines in the test log).
//
// Run from the command line (editor closed):
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter LevelSmokeTests -testResults <results.xml> -logFile <log>
//
// Note: ProgressManager creates its save file under Application.persistentDataPath if none exists.
public class LevelSmokeTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float LoadTimeout = 30f;
    const float RunSeconds = 4f;

    static readonly int[] World1Levels = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };

    // The world map numbers its houses (LevelSelector) in hierarchy order and gives house i the i-th
    // live level, so it needs one per live level, in GameData's order, each named after its level's
    // scene. No leftover original LevelSelectButton objects should still be showing.
    // Koboto > Map > Add World N houses for live levels (MapHouseTool) fixes a failure here.
    [Test]
    public void MapHasAHouseForEveryLiveLevel([Values(1, 2, 3)] int world)
    {
        EditorSceneManager.OpenScene(MapHouseTool.MapScene(world));
        string[] expected = MapHouseTool.LiveHouseNames(world);

        var map = Object.FindFirstObjectByType<WorldMap>();
        Assert.IsNotNull(map, "World " + world + " map has no WorldMap");
        var houses = map.GetComponentsInChildren<LevelSelector>(true).Select(h => h.name).ToArray();
        Assert.AreEqual(expected, houses, "World " + world + " map houses, in order");

        var visibleOriginalButtons = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
            .Where(t => System.Text.RegularExpressions.Regex.IsMatch(t.name, @"^l\d+$"))
            .Select(t => t.name).ToArray();
        Assert.IsEmpty(visibleOriginalButtons, "Original level buttons still active");
    }

    // Every original cloud in the game faces the camera (they are flat, facing x) and moves.
    internal static void AssertCloudsDrift()
    {
        foreach (var cloud in Object.FindObjectsByType<Kubrik.Legacy.Cloud>(FindObjectsSortMode.None))
        {
            Assert.Less(Quaternion.Angle(cloud.transform.rotation, Quaternion.identity), 0.1f, cloud.name + " is turned");
            var drift = cloud.GetComponent<CloudDrift>();
            Assert.IsTrue(drift != null && drift.speed != 0f && drift.min < drift.max, cloud.name + " does not drift");
        }
    }

    // Worlds 2 and 3's maps (built from the original menuSnow and menuMachine by WorldMapSetupTool) load through AppController
    // as choosing the world would, with a house per live level, and runs without errors.
    [UnityTest]
    public IEnumerator WorldMapLoads([Values(2, 3)] int world)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();

        double start = EditorApplication.timeSinceStartup;
        while (AppController.Instance == null || ProgressManager.instance == null)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "AppController did not start");
            yield return null;
        }
        yield return WaitSeconds(2f);

        AppController.Instance.LoadWorldMap(world);
        start = EditorApplication.timeSinceStartup;
        WorldMap map = null;
        while ((map = Object.FindAnyObjectByType<WorldMap>()) == null || map.gameObject.scene.name != "World" + world + "_Map")
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "World " + world + " map did not load");
            yield return null;
        }
        yield return WaitSeconds(RunSeconds);

        Capture("World" + world + "_Map.png");
        Assert.AreEqual(world, ProgressManager.CurrentWorldNumber, "current world");
        Color background = ProgressManager.GetWorldData(world).levelBackground;
        foreach (var cam in map.GetComponentsInChildren<Camera>())
            Assert.Less(Mathf.Abs(cam.backgroundColor.r - background.r) + Mathf.Abs(cam.backgroundColor.g - background.g)
                + Mathf.Abs(cam.backgroundColor.b - background.b), 0.01f, cam.name + " background");
        AssertCloudsDrift();
        // Houses of locked levels hide themselves, so count them all.
        Assert.AreEqual(MapHouseTool.LiveHouseNames(world).Length, map.GetComponentsInChildren<LevelSelector>(true).Length, "houses");
        Assert.IsTrue(map.GetComponentsInChildren<LevelSelector>(true)[0].gameObject.activeSelf == ProgressManager.instance.IsLevelUnlocked(world, 1),
            "first house shows exactly when level 1 of World " + world + " is unlocked");
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator World1LevelLoadsAndRuns([ValueSource(nameof(World1Levels))] int level)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();

        double start = EditorApplication.timeSinceStartup;
        while (AppController.Instance == null || ProgressManager.instance == null)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "AppController did not start");
            yield return null;
        }

        // Let the world map load first, as it does on a normal start.
        yield return WaitSeconds(2f);

        string expected = "Assets/Remastered/Scenes/" + ProgressManager.instance.GetScenePath(1, level) + ".unity";
        AppController.Instance.LoadLevel(1, level);

        start = EditorApplication.timeSinceStartup;
        while (!string.Equals(SceneManager.GetActiveScene().path, expected, System.StringComparison.OrdinalIgnoreCase))
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "Level scene did not become active: " + expected);
            yield return null;
        }

        yield return WaitSeconds(RunSeconds);

        Report(level, SceneManager.GetActiveScene());
        Capture(level);

        // Gravity must come from Resources/Settings/PhysicsSettings, not the project default.
        Assert.IsNotNull(PhysicsSettings.Instance, "PhysicsSettings asset not found");
        Assert.AreEqual(PhysicsSettings.Instance.gravity, Physics.gravity.y, 0.001f, "Gravity was not applied from PhysicsSettings");

        yield return new ExitPlayMode();
    }

    // When KUBRIK_SMOKE_SHOTS names a folder, render every enabled camera (lowest depth first, as the
    // screen would) into a 1280x720 image and save it there as World1_LevelNN.png. Needs a graphics
    // device, so run without -nographics. Screen-space overlay UI is not included.
    static void Capture(int level)
    {
        Capture(string.Format("World1_Level{0:00}.png", level));
    }

    // Also used by WorldSelectTests.
    internal static void Capture(string fileName)
    {
        string dir = System.Environment.GetEnvironmentVariable("KUBRIK_SMOKE_SHOTS");
        if (string.IsNullOrEmpty(dir) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            return;
        System.IO.Directory.CreateDirectory(dir);
        var rt = new RenderTexture(1280, 720, 24);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(true, true, Color.black);
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                     .Where(c => c.enabled && c.gameObject.activeInHierarchy)
                     .OrderBy(c => c.depth))
        {
            var target = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = target;
        }
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, fileName), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }

    static IEnumerator WaitSeconds(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end)
            yield return null;
    }

    static void Report(int level, Scene scene)
    {
        var all = scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Select(t => t.gameObject)
            .ToList();
        int noMesh = all.Count(go => go.TryGetComponent(out MeshFilter mf) && go.TryGetComponent(out MeshRenderer _) && mf.sharedMesh == null);
        int missingScripts = all.Sum(go => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go));
        int noClip = all.Count(go => go.TryGetComponent(out Animation a) && a.clip == null && a.GetClipCount() == 0);
        Debug.Log(string.Format("[LevelSmoke] World 1 level {0} ({1}): objects {2}, renderers without mesh {3}, animations without clips {4}, missing scripts {5}",
            level, scene.path, all.Count, noMesh, noClip, missingScripts));
    }
}
