using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// The view must follow the window's shape during play (a phone turned round, a browser window
// resized) instead of stretching. Plays World 1 level 3 and points its camera at a wide, then a tall
// target, once during the move from the intro to the game view and once after it.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter CameraAspectTests -testResults <results.xml> -logFile <log>
public class CameraAspectTests
{
    const float Timeout = 40f;

    [UnityTest]
    public IEnumerator CameraFollowsTheWindowShape([Values(0.2f, 5f)] float secondsIntoPlay)
    {
        EditorSceneManager.OpenScene("Assets/Remastered/Scenes/Main.unity");
        yield return new EnterPlayMode();
        yield return Wait(3f);
        AppController.Instance.PlayLevel(1, 3);
        double start = EditorApplication.timeSinceStartup;
        while (GameManager.Instance.currentState != EGameState.Play)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "Level did not reach Play");
            yield return null;
        }
        yield return Wait(secondsIntoPlay);

        Camera camera = GameManager.Instance.currentLevel.cameraController.mainCamera;
        var wide = new RenderTexture(800, 400, 24);
        var tall = new RenderTexture(400, 800, 24);
        camera.targetTexture = wide;
        yield return null;
        float wideAspect = camera.aspect;
        camera.targetTexture = tall;
        yield return null;
        float tallAspect = camera.aspect;
        camera.targetTexture = null;
        Object.Destroy(wide);
        Object.Destroy(tall);

        Assert.AreEqual(2f, wideAspect, 0.01f, "Wide window");
        Assert.AreEqual(0.5f, tallAspect, 0.01f, "Tall window");
        yield return new ExitPlayMode();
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
