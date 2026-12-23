using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// A spline platform started by a trigger (LineAttachTrigger) must keep going back and forth after
// the creature leaves the trigger, unless the trigger is set to stop on exit (as the original
// TriggerSpline.stopOnExit). Level 12's spCube once moved up once and stopped.
// The creature is moved into the trigger, then back to its spawn point, and the platform watched;
// part way out the map view is opened and closed, which must not move the platform back.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter PlatformTriggerTests -testResults <xml> -logFile <log>
public class PlatformTriggerTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float LoadTimeout = 30f;

    [UnityTest]
    public IEnumerator Level12PlatformKeepsMovingAfterTheCreatureLeaves()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        var spec = LevelConverter.Get(12);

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
               || !string.Equals(SceneManager.GetActiveScene().path, spec.ScenePath, System.StringComparison.OrdinalIgnoreCase))
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "Level 12 did not reach Play");
            yield return null;
        }
        yield return WaitSeconds(0.5f);

        var trigger = Object.FindObjectsByType<LineAttachTrigger>(FindObjectsSortMode.None).FirstOrDefault(t => !t.freezeOnExit);
        Assert.IsNotNull(trigger, "a platform trigger that does not stop on exit");
        var platform = trigger.lineAttach;
        Bounds zone = trigger.GetComponents<Collider>().Select(c => c.bounds)
            .Aggregate((a, b) => { a.Encapsulate(b); return a; });

        var koboto = Object.FindFirstObjectByType<Level>().kobotos[0];
        var rb = koboto.GetComponent<Rigidbody>();
        Vector3 home = rb.position;
        Assert.IsFalse(zone.Contains(home), "the creature should start outside the trigger");
        float startT = platform.t;

        // Into the trigger, held still, then back out.
        rb.position = zone.center;
        koboto.transform.position = zone.center;
        rb.linearVelocity = Vector3.zero;
        yield return WaitSeconds(0.3f);
        rb.position = home;
        koboto.transform.position = home;
        rb.linearVelocity = Vector3.zero;

        // Part way out, open the map view and close it: the platform must carry on from where it
        // was, not snap back to the start of its line.
        start = EditorApplication.timeSinceStartup;
        while (platform.t < 0.3f)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, platform.moveTime + 2f, "platform did not start moving");
            yield return null;
        }
        float beforeMap = platform.t;
        GameManager.Instance.ShowMap();
        while (GameManager.Instance.currentState != EGameState.Map) yield return null;
        yield return WaitSeconds(0.3f);
        GameManager.Instance.HideMap();
        while (GameManager.Instance.currentState != EGameState.Play) yield return null;
        yield return null;
        Assert.GreaterOrEqual(platform.t, beforeMap - 0.01f, "platform snapped back after the map view");

        // Watch long enough for the rest of the trip out, a pause, the trip back and a margin.
        float cycle = 2f * (platform.moveTime + platform.pauseTime) + 2f;
        float maxT = startT;
        bool returned = false;
        double end = EditorApplication.timeSinceStartup + cycle;
        while (EditorApplication.timeSinceStartup < end)
        {
            maxT = Mathf.Max(maxT, platform.t);
            if (maxT > 0.95f && platform.t < 0.05f) returned = true;
            yield return null;
        }
        Debug.Log(string.Format("PlatformTriggerTests: {0} startT {1:0.00} maxT {2:0.00} returned {3} (moveTime {4:0.00}, pause {5:0.00})",
            platform.name, startT, maxT, returned, platform.moveTime, platform.pauseTime));
        Assert.Greater(maxT, 0.95f, "platform " + platform.name + " did not reach the end of its line");
        Assert.IsTrue(returned, "platform " + platform.name + " did not come back after the creature left the trigger");

        yield return new ExitPlayMode();
    }

    // World 1 level 7's house rides a platform. The hand port left the platform without its line
    // follower, so it stood still. The original runs 15.7 m out, waits, and comes back.
    [UnityTest]
    public IEnumerator Level7HousePlatformGoesThereAndBack()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();

        double start = EditorApplication.timeSinceStartup;
        while (AppController.Instance == null || ProgressManager.instance == null)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "AppController did not start");
            yield return null;
        }
        yield return WaitSeconds(1f);
        AppController.Instance.PlayTestScene("World1/Level07");
        start = EditorApplication.timeSinceStartup;
        while (GameManager.Instance == null || GameManager.Instance.currentState != EGameState.Play
               || !SceneManager.GetActiveScene().path.EndsWith("World1/Level07.unity", System.StringComparison.OrdinalIgnoreCase))
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "Level 7 did not reach Play");
            yield return null;
        }

        var home = Object.FindFirstObjectByType<LevelObjectHome>();
        Assert.IsNotNull(home, "the house");
        var platform = home.GetComponentInParent<LevelObjectLineAttach>();
        Assert.IsNotNull(platform, "the house should be on a platform that follows a line");
        Vector3 from = platform.line.ReadPoint(0f), to = platform.line.ReadPoint(1f);
        Assert.AreEqual(15.7f, Vector3.Distance(from, to), 0.1f, "length of the line");
        Vector3 houseOffset = home.transform.position - platform.transform.position;

        bool reachedEnd = false, returned = false;
        float offLine = 0f, houseSlip = 0f;
        double end = EditorApplication.timeSinceStartup + 2f * (platform.moveTime + platform.pauseTime) + 2f;
        while (EditorApplication.timeSinceStartup < end)
        {
            Vector3 p = platform.transform.position;
            offLine = Mathf.Max(offLine, Vector3.Distance(p, from + Vector3.Project(p - from, to - from)));
            houseSlip = Mathf.Max(houseSlip, Vector3.Distance(home.transform.position - p, houseOffset));
            if (Vector3.Distance(p, to) < 0.2f) reachedEnd = true;
            if (reachedEnd && Vector3.Distance(p, from) < 0.2f) returned = true;
            yield return null;
        }
        Debug.Log(string.Format("PlatformTriggerTests: level 7 {0} -> {1} reachedEnd {2} returned {3} offLine {4:0.000} houseSlip {5:0.000}",
            from, to, reachedEnd, returned, offLine, houseSlip));
        Assert.IsTrue(reachedEnd, "the platform did not reach the end of its line");
        Assert.IsTrue(returned, "the platform did not come back");
        Assert.Less(offLine, 0.05f, "the platform left its line");
        Assert.Less(houseSlip, 0.05f, "the house did not move with the platform");

        yield return new ExitPlayMode();
    }

    static IEnumerator WaitSeconds(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end)
            yield return null;
    }
}
