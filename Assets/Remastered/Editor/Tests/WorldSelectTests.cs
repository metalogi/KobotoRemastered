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

    // WaitForSeconds does not wait in edit-mode tests; wait on the editor clock instead.
    static IEnumerator RealWait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end) yield return null;
    }
}
