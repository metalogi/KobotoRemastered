using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// A creature that lands or lies on its side must right itself to the ground, whatever tool it has
// and whatever the player is pressing. Plays the tool test level (built by ToolSetupTool), puts the
// first creature on its side, or drops it tilted, on the flat ground at its spawn point, and fails if
// it stays on its side (more than 60 degrees from the ground normal, and not moving) for too long.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter UprightTests -testResults <results.xml> -logFile <log>
public class UprightTests
{
    const string TestScene = "Assets/Remastered/Scenes/Test/ToolTest.unity";
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;
    const float RunSeconds = 4f;
    const float MaxStuckSeconds = 1f;

    public enum Pose { SideLeft, SideRight, DropTiltedLeft, DropTiltedRight }

    static readonly Pose[] Poses = { Pose.SideLeft, Pose.SideRight, Pose.DropTiltedLeft, Pose.DropTiltedRight };
    static readonly float[] Inputs = { -1f, 0f, 1f };

    [UnityTest]
    public IEnumerator RightsItself([ValueSource(nameof(Poses))] Pose pose, [ValueSource(nameof(Inputs))] float input, [Values(false, true)] bool spring)
    {
        Assert.IsTrue(System.IO.File.Exists(TestScene), "Run Koboto > Tools > Build Tool Test Level first");
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();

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
        Koboto k = GameManager.Instance.currentLevel.kobotos[0];
        yield return Wait(1f);

        // The ground under the creature.
        RaycastHit hit;
        Assert.IsTrue(Physics.Raycast(k.transform.position + Vector3.up * 2f, Vector3.down, out hit, 10f, LayerMask.GetMask("Default")), "ground under the creature");
        Vector3 ground = hit.point;
        Vector3 normal = hit.normal;

        if (spring) k.AddAttachment(EAttachmentType.Spring);
        yield return Wait(0.2f);

        float side = (pose == Pose.SideLeft || pose == Pose.DropTiltedLeft) ? 1f : -1f;
        bool drop = pose == Pose.DropTiltedLeft || pose == Pose.DropTiltedRight;
        Quaternion rot = Quaternion.AngleAxis(side * (drop ? 75f : 90f), Vector3.right);
        Vector3 pos = ground + Vector3.up * (drop ? 2.5f : 0.5f);
        k.Body.linearVelocity = drop ? new Vector3(0f, -2f, side * -3f) : Vector3.zero;
        k.Body.angularVelocity = Vector3.zero;
        k.Body.position = pos;
        k.Body.rotation = rot;
        k.transform.SetPositionAndRotation(pos, rot);
        Physics.SyncTransforms();
        InputManager.Instance.simulatedMove = input;

        float stuck = 0f, worstStuck = 0f, lastLog = -1f, t = 0f;
        var log = new System.Text.StringBuilder();
        var sensorsField = typeof(Koboto).GetField("sensors", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        double last = EditorApplication.timeSinceStartup;
        double end = last + RunSeconds;
        while (EditorApplication.timeSinceStartup < end && k.currentState == KobotoState.Alive)
        {
            yield return null;
            float dt = (float)(EditorApplication.timeSinceStartup - last);
            last = EditorApplication.timeSinceStartup;
            t += dt;
            float angle = Vector3.Angle(k.transform.up, normal);
            bool still = k.Body.linearVelocity.magnitude < 1f;
            stuck = angle > 60f && still ? stuck + dt : 0f;
            worstStuck = Mathf.Max(worstStuck, stuck);
            if (t - lastLog >= 0.25f)
            {
                lastLog = t;
                var s = sensorsField.GetValue(k) as KobotoSensor;
                log.AppendFormat("t={0:0.00} angle={1:0} angVel={2:0.0} vel={3:0.0} onGround={4} closeToGround={5} dist={6:0.00} inAir={7:0.00}\n",
                    t, Utils.AngleFromWorldUp(k.transform.up), k.Body.angularVelocity.x, k.Body.linearVelocity.magnitude,
                    s.onGround, s.closeToGround, s.distanceToGround, s.inAirTime);
            }
        }
        InputManager.Instance.simulatedMove = 0f;
        Debug.Log("UprightTests " + pose + " input " + input + (spring ? " spring" : "") + ": longest on its side " + worstStuck.ToString("0.00") + " s\n" + log);

        Assert.AreEqual(KobotoState.Alive, k.currentState, "creature died");
        Assert.LessOrEqual(worstStuck, MaxStuckSeconds, "stayed on its side\n" + log);
        yield return new ExitPlayMode();
    }

    static IEnumerator Wait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end)
            yield return null;
    }
}
