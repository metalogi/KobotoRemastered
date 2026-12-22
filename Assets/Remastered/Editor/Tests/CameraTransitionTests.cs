using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// Camera changes asked for while the camera is still gliding from the last one: plays the tool test
// level and opens and closes the map without waiting.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter CameraTransitionTests -testResults <results.xml> -logFile <log>
public class CameraTransitionTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;

    // Not kept in locals that the waits use: entering play mode would lose them.
    static GameManager Game
    {
        get { return GameManager.Instance; }
    }

    static Level Level
    {
        get { return Game.currentLevel; }
    }

    static Vector3 View
    {
        get { return Level.cameraController.mainCamera.transform.position; }
    }

    [UnityTest]
    public IEnumerator ANewChangeTakesOver()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return WaitUntil(() => AppController.Instance != null && ProgressManager.instance != null, "AppController did not start");
        yield return Wait(2f);
        AppController.Instance.PlayToolTestLevel();
        yield return WaitUntil(() => Game != null && Level != null && Game.currentState == EGameState.Play, "Tool test level did not reach Play");

        // During the 2 second glide at the start of the level.
        yield return Wait(0.5f);
        Game.ShowMap();
        yield return WaitUntil(() => Game.currentState == EGameState.Map, "Did not show the map");
        yield return Wait(1f);
        CheckShowing(Level.mapCam, Level.gameCam, "Map opened at the start of the level");

        // Out of the map and straight back in: the view carries on from where it is, although the
        // map camera it is attached to is moved to look at the creature again.
        Game.HideMap();
        yield return WaitUntil(() => Game.currentState == EGameState.Play, "Did not leave the map");
        yield return Wait(0.1f);
        Vector3 before = View;
        Level.mapCam.SetFocus(Level.mapCam.transform.position, 60f);
        Level.cameraController.LerpToCamera("Map", 0.5f);
        Assert.AreEqual(0f, Vector3.Distance(before, View), 0.01f, "The view does not jump");
        yield return Wait(1f);
        CheckShowing(Level.mapCam, Level.gameCam, "Back to the map");

        // And changing to the game camera while on the way to the map.
        Level.cameraController.LerpToCamera("Game", 0.5f);
        yield return Wait(0.1f);
        Level.cameraController.LerpToCamera("Map", 0.5f);
        yield return Wait(0.1f);
        Level.cameraController.LerpToCamera("Game", 0.5f);
        yield return Wait(1f);
        CheckShowing(Level.gameCam, Level.mapCam, "Back to the game");
        yield return new ExitPlayMode();
    }

    static void CheckShowing(KCam shown, KCam other, string when)
    {
        Assert.AreEqual(shown.transform, Level.cameraController.mainCamera.transform.parent, when + ": the view follows " + shown.name);
        Assert.AreEqual(0f, Vector3.Distance(shown.transform.position, View), 0.01f, when + ": the view is at " + shown.name);
        Assert.IsTrue(shown.enabled, when + ": " + shown.name + " is on");
        Assert.IsFalse(other.enabled, when + ": " + other.name + " is off");
    }

    static IEnumerator WaitUntil(System.Func<bool> condition, string message)
    {
        double start = EditorApplication.timeSinceStartup;
        while (!condition())
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, message);
            yield return null;
        }
    }

    static IEnumerator Wait(float seconds)
    {
        float end = Time.time + seconds;
        double start = EditorApplication.timeSinceStartup;
        while (Time.time < end)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "Game time is not advancing");
            yield return null;
        }
    }
}
