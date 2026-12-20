using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// A bouncing spring creature must answer left and right in the air, and keep doing so when it is
// given a magnet mid-bounce (the magnet used to switch off the usual air rules, input included).
// Plays the tool test level (built by ToolSetupTool), attaches the spring to the first creature,
// waits until it is in the air, optionally attaches the magnet, then holds one direction and checks
// the creature moves that way. The first bounce goes straight up, so without input it stays put;
// each direction is a separate run, from rest.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter AirControlTests -testResults <results.xml> -logFile <log>
public class AirControlTests
{
    const string TestScene = "Assets/Remastered/Scenes/Test/ToolTest.unity";
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;
    const float HoldSeconds = 1.5f;
    const float MinMove = 0.5f;

    [UnityTest]
    public IEnumerator SpringAnswersInput([Values(false, true)] bool magnetInAir, [Values(-1f, 1f)] float direction)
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

        k.AddAttachment(EAttachmentType.Spring);
        // Wait for the first bounce to leave the ground.
        float groundY = k.transform.position.y;
        start = EditorApplication.timeSinceStartup;
        while (k.transform.position.y < groundY + 0.5f)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, 5f, "spring did not bounce");
            yield return null;
        }
        if (magnetInAir)
        {
            k.AddAttachment(EAttachmentType.Magnet);
            Assert.IsTrue(k.HasTool(EAttachmentType.Magnet), "magnet attached");
        }

        float before = k.transform.position.z;
        InputManager.Instance.simulatedMove = direction;
        var path = new System.Text.StringBuilder();
        double holdStart = EditorApplication.timeSinceStartup, nextLog = holdStart;
        while (EditorApplication.timeSinceStartup < holdStart + HoldSeconds)
        {
            if (EditorApplication.timeSinceStartup >= nextLog)
            {
                nextLog += 0.1;
                path.AppendFormat("  t={0:0.0} z={1:0.00} y={2:0.00} vz={3:0.0}\n", EditorApplication.timeSinceStartup - holdStart,
                    k.transform.position.z, k.transform.position.y, k.Body.linearVelocity.z);
            }
            yield return null;
        }
        InputManager.Instance.simulatedMove = 0f;
        float moved = k.transform.position.z - before;

        Debug.Log("AirControlTests " + (magnetInAir ? "spring + magnet" : "spring") + ", input " + direction
                  + ": moved " + moved.ToString("0.00") + " m\n" + path);
        Assert.AreEqual(KobotoState.Alive, k.currentState, "creature died");
        Assert.Greater(direction * moved, MinMove, "did not move the way the input pointed");
        yield return new ExitPlayMode();
    }

    static IEnumerator Wait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end)
            yield return null;
    }
}
