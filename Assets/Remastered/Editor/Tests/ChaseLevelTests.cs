using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// The chase levels (wave 2: 14, 27, 34, 39 and 53): the bad cloud comes for a creature that stays
// where it is and kills it, and is back at its start after a restart. Level 53's waits until a
// creature sets it off. The floors of levels 39 and 53 give way to the hammer, and only to it.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter ChaseLevelTests -testResults <xml> -logFile <log>
public class ChaseLevelTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float LoadTimeout = 30f;
    const float Fast = 4f;

    [UnityTest]
    public IEnumerator CloudCatchesACreatureThatStays([Values(14, 27, 34, 39, 53)] int number)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return Load(number);

        var level = GameManager.Instance.currentLevel;
        var koboto = level.kobotos[0];
        var chasers = Object.FindObjectsByType<LevelObjectChaser>(FindObjectsSortMode.None);
        Assert.AreEqual(1, chasers.Length, "chasers");
        var chaser = chasers[0];
        Vector3 home = chaser.transform.position;
        Vector3 spawn = koboto.transform.position;
        Assert.AreEqual(KobotoState.Alive, koboto.currentState, "alive at the start");
        foreach (var kill in chaser.GetComponentsInChildren<Killzone>())
            foreach (var sphere in kill.GetComponents<SphereCollider>())
                Debug.Log(string.Format("CHASE {0} kill zone {1} radius {2:0.0}", number, sphere.bounds.center - home, sphere.bounds.extents.y));
        foreach (var r in chaser.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled))
            Debug.Log(string.Format("CHASE {0} shows {1} from {2} to {3}", number, r.name, r.bounds.min - home, r.bounds.max - home));
        Debug.Log(string.Format("CHASE {0} cloud {1} creature {2}", number, home, spawn));

        if (chaser.waitForTrigger)
        {
            yield return WaitSeconds(2f);
            Assert.IsFalse(chaser.Chasing, "should wait for its trigger");
            Assert.Less(Vector3.Distance(home, chaser.transform.position), 0.1f, "moved before its trigger");
            // No lambda over a local here: entering play mode loses what it captures.
            var trigger = Object.FindFirstObjectByType<LevelObjectChaseTrigger>();
            Assert.AreEqual(chaser, trigger.chaser, "the trigger's chaser");
            Hold(koboto, trigger.GetComponent<Collider>().bounds.center);
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(chaser.Chasing, "started by its trigger");
            Hold(koboto, chaser.line.ReadPoint(0.3f));
        }

        // Held where it is, so that nothing else happens to it.
        Vector3 place = koboto.transform.position;
        place.x = spawn.x;
        LevelSmokeTests.Capture(string.Format("Chase_Level{0:00}_start.png", number));
        Time.timeScale = Fast;
        float began = Time.time, limit = 150f, topSpeed = 0f;
        Vector3 last = chaser.transform.position;
        float lastTime = Time.time;
        bool shot = false;
        while (koboto.currentState == KobotoState.Alive)
        {
            Assert.Less(Time.time - began, limit, "not caught; the cloud is at " + chaser.transform.position + ", the creature at " + koboto.transform.position);
            Hold(koboto, place);
            yield return null;
            if (Time.time - lastTime > 0.5f)
            {
                topSpeed = Mathf.Max(topSpeed, Vector3.Distance(last, chaser.transform.position) / (Time.time - lastTime));
                last = chaser.transform.position;
                lastTime = Time.time;
            }
            if (!shot && Vector3.Distance(chaser.transform.position, koboto.transform.position) < 28f)
            {
                shot = true;
                LevelSmokeTests.Capture(string.Format("Chase_Level{0:00}_near.png", number));
            }
        }
        Time.timeScale = 1f;
        Vector3 caughtAt = chaser.transform.position;
        Debug.Log(string.Format("CHASE {0} caught after {1:0.0} s, cloud at {2}, {3:0.0} m away, top speed {4:0.0}", number, Time.time - began,
            caughtAt, Vector3.Distance(caughtAt, place), topSpeed));
        Assert.Greater(Vector3.Distance(home, caughtAt), 0.5f, "the cloud should have moved");

        // Lost, then again from the start.
        double start = EditorApplication.timeSinceStartup;
        while (GameManager.Instance.currentState == EGameState.Play && EditorApplication.timeSinceStartup - start < 10) yield return null;
        yield return WaitSeconds(0.5f);
        GameManager.Instance.RestartCurrentLevel();
        start = EditorApplication.timeSinceStartup;
        yield return WaitSeconds(0.2f);
        while (GameManager.Instance.currentState != EGameState.Play || level.kobotos.Count == 0 || level.kobotos[0] == null
               || level.kobotos[0].currentState != KobotoState.Alive)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "did not restart");
            yield return null;
        }
        Assert.Less(Vector3.Distance(home, chaser.transform.position), 1f, "the cloud should be back at its start");
        Assert.AreEqual(chaser.waitForTrigger, !chaser.Chasing, "waiting again, if it did");
        yield return WaitSeconds(1f);
        Assert.AreEqual(KobotoState.Alive, level.kobotos[0].currentState, "alive a second after the restart");
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator HammerSmashesTheFloor([Values(39, 53)] int number)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return Load(number);

        var level = GameManager.Instance.currentLevel;
        var koboto = level.kobotos[0];
        // The cloud stays out of this.
        foreach (var chaser in Object.FindObjectsByType<LevelObjectChaser>(FindObjectsSortMode.None)) chaser.gameObject.SetActive(false);
        var floor = Object.FindObjectsByType<LevelObjectShatter>(FindObjectsSortMode.None).OrderBy(f => f.transform.position.z).First();
        Bounds slab = floor.mainCollider.bounds;
        Debug.Log("CHASE floor " + number + " " + slab + " whole " + (floor.whole != null));
        koboto.AddAttachment(EAttachmentType.Wheels);
        Hold(koboto, new Vector3(koboto.transform.position.x, slab.max.y + 1.5f, slab.center.z));
        yield return WaitSeconds(2f);
        Assert.IsFalse(floor.IsBroken, "wheels alone should not break it");
        Assert.Greater(koboto.transform.position.y, slab.max.y, "it should hold the creature up");
        LevelSmokeTests.Capture(string.Format("Floor_Level{0:00}_whole.png", number));

        koboto.AddAttachment(EAttachmentType.Hammer);
        double start = EditorApplication.timeSinceStartup;
        while (!floor.IsBroken)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, 4f, "the hammer did not break it; creature at " + koboto.transform.position + ", floor top " + slab.max.y);
            yield return null;
        }
        LevelSmokeTests.Capture(string.Format("Floor_Level{0:00}_cracked.png", number));
        var fall = floor.GetComponent<Animation>();
        var before = floor.GetComponentsInChildren<Renderer>().Select(r => r.bounds.center.y).ToArray();
        yield return WaitSeconds(floor.delay + 1f);
        var after = floor.GetComponentsInChildren<Renderer>().Select(r => r.bounds.center.y).ToArray();
        float fell = 0f;
        for (int i = 0; i < before.Length; i++) fell = Mathf.Max(fell, before[i] - after[i]);
        Debug.Log("CHASE floor " + number + " clip " + (fall.clip != null ? fall.clip.name + " " + fall.clip.length + " s, legacy " + fall.clip.legacy : "none")
            + ", playing " + fall.isPlaying + ", fragments fell up to " + fell + " m after 1 s");
        LevelSmokeTests.Capture(string.Format("Floor_Level{0:00}_falling.png", number));
        Assert.Greater(fell, 0.5f, "the fragments should fall");
        Assert.IsFalse(floor.mainCollider.enabled, "broken, it should hold nothing up");
        yield return WaitSeconds(0.6f);
        Assert.Less(koboto.transform.position.y, slab.max.y, "the creature should fall through");

        // As a player does it, from the pause menu.
        GameManager.Instance.Pause();
        yield return WaitSeconds(0.3f);
        GameManager.Instance.RestartCurrentLevel();
        yield return WaitSeconds(0.2f);
        start = EditorApplication.timeSinceStartup;
        while (GameManager.Instance.currentState != EGameState.Play)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "did not restart");
            yield return null;
        }
        yield return null;
        Assert.IsFalse(floor.IsBroken, "whole again after a restart");
        Assert.IsTrue(floor.mainCollider.enabled, "solid again after a restart");
        yield return new ExitPlayMode();
    }

    static void Hold(Koboto koboto, Vector3 at)
    {
        var rb = koboto.GetComponent<Rigidbody>();
        rb.position = at;
        koboto.transform.position = at;
        if (!rb.isKinematic) rb.linearVelocity = Vector3.zero;
    }

    static IEnumerator Load(int number)
    {
        var spec = LevelConverter.Get(number);
        double start = EditorApplication.timeSinceStartup;
        while (AppController.Instance == null || ProgressManager.instance == null)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "AppController did not start");
            yield return null;
        }
        yield return WaitSeconds(1f);
        AppController.Instance.PlayTestScene(spec.GameScenePath);
        start = EditorApplication.timeSinceStartup;
        while (GameManager.Instance == null || GameManager.Instance.currentState != EGameState.Play
               || !string.Equals(SceneManager.GetActiveScene().path, spec.ScenePath, System.StringComparison.OrdinalIgnoreCase)
               || GameManager.Instance.currentLevel.kobotos == null || GameManager.Instance.currentLevel.kobotos.Count == 0)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "Level " + number + " did not reach Play");
            yield return null;
        }
    }

    static IEnumerator WaitSeconds(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end)
            yield return null;
    }
}
