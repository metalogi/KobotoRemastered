using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// The small original scripts whose data the levels still carry do their work again: texture
// animations (Anibox: blinking faces, the jetpack's flame), cables and the zones that anger stompers.
// The world select screen's faces and snow are in WorldSelectTests.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter OriginalScriptTests -testResults <xml> -logFile <log>
public class OriginalScriptTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";

    // Level 13 has a creature and the balloon platforms' cables, level 22 a creature and penguins, and
    // level 14 a storm cloud, whose face is one frame of a texture that must be shrunk to fit.
    [UnityTest]
    public IEnumerator FacesBlinkAndCablesHang([Values("World1/Level13", "World2/Level02", "World1/Level14")] string scene)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return Play(scene);

        var faces = Object.FindObjectsByType<FaceBlink>(FindObjectsSortMode.None);
        var old = Object.FindObjectsByType<Kubrik.Legacy.Anibox>(FindObjectsSortMode.None);
        Assert.IsTrue(faces.Any(f => f.GetComponentInParent<Koboto>() != null), "the creature has no blink");
        foreach (var o in old) Assert.IsNotNull(o.GetComponent<FaceBlink>(), o.name + " has no blink");
        if (scene != "World1/Level13") Assert.IsNotEmpty(old, "original faces in " + scene);
        yield return WorldSelectTests.AssertBlink(faces);

        var cables = Object.FindObjectsByType<CableLine>(FindObjectsSortMode.None);
        if (scene == "World1/Level13") Assert.AreEqual(12, cables.Length, "cables");
        foreach (var c in cables)
        {
            var line = c.GetComponent<LineRenderer>();
            Assert.Less(Vector3.Distance(line.GetPosition(0), c.start.position), 0.01f, "a cable's top");
            Assert.Less(Vector3.Distance(line.GetPosition(1), c.end.position), 0.01f, "a cable's foot");
            Assert.Less(Vector3.Distance(line.GetPosition(0), line.GetPosition(1)), 30f, "a cable is far too long for the level");
        }
        if (cables.Length > 0) Shoot(cables[0].transform.position, 45f, "Cables.png");
        var npc = old.FirstOrDefault();
        if (npc != null) Shoot(npc.transform.position, 12f, "Face_" + scene.Replace('/', '_') + ".png");
        yield return new ExitPlayMode();
    }

    [Test]
    public void EveryCreatureBlinksAndTheFlameFlickers()
    {
        foreach (var type in KobotoFactory.OriginalNames.Values)
        {
            var blink = KobotoFactory.GetTemplate(type).GetComponentInChildren<FaceBlink>(true);
            if (type == EKobotoType.ShoeBox) Assert.IsNull(blink, "the original ShoeBox's face did not move");
            else Assert.IsNotNull(blink, type + " does not blink");
        }
        var flame = Resources.Load<GameObject>("Prefabs/Attachments/JetPack").GetComponentInChildren<FaceBlink>(true);
        Assert.IsNotNull(flame, "the jetpack's flame does not flicker");
        Assert.AreEqual(2, flame.framesAcross);
    }

    // World 2 level 5's button makes some of its stompers angry. Nothing is saved.
    [Test]
    public void AngerZonesKnowTheirStompers()
    {
        EditorSceneManager.OpenScene(LevelConverter.Get(25).ScenePath);
        if (Object.FindAnyObjectByType<LevelObjectAngerZone>(FindObjectsInactive.Include) == null) LevelConverter.AddAngerZonesToOpenLevel();
        var zone = Object.FindAnyObjectByType<LevelObjectAngerZone>(FindObjectsInactive.Include);
        Assert.IsNotNull(zone, "anger zone");
        Assert.GreaterOrEqual(zone.stompers.Length, 4, "stompers it angers");
        Assert.IsTrue(zone.GetComponents<Collider>().Any(c => c.isTrigger), "its trigger");
        Assert.IsTrue(zone.stompers.Any(s => s.angryIdleTime < s.idleTime && s.angryStompSpeed > s.stompSpeed), "one gets faster");
        Assert.IsEmpty(Object.FindObjectsByType<Kubrik.Legacy.Anger>(FindObjectsInactive.Include, FindObjectsSortMode.None), "original zones left");
    }

    // A creature coming into the zone angers its stompers and no others.
    [UnityTest]
    public IEnumerator ACreatureAngersTheStompers()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return Play("World2/Level05");
        yield return EnterAngerZone();
        yield return new ExitPlayMode();
    }

    // On its own, as variables that lambdas use do not survive entering play mode.
    static IEnumerator EnterAngerZone()
    {
        var zone = Object.FindAnyObjectByType<LevelObjectAngerZone>();
        Assert.IsNotNull(zone, "anger zone");
        var stompers = Object.FindObjectsByType<LevelObjectStomper>(FindObjectsSortMode.None);
        Assert.IsFalse(stompers.Any(s => s.Angry), "angry before a creature came");
        var body = Object.FindAnyObjectByType<Koboto>().Body;
        Vector3 inside = zone.GetComponents<Collider>().First(c => c.isTrigger).bounds.center;
        body.position = new Vector3(body.position.x, inside.y, inside.z);
        yield return WaitUntil(() => stompers.Any(s => s.Angry), "the creature did not anger the stompers");
        foreach (var s in stompers) Assert.AreEqual(zone.stompers.Contains(s), s.Angry, s.name + " angry");
    }

    // A picture from the side the game's cameras look from (KUBRIK_SMOKE_SHOTS, as LevelSmokeTests).
    static void Shoot(Vector3 at, float distance, string file)
    {
        string dir = System.Environment.GetEnvironmentVariable("KUBRIK_SMOKE_SHOTS");
        if (string.IsNullOrEmpty(dir) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        var cam = new GameObject("Shoot").AddComponent<Camera>();
        cam.transform.position = at + Vector3.right * distance;
        cam.transform.LookAt(at);
        cam.farClipPlane = 1000f;
        var rt = new RenderTexture(960, 540, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var picture = new Texture2D(960, 540, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
        picture.Apply();
        RenderTexture.active = null;
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, file), picture.EncodeToPNG());
        Object.DestroyImmediate(cam.gameObject);
    }

    static IEnumerator Play(string scene)
    {
        yield return WaitUntil(() => AppController.Instance != null && ProgressManager.instance != null, "AppController did not start");
        yield return Wait(2f);
        AppController.Instance.PlayTestScene(scene);
        yield return WaitUntil(() => GameManager.Instance != null && GameManager.Instance.currentState == EGameState.Play
                                     && Object.FindAnyObjectByType<Koboto>() != null, scene + " did not start");
    }

    static IEnumerator WaitUntil(System.Func<bool> done, string otherwise)
    {
        double end = EditorApplication.timeSinceStartup + 40;
        while (!done())
        {
            Assert.Less(EditorApplication.timeSinceStartup, end, otherwise);
            yield return null;
        }
    }

    static IEnumerator Wait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end) yield return null;
    }
}
