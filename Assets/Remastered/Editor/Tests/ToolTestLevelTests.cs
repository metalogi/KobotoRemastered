using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// Plays the tool test level (Scenes/Test/ToolTest.unity, built by ToolSetupTool) and checks that
// every tool can be fitted and run without errors, and that the magnet, catapult and hammer do
// what they should. Any error or exception logged fails the test. Feel is not tested here.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter ToolTestLevelTests -testResults <results.xml> -logFile <log>
public class ToolTestLevelTests
{
    const string TestScene = "Assets/Remastered/Scenes/Test/ToolTest.unity";
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;

    Level level;
    Koboto a, b;

    // The test framework only acts on EnterPlayMode when the test method itself yields it, so each
    // test opens Main and enters play mode, then calls this.
    static void OpenMain()
    {
        Assert.IsTrue(System.IO.File.Exists(TestScene), "Run Koboto > Tools > Build Tool Test Level first");
        EditorSceneManager.OpenScene(MainScene);
    }

    // Starts the game from Main, as a player does, then opens the test level from the map.
    IEnumerator StartLevel()
    {
        double start = EditorApplication.timeSinceStartup;
        while (AppController.Instance == null || ProgressManager.instance == null)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "AppController did not start");
            yield return null;
        }
        yield return Wait(2f);
        AppController.Instance.PlayToolTestLevel();

        start = EditorApplication.timeSinceStartup;
        while (GameManager.Instance == null || GameManager.Instance.currentLevel == null
               || GameManager.Instance.currentState != EGameState.Play
               || GameManager.Instance.currentLevel.kobotos == null
               || GameManager.Instance.currentLevel.kobotos.Count < 2)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout,
                "Tool test level did not reach Play with two creatures (state " + (GameManager.Instance != null ? GameManager.Instance.currentState.ToString() : "no GameManager") + ")");
            yield return null;
        }
        level = GameManager.Instance.currentLevel;
        a = level.kobotos[0];
        b = level.kobotos[1];
        yield return Wait(1f);
    }

    [UnityTest]
    public IEnumerator EveryToolRunsWithoutErrors()
    {
        OpenMain();
        yield return new EnterPlayMode();
        yield return StartLevel();
        foreach (EAttachmentType tool in System.Enum.GetValues(typeof(EAttachmentType)))
        {
            if (tool == EAttachmentType.Jetpack) continue; // fitted at spawn on this level
            foreach (var k in new[] { a, b })
            {
                k.AddAttachment(tool);
                Assert.IsTrue(k.HasTool(tool), tool + " was not attached");
            }
            yield return Wait(1.5f);
            Debug.Log("[ToolTest] " + tool + ": A " + a.currentState + " at " + a.transform.position + ", B " + b.currentState + " at " + b.transform.position);
            foreach (var k in new[] { a, b })
            {
                if (k.currentState == KobotoState.Alive) k.RemoveAttachmentOfType(tool);
            }
            yield return Wait(0.5f);
        }

        // Jetpack: 99 at the start, one burn uses one.
        var jetpack = a.GetAttachment<AttachmentJetpack>(EAttachmentType.Jetpack);
        Assert.IsNotNull(jetpack, "Jetpack not fitted at spawn");
        Assert.AreEqual(99, jetpack.count, "Starting jetpacks");
        a.JetpackButtonPressed();
        Assert.AreEqual(98, jetpack.count, "Jetpack count after a burn");
        var jetpackButton = Object.FindAnyObjectByType<UIJetpackButton>();
        Assert.IsNotNull(jetpackButton, "No jetpack button on the HUD");
        Assert.IsTrue(jetpackButton.gameObject.activeInHierarchy, "Jetpack button hidden on a jetpack level");

        yield return Wait(1.5f);

        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator MagnetLinksACreatureAbove()
    {
        OpenMain();
        yield return new EnterPlayMode();
        yield return StartLevel();
        a.AddAttachment(EAttachmentType.Magnet);
        yield return Wait(0.5f);
        // B has no tools besides the jetpack, so it should end up riding on A.
        Place(b, a.transform.position + Vector3.up * 2.2f);
        double start = EditorApplication.timeSinceStartup;
        while (b.Carrier != a && EditorApplication.timeSinceStartup - start < 3f) yield return null;
        Assert.AreEqual(a, b.Carrier, "B did not link onto A's magnet");
        Assert.IsTrue(b.Body.isKinematic, "A carried creature should be kinematic");

        a.RemoveAttachmentOfType(EAttachmentType.Magnet);
        yield return null;
        Assert.IsNull(b.Carrier, "Removing the magnet should release B");
        Assert.IsFalse(b.Body.isKinematic, "A released creature should be dynamic again");
        yield return Wait(1f);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator CatapultFlingsACreatureBehind()
    {
        OpenMain();
        yield return new EnterPlayMode();
        yield return StartLevel();
        a.AddAttachment(EAttachmentType.Catapult);
        var catapult = a.GetAttachment<AttachmentCatapult>(EAttachmentType.Catapult);
        Assert.IsNotNull(catapult);
        yield return Wait(1f);

        // Put B just behind A, along the catapult's facing.
        Vector3 back = catapult.transform.forward;
        back.x = 0f;
        back.Normalize();
        Place(b, a.transform.position + back * 1.1f);
        float startY = b.transform.position.y;
        float maxRise = 0f;
        double start = EditorApplication.timeSinceStartup;
        while (EditorApplication.timeSinceStartup - start < 1.5f)
        {
            maxRise = Mathf.Max(maxRise, b.transform.position.y - startY);
            yield return null;
        }
        Debug.Log("[ToolTest] Catapult: B rose " + maxRise + " m (catapult faces " + back + ")");
        Assert.Greater(maxRise, 1.5f, "B was not flung by the catapult");
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator HammerBreaksTheTestWall()
    {
        OpenMain();
        yield return new EnterPlayMode();
        yield return StartLevel();
        var wall = GameObject.Find("TestBreakableWall");
        Assert.IsNotNull(wall, "No TestBreakableWall in the test level");
        var pieces = wall.GetComponentsInChildren<Rigidbody>();
        Assert.IsNotEmpty(pieces, "Test wall has no breakable pieces");

        a.AddAttachment(EAttachmentType.Hammer);
        // Stand A just short of the wall, on the strip floor.
        Bounds wb = wall.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; });
        Place(a, new Vector3(0f, a.transform.position.y + 0.2f, wb.min.z - 0.9f));
        Place(b, new Vector3(0f, b.transform.position.y + 0.2f, wb.min.z - 6f));

        double start = EditorApplication.timeSinceStartup;
        bool broken = false;
        while (!broken && EditorApplication.timeSinceStartup - start < 4f)
        {
            broken = pieces.Any(p => p != null && !p.isKinematic);
            yield return null;
        }
        Assert.IsTrue(broken, "The hammer did not break the test wall");
        yield return new ExitPlayMode();
    }

    // Swing after swing while something breakable is near; none when nothing is, or it is destroyed.
    [UnityTest]
    public IEnumerator HammerKeepsSwingingWhileBreakablesAreNear()
    {
        OpenMain();
        yield return new EnterPlayMode();
        yield return StartLevel();
        a.AddAttachment(EAttachmentType.Hammer);
        var hammer = a.GetComponentInChildren<AttachmentHammer>();
        // Attaching plays one swing.
        yield return Wait(1.5f);
        yield return CountStrikes(hammer, 2f);
        int nothingNear = strikes;

        // Something that is never used up, and that the hammer passes through.
        var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.GetComponent<Collider>().isTrigger = true;
        target.AddComponent<Rigidbody>().isKinematic = true;
        target.AddComponent<LevelObjectBreakable>();
        // As tall as a wall: each swing hits the floor too, and hops the creature about 0.6 m.
        target.transform.localScale = new Vector3(1f, 6f, 1f);
        target.transform.position = a.transform.position + a.transform.forward * 1.2f;
        yield return CountStrikes(hammer, 4f);
        int near = strikes;
        float jump = biggestJump;

        // As it is once smashed.
        target.GetComponent<Renderer>().enabled = false;
        yield return Wait(1f);
        yield return CountStrikes(hammer, 2f);
        Debug.Log("[ToolTest] Hammer strikes: nothing near " + nothingNear + " in 2 s, breakable near " + near
            + " in 4 s (jump " + jump + "), destroyed " + strikes + " in 2 s");
        Assert.AreEqual(0, nothingNear, "swung with nothing near");
        Assert.That(near, Is.InRange(5, 7), "swings about every 0.65 s");
        Assert.Less(jump, 0.05f, "swings join up without a jump");
        Assert.AreEqual(0, strikes, "swung at something already destroyed");
        yield return new ExitPlayMode();
    }

    int strikes;
    float biggestJump;

    IEnumerator CountStrikes(AttachmentHammer hammer, float seconds)
    {
        strikes = 0;
        biggestJump = 0f;
        // Counted by the hammer's own timer, which restarts with each swing: a slow frame can step
        // right over the strike in the animation.
        var timer = typeof(AttachmentHammer).GetField("breakTimer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        float lastTimer = (float)timer.GetValue(hammer);
        float last = hammer.swing, end = Time.time + seconds, longestFrame = 0f;
        string starts = "";
        while (Time.time < end)
        {
            yield return null;
            float s = hammer.swing;
            float t = (float)timer.GetValue(hammer);
            if (t < lastTimer) { strikes++; starts += " " + Time.time.ToString("0.00") + " (z " + a.Body.position.z.ToString("0.00") + ")"; }
            lastTimer = t;
            longestFrame = Mathf.Max(longestFrame, Time.deltaTime);
            // The strike itself moves up to about 15 per second; anything faster is a jump.
            biggestJump = Mathf.Max(biggestJump, Mathf.Abs(s - last) - 16f * Time.deltaTime);
            last = s;
        }
        Debug.Log("[ToolTest] Hammer swings started at" + starts + "; longest frame " + longestFrame);
    }

    // The spring's launch is a change of speed; what the other tool pushes with in that same step is
    // a force, and must not be taken for one. It sent creatures off at hundreds of metres a second.
    [UnityTest]
    public IEnumerator SpringAddedWhileMovingLaunchesNormally(
        [Values(EAttachmentType.Wheels, EAttachmentType.DoubleWheels, EAttachmentType.Propellor)] EAttachmentType with)
    {
        OpenMain();
        yield return new EnterPlayMode();
        yield return StartLevel();
        Place(b, b.transform.position + new Vector3(0f, 0f, -4f)); // out of the way
        if (with != EAttachmentType.Propellor) a.AddAttachment(with);
        InputManager.Instance.simulatedMove = 1f;
        yield return Wait(0.6f);
        float before = a.Body.linearVelocity.magnitude;
        a.AddAttachment(EAttachmentType.Spring);
        if (with == EAttachmentType.Propellor) a.AddAttachment(with);
        float fastest = 0f, rise = 0f, end = Time.time + 1.2f;
        while (Time.time < end)
        {
            yield return null;
            fastest = Mathf.Max(fastest, a.Body.linearVelocity.magnitude);
            rise = Mathf.Max(rise, a.Body.linearVelocity.y);
        }
        InputManager.Instance.simulatedMove = 0f;
        Debug.Log("[ToolTest] Spring with " + with + ": " + before + " m/s before, fastest " + fastest + ", upwards " + rise);
        Assert.Greater(rise, 8f, "the spring did not launch it");
        Assert.Less(fastest, before + 25f, "shot off");
        yield return new ExitPlayMode();
    }

    static void Place(Koboto k, Vector3 position)
    {
        k.Body.linearVelocity = Vector3.zero;
        k.Body.angularVelocity = Vector3.zero;
        k.Body.position = position;
        k.transform.position = position;
        Physics.SyncTransforms();
    }

    static IEnumerator Wait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end)
            yield return null;
    }
}
