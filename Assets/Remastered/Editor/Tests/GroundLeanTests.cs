using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// A creature on the ground with nothing to move with leans towards the player's push about its
// bottom edge on that side, drops back when the push stops, and never moves along the ground.
// With a tool that moves it on the ground it does not lean. Plays the tool test level.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter GroundLeanTests -testResults <results.xml> -logFile <log>
public class GroundLeanTests
{
    const string TestScene = "Assets/Remastered/Scenes/Test/ToolTest.unity";
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;
    const float MaxDrift = 0.01f;

    public enum Tool { None, Magnet, Hammer, Catapult, Parachute, Wheels, DoubleWheels, Spring }

    [UnityTest]
    public IEnumerator LeansOnTheSpot(
        [Values(Tool.None, Tool.Magnet, Tool.Hammer, Tool.Catapult, Tool.Parachute)] Tool tool,
        [Values(-1f, 1f)] float input)
    {
        Assert.IsTrue(System.IO.File.Exists(TestScene), "Run Koboto > Tools > Build Tool Test Level first");
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return StartLevel(tool);
        Koboto k = Creature;
        Transform model = k.rotatePivot.GetChild(0);
        BoxCollider box = k.boxCollider;
        Vector3 edge = box.center + new Vector3(0f, -0.5f * box.size.y, input * 0.5f * box.size.z);
        Vector3 edgeOnModel = model.InverseTransformPoint(k.transform.TransformPoint(edge));
        Vector3 start = k.Body.position;
        Vector3 startUp = k.transform.up;

        InputManager.Instance.simulatedMove = input;
        float drift = 0f;
        double end = EditorApplication.timeSinceStartup + 1.5;
        while (EditorApplication.timeSinceStartup < end)
        {
            yield return null;
            drift = Mathf.Max(drift, Vector3.Distance(k.Body.position, start));
        }
        float full = k.GetComponent<KobotoParameters>().groundLeanAngle;
        float modelAngle = Vector3.SignedAngle(k.transform.up, model.up, Vector3.right);
        float edgeError = Vector3.Distance(k.transform.TransformPoint(edge), model.TransformPoint(edgeOnModel));
        float hammerError = 0f;
        AttachmentHammer hammer = k.GetComponentInChildren<AttachmentHammer>();
        if (hammer != null)
        {
            hammerError = Vector3.Distance(hammer.transform.position, hammer.transform.parent.position);
        }

        InputManager.Instance.simulatedMove = 0f;
        end = EditorApplication.timeSinceStartup + 1.0;
        while (EditorApplication.timeSinceStartup < end)
        {
            yield return null;
            drift = Mathf.Max(drift, Vector3.Distance(k.Body.position, start));
        }
        Debug.Log(string.Format("GroundLeanTests {0} {1}: angle {2:0.00}, edge moved {3:0.0000}, drift {4:0.0000}, hammer off mount {5:0.0000}, after release {6:0.00}",
            tool, input, modelAngle, edgeError, drift, hammerError, k.Lean.Angle));

        Assert.AreEqual(input * full, modelAngle, 0.5f, "leans towards the push");
        Assert.Less(edgeError, 0.005f, "pivots about the edge on that side");
        Assert.Less(hammerError, 0.03f, "hammer stays on its mount");
        Assert.AreEqual(0f, k.Lean.Angle, 0.01f, "drops back when the push stops");
        Assert.AreEqual(Quaternion.identity, model.localRotation, "back exactly in place");
        Assert.Less(drift, MaxDrift, "stays where it is");
        Assert.Less(Vector3.Angle(startUp, k.transform.up), 0.5f, "body stays upright");
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator ReversingSwapsEdges()
    {
        Assert.IsTrue(System.IO.File.Exists(TestScene), "Run Koboto > Tools > Build Tool Test Level first");
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return StartLevel(Tool.None);
        Koboto k = Creature;
        Vector3 start = k.Body.position;
        InputManager.Instance.simulatedMove = 1f;
        yield return Wait(1f);
        Assert.Greater(k.Lean.Angle, 5f);
        InputManager.Instance.simulatedMove = -1f;
        yield return Wait(1f);
        InputManager.Instance.simulatedMove = 0f;
        Assert.Less(k.Lean.Angle, -5f);
        Assert.Less(Vector3.Distance(k.Body.position, start), MaxDrift, "stays where it is");
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator DoesNotLeanWithGroundTool([Values(Tool.Wheels, Tool.DoubleWheels, Tool.Spring)] Tool tool)
    {
        Assert.IsTrue(System.IO.File.Exists(TestScene), "Run Koboto > Tools > Build Tool Test Level first");
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return StartLevel(tool);
        Koboto k = Creature;
        InputManager.Instance.simulatedMove = 1f;
        float most = 0f;
        double end = EditorApplication.timeSinceStartup + 0.75;
        while (EditorApplication.timeSinceStartup < end)
        {
            yield return null;
            most = Mathf.Max(most, Mathf.Abs(k.Lean.Angle));
        }
        InputManager.Instance.simulatedMove = 0f;
        Assert.AreEqual(0f, most, "no lean with " + tool);
        yield return new ExitPlayMode();
    }

    static Koboto Creature
    {
        get { return GameManager.Instance.currentLevel.kobotos[0]; }
    }

    static IEnumerator StartLevel(Tool tool)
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
               || GameManager.Instance.currentLevel.kobotos.Count < 1)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "Tool test level did not reach Play");
            yield return null;
        }
        yield return Wait(1f);
        if (tool != Tool.None)
        {
            Creature.AddAttachment((EAttachmentType)System.Enum.Parse(typeof(EAttachmentType), tool.ToString()));
        }
        // Long enough for the hammer's first swing, and to settle on the tool's own collider.
        yield return Wait(tool == Tool.Spring ? 0f : 2f);
    }

    static IEnumerator Wait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end)
            yield return null;
    }
}
