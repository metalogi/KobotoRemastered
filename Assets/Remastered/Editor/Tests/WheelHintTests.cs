using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Pushing a creature that has nothing to move with points out the wheels button after about a second,
// if the level has wheels. Plays the tool test level.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter WheelHintTests -testResults <results.xml> -logFile <log>
public class WheelHintTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 60f;

    [UnityTest]
    public IEnumerator PointsOutTheWheels([Values(EAttachmentType.Wheels, EAttachmentType.DoubleWheels)] EAttachmentType tool)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return StartLevel(tool, EAttachmentType.Spring);
        Koboto k = Level.GetSelectedKoboto();
        WheelHint hint = Object.FindAnyObjectByType<WheelHint>();
        Assert.IsNotNull(hint, "hint on the HUD");

        // A short push does nothing.
        InputManager.Instance.simulatedMove = 1f;
        yield return Wait(0.6f);
        Assert.IsNull(hint.Target, "not at once");
        InputManager.Instance.simulatedMove = 0f;
        yield return Wait(0.3f);
        InputManager.Instance.simulatedMove = 1f;
        yield return Wait(0.6f);
        Assert.IsNull(hint.Target, "short pushes do not add up");

        yield return Wait(0.8f);
        Assert.IsNotNull(hint.Target, "shown after holding");
        Assert.AreEqual(tool, hint.Target.attachmentType);

        // The button grows and shrinks, and its middle stays put.
        var button = (RectTransform)hint.Target.transform;
        Vector3 middle = Middle(button);
        float smallest = 10f, biggest = 0f, moved = 0f;
        double end = EditorApplication.timeSinceStartup + 1.5;
        while (EditorApplication.timeSinceStartup < end)
        {
            yield return null;
            smallest = Mathf.Min(smallest, button.localScale.x);
            biggest = Mathf.Max(biggest, button.localScale.x);
            moved = Mathf.Max(moved, Vector3.Distance(middle, Middle(button)));
        }
        Assert.Less(smallest, 1.03f, "pulses down");
        Assert.Greater(biggest, 1.15f, "pulses up");
        Assert.Less(moved, 0.1f, "pulses about its middle");
        var arrow = (RectTransform)hint.transform.Find("Arrow");
        Assert.Less(Middle(arrow).x, middle.x, "arrow on the left, pointing right");
        Assert.AreEqual(middle.y, Middle(arrow).y, 1f, "arrow level with the button");
        Assert.AreEqual(1f, hint.GetComponent<CanvasGroup>().alpha, 0.01f, "arrow showing");

        // Stays a moment, then goes.
        InputManager.Instance.simulatedMove = 0f;
        yield return Wait(0.7f);
        Assert.IsNotNull(hint.Target, "stays for a moment");
        yield return Wait(1.5f);
        Assert.IsNull(hint.Target, "goes once the push has stopped");
        Assert.AreEqual(Vector3.one, button.localScale, "button back to its size");

        // Taking the hint ends it.
        InputManager.Instance.simulatedMove = 1f;
        yield return Wait(1.5f);
        Assert.IsNotNull(hint.Target, "shown again");
        button.GetComponent<Button>().onClick.Invoke();
        Assert.IsTrue(k.HasTool(tool), "the button added the wheels");
        Assert.IsNull(hint.Target, "goes at once");
        Assert.AreEqual(Vector3.one, button.localScale, "button back to its size");
        yield return Wait(1.5f);
        InputManager.Instance.simulatedMove = 0f;
        Assert.IsNull(hint.Target, "not with wheels on");

        // A restart takes the wheels off too, but the player has not.
        GameManager.Instance.RestartCurrentLevel();
        yield return Wait(1.5f);
        InputManager.Instance.simulatedMove = 1f;
        yield return Wait(1.5f);
        Assert.IsNotNull(hint.Target, "shown again after a restart");
        InputManager.Instance.simulatedMove = 0f;

        // Putting wheels on and taking them off shows that the player knows, until the level starts again.
        button.GetComponent<Button>().onClick.Invoke();
        yield return Wait(0.5f);
        button.GetComponent<Button>().onClick.Invoke();
        k = Level.GetSelectedKoboto();
        Assert.IsFalse(k.HasTool(tool), "the button took the wheels off");
        yield return Wait(1.5f);
        InputManager.Instance.simulatedMove = 1f;
        yield return Wait(2f);
        Assert.IsTrue(k.PushedInPlace, "pushing in place");
        Assert.IsNull(hint.Target, "not once wheels have been taken off");
        GameManager.Instance.Pause();
        yield return Wait(0.5f);
        GameManager.Instance.ResumeCurrentLevel();
        yield return Wait(2f);
        Assert.IsTrue(k.PushedInPlace, "pushing in place");
        Assert.IsNull(hint.Target, "nor after a pause");

        GameManager.Instance.RestartCurrentLevel();
        yield return Wait(3f);
        Assert.IsNotNull(hint.Target, "shown again after a restart");

        // The same after dying.
        InputManager.Instance.simulatedMove = 0f;
        button.GetComponent<Button>().onClick.Invoke();
        yield return Wait(0.5f);
        button.GetComponent<Button>().onClick.Invoke();
        Assert.IsFalse(Level.ShowsWheelHint, "off again once wheels have been taken off");
        k = Level.GetSelectedKoboto();
        k.Kill(KobotoDeath.Lost, null);
        yield return WaitForRespawn(k);
        yield return Wait(1f);
        InputManager.Instance.simulatedMove = 1f;
        yield return Wait(2f);
        Assert.IsNotNull(hint.Target, "shown again after dying");
        InputManager.Instance.simulatedMove = 0f;
        yield return new ExitPlayMode();
    }

    // GameData switches the hint per world.
    [UnityTest]
    public IEnumerator FollowsTheWorldsSwitch([Values(false, true)] bool on)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        WorldData world = ProgressManager.GetWorldData(1);
        bool before = world.wheelHint;
        world.wheelHint = on;
        try
        {
            yield return StartScene("World1/Level06", EAttachmentType.Wheels);
            InputManager.Instance.simulatedMove = 1f;
            yield return Wait(2f);
            Assert.IsTrue(Level.GetSelectedKoboto().PushedInPlace, "pushing in place");
            Assert.AreEqual(on, Object.FindAnyObjectByType<WheelHint>().Target != null, "hint shown");
        }
        finally
        {
            InputManager.Instance.simulatedMove = 0f;
            world.wheelHint = before;
        }
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator NothingWithoutWheels()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return StartLevel(EAttachmentType.Spring);
        InputManager.Instance.simulatedMove = 1f;
        yield return Wait(2f);
        Assert.IsTrue(Level.GetSelectedKoboto().PushedInPlace, "pushing in place");
        InputManager.Instance.simulatedMove = 0f;
        Assert.IsNull(Object.FindAnyObjectByType<WheelHint>().Target, "no wheels to point out");
        yield return new ExitPlayMode();
    }

    static Level Level
    {
        get { return GameManager.Instance.currentLevel; }
    }

    static Vector3 Middle(RectTransform rt)
    {
        return rt.TransformPoint(rt.rect.center);
    }

    // Starts the tool test level with only these tools' buttons.
    static IEnumerator StartLevel(params EAttachmentType[] tools)
    {
        return StartScene(AppController.ToolTestScenePath, tools);
    }

    static IEnumerator StartScene(string scene, params EAttachmentType[] tools)
    {
        yield return WaitUntil(() => AppController.Instance != null && ProgressManager.instance != null, "AppController did not start");
        yield return Wait(2f);
        AppController.Instance.PlayTestScene(scene);
        yield return WaitUntil(() => GameManager.Instance != null && Level != null && Level.kobotos != null
            && Level.kobotos.Count > 0 && GameManager.Instance.currentState == EGameState.Play, scene + " did not reach Play");
        foreach (var button in Object.FindObjectsByType<UIAttachmentButton>(FindObjectsInactive.Include))
        {
            button.Show(System.Array.IndexOf(tools, button.attachmentType) >= 0);
        }
        yield return Wait(1.5f);
    }

    // Not a lambda in the test itself: entering play mode would lose the variables it captured.
    static IEnumerator WaitForRespawn(Koboto dead)
    {
        return WaitUntil(() => GameManager.Instance.currentState == EGameState.Play
            && Level.GetSelectedKoboto() != dead, "Did not start again after dying");
    }

    static IEnumerator WaitUntil(System.Func<bool> done, string message)
    {
        double start = EditorApplication.timeSinceStartup;
        while (!done())
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, message);
            yield return null;
        }
    }

    static IEnumerator Wait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end)
            yield return null;
    }
}
