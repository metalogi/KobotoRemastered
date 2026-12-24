using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// Boots the game from Main and checks the world select screen (Scenes/WorldSelect, built by
// Koboto > World Select > Set Up World Select Scene): it comes up first, World 1 is open and lit,
// worlds without converted levels are locked and dark, choosing World 1 opens its map, and the
// map's back action returns here. Any error or exception logged fails the test.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter WorldSelectTests -testResults <results.xml> -logFile <log>
public class WorldSelectTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;

    [UnityTest]
    public IEnumerator WorldSelectOpensWorldOneAndComesBack()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();

        WorldSelect ws = null;
        double start = EditorApplication.timeSinceStartup;
        while ((ws = Object.FindAnyObjectByType<WorldSelect>()) == null || AppController.Instance == null
               || GameManager.Instance == null || GameManager.Instance.currentState != EGameState.Unloaded)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "World select screen did not come up after the splash");
            yield return null;
        }
        Assert.IsTrue(AppController.Instance.OnWorldSelect, "AppController does not know it is on the world select screen");
        yield return RealWait(1f);

        Assert.AreEqual(3, ws.worlds.Length, "World select should show three worlds");
        foreach (var w in ws.worlds)
        {
            Assert.IsNotNull(w.placement, "World " + w.worldNumber + " has no placement");
            Assert.IsNotNull(w.anim, "World " + w.worldNumber + " has no animation");
            Assert.IsNotNull(w.anim.clip, "World " + w.worldNumber + " animation has no clip (model not imported?)");
            var mf = w.placement.GetComponentsInChildren<MeshFilter>(true);
            Assert.IsTrue(mf.Length > 0 && mf.All(m => m.sharedMesh != null), "World " + w.worldNumber + " is missing a mesh");
            bool unlocked = ProgressManager.instance.IsWorldUnlocked(w.worldNumber);
            Assert.AreEqual(unlocked, w.unlocked, "World " + w.worldNumber + " lock state");
            Assert.AreEqual(unlocked, w.worldLight.intensity > 0f, "World " + w.worldNumber + " light should be on only when unlocked");
        }
        Assert.IsTrue(ws.worlds[0].unlocked, "World 1 should always be unlocked");
        // Each later world opens once the one before's last live level is passed, so their states
        // depend on the save (checked against the screen above); a world never opens before the one
        // before it.
        for (int w = 2; w <= ws.worlds.Length; w++)
            if (!ProgressManager.instance.IsWorldUnlocked(w - 1))
                Assert.IsFalse(ProgressManager.instance.IsWorldUnlocked(w), "World " + w + " is open but World " + (w - 1) + " is not");

        // Each "LOCKED" sign is sharp, and lies across the middle of its world.
        foreach (var w in ws.worlds.Where(w => w.lockSign != null))
        {
            var sign = w.lockSign.GetComponent<TextMesh>();
            Assert.GreaterOrEqual(sign.fontSize, 128, "World " + w.worldNumber + "'s sign is low resolution");
            Assert.AreSame(sign.font.material, w.lockSign.sharedMaterial, "World " + w.worldNumber + "'s sign is drawn with another font's letters");
            Bounds at = w.lockSign.bounds;
            Assert.AreEqual(w.placement.position.z, at.center.z, 8f, "World " + w.worldNumber + "'s sign is off to one side");
            Assert.That(at.size.z, Is.InRange(50f, 110f), "width of world " + w.worldNumber + "'s sign");
        }

        // Below the world, only its number and name: nothing about mice or keys, which a phone lacks.
        var hud = GameObject.Find("WorldSelectHud");
        var words = hud.GetComponentsInChildren<UnityEngine.UI.Text>().Select(t => t.text).Where(t => t != "").ToArray();
        CollectionAssert.AreEqual(new[] { "World 1: " + ProgressManager.GetAnyWorldName(1) }, words, "text on the screen");

        // With KUBRIK_SMOKE_SHOTS set (and graphics), save a picture of each world in turn.
        var move = typeof(WorldSelect).GetMethod("Move", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        for (int i = 0; i < ws.worlds.Length; i++)
        {
            LevelSmokeTests.Capture("WorldSelect_" + (i + 1) + ".png");
            move.Invoke(ws, new object[] { 1 });
            yield return RealWait(1.5f);
        }
        move.Invoke(ws, new object[] { -ws.worlds.Length });
        yield return RealWait(1.5f);

        // The snow globe: shaken, its flakes fly up, stay inside the glass and come down again.
        var snow = ws.worlds.First(w => w.worldNumber == 2).snow;
        Assert.IsNotNull(snow, "World 2 has no snow");
        Assert.AreEqual(ProgressManager.instance.IsWorldUnlocked(2), snow.Snowing, "it snows once World 2 is open");
        snow.Begin();
        move.Invoke(ws, new object[] { 1 });
        yield return RealWait(1.5f);
        float resting = snow.AverageHeight();
        LevelSmokeTests.Capture("WorldSelect_Snow_0_resting.png");
        snow.Shake(ws.shakeStrength, ws.shakeTime);
        float highest = 0f;
        for (int i = 1; i <= 8; i++)
        {
            yield return RealWait(0.2f);
            highest = Mathf.Max(highest, snow.AverageHeight());
            LevelSmokeTests.Capture("WorldSelect_Snow_" + i + ".png");
        }
        Debug.Log("Snow: resting " + resting + ", highest " + highest);
        Assert.Greater(highest, resting + 20f, "shaking the globe did not throw the snow up");
        var flakes = new ParticleSystem.Particle[snow.flakes];
        Assert.AreEqual(snow.flakes, snow.GetComponent<ParticleSystem>().GetParticles(flakes), "flakes lost");
        Vector3 middle = snow.transform.position + Vector3.up * snow.glassHeight;
        foreach (var f in flakes) Assert.Less(Vector3.Distance(f.position, middle), snow.glassRadius + 1f, "a flake is outside the glass");
        yield return RealWait(8f);
        Assert.Less(snow.AverageHeight(), resting + 5f, "the snow did not settle");

        // The bounce of a chosen world keeps it about its own size (the globe's shrank it to nothing).
        foreach (var w in ws.worlds)
        {
            var model = w.anim.GetComponentsInChildren<Renderer>().First(r => r is MeshRenderer || r is SkinnedMeshRenderer);
            float size = model.bounds.size.magnitude;
            Assert.Greater(size, 10f, "World " + w.worldNumber + "'s model");
            w.anim.Play();
            for (int i = 0; i < 10; i++)
            {
                yield return RealWait(0.1f);
                Assert.That(model.bounds.size.magnitude / size, Is.InRange(0.75f, 1.25f), "World " + w.worldNumber + "'s size in its bounce");
                if (w.worldNumber == 2 && (i == 2 || i == 9)) LevelSmokeTests.Capture("WorldSelect_Globe_bounce_" + i + ".png");
            }
            Assert.AreEqual(size, model.bounds.size.magnitude, 0.01f * size, "World " + w.worldNumber + "'s size after its bounce");
        }

        // The worlds' faces blink.
        var faces = Object.FindObjectsByType<FaceBlink>(FindObjectsSortMode.None);
        Assert.AreEqual(6, faces.Length, "blinking faces");
        yield return AssertBlink(faces);
        move.Invoke(ws, new object[] { -ws.worlds.Length });
        yield return RealWait(1.5f);

        // Choose World 1: its map loads.
        var choose = typeof(WorldSelect).GetMethod("Choose", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        choose.Invoke(ws, new object[] { 0 });
        start = EditorApplication.timeSinceStartup;
        while (Object.FindAnyObjectByType<WorldMap>() == null || AppController.Instance.OnWorldSelect
               || GameManager.Instance.currentState != EGameState.Unloaded)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "Choosing World 1 did not open its map");
            yield return null;
        }
        Assert.IsNull(Object.FindAnyObjectByType<WorldSelect>(), "World select scene still loaded with the map");
        yield return RealWait(1f);

        // Back to the world select screen.
        AppController.Instance.LoadWorldSelect();
        start = EditorApplication.timeSinceStartup;
        while (Object.FindAnyObjectByType<WorldSelect>() == null || Object.FindAnyObjectByType<WorldMap>() != null)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "Did not return to the world select screen");
            yield return null;
        }
        yield return RealWait(1f);

        yield return new ExitPlayMode();
    }

    // Every one of the faces shows more than one frame of its texture within its cycle.
    internal static IEnumerator AssertBlink(FaceBlink[] faces)
    {
        var seen = faces.ToDictionary(f => f, f => new System.Collections.Generic.HashSet<Vector2>());
        double end = EditorApplication.timeSinceStartup + faces.Max(f => f.idleTime) + 2f;
        while (EditorApplication.timeSinceStartup < end)
        {
            foreach (var f in faces) seen[f].Add(f.GetComponent<Renderer>().sharedMaterials[f.materialIndex].mainTextureOffset);
            yield return null;
        }
        foreach (var f in faces) Assert.Greater(seen[f].Count, 1, f.name + " does not blink");
    }

    // WaitForSeconds does not wait in edit-mode tests; wait on the editor clock instead.
    static IEnumerator RealWait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end) yield return null;
    }
}
