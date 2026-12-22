using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

// The on-screen thumb slider: plays the tool test level (built by ToolSetupTool), drags the slider
// through the event system as a finger would, and checks the input, the creature and when it shows.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter TouchSliderTests -testResults <results.xml> -logFile <log>
public class TouchSliderTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;

    [UnityTest]
    public IEnumerator SliderSteers()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return WaitUntil(() => AppController.Instance != null && ProgressManager.instance != null, "AppController did not start");
        yield return Wait(2f);
        AppController.Instance.PlayToolTestLevel();
        yield return WaitUntil(() => GameManager.Instance != null && GameManager.Instance.currentLevel != null
            && GameManager.Instance.currentState == EGameState.Play
            && GameManager.Instance.currentLevel.kobotos != null
            && GameManager.Instance.currentLevel.kobotos.Count > 0, "Tool test level did not reach Play");
        yield return Wait(1f);

        var slider = Object.FindAnyObjectByType<TouchSlider>();
        Assert.IsNotNull(slider, "No slider on the HUD");
        Assert.IsFalse(slider.Visible, "Hidden until the screen is touched");
        slider.ShowForTouch();
        Assert.IsTrue(slider.Visible, "Shown after a touch");
        yield return null;

        var rect = (RectTransform)slider.transform;
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        Vector2 middle = (corners[0] + corners[2]) * 0.5f;
        float scale = (corners[2].x - corners[0].x) / rect.rect.width;
        Assert.IsTrue(Level.IsOverControl(middle), "The slider counts as a control");
        Assert.IsFalse(Level.IsOverControl(new Vector2(Screen.width, Screen.height) * 0.5f), "The middle of the screen does not");
        ((RectTransform)GameManager.Instance.gameUI.transform.Find("Pause")).GetWorldCorners(corners);
        Assert.AreNotEqual(slider.gameObject, Raycast((corners[0] + corners[2]) * 0.5f).gameObject, "The slider does not cover the pause button");

        Koboto k = GameManager.Instance.currentLevel.kobotos[0];
        k.AddAttachment(EAttachmentType.Wheels);
        yield return Wait(0.5f);

        // Press in the middle, then drag to the right, half way, and past the left end.
        var finger = new PointerEventData(EventSystem.current) { pointerId = 0, position = middle };
        finger.pointerPressRaycast = finger.pointerCurrentRaycast = Raycast(middle);
        GameObject target = finger.pointerPressRaycast.gameObject;
        Assert.AreEqual(slider.gameObject, target, "A touch on the slider reaches it");
        ExecuteEvents.ExecuteHierarchy(target, finger, ExecuteEvents.pointerDownHandler);
        Assert.AreEqual(0f, TouchSlider.Value, "Middle");

        float startZ = k.transform.position.z;
        Drag(target, finger, middle + Vector2.right * 1000f * scale);
        Assert.AreEqual(1f, TouchSlider.Value, 0.001f, "Full right");
        yield return Wait(1f);
        Assert.AreEqual(1f, InputManager.Instance.Read().move, 0.05f, "The game's input follows the slider");
        float movedRight = k.transform.position.z - startZ;

        Drag(target, finger, middle + Vector2.right * 115f * scale);
        Assert.That(TouchSlider.Value, Is.InRange(0.4f, 0.55f), "Half right is analogue");

        // A second finger neither takes over nor releases the first.
        var second = new PointerEventData(EventSystem.current) { pointerId = 1, position = middle };
        ExecuteEvents.ExecuteHierarchy(target, second, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.ExecuteHierarchy(target, second, ExecuteEvents.pointerUpHandler);
        Assert.That(TouchSlider.Value, Is.InRange(0.4f, 0.55f), "A second finger is ignored");

        startZ = k.transform.position.z;
        Drag(target, finger, middle + Vector2.left * 1000f * scale);
        Assert.AreEqual(-1f, TouchSlider.Value, 0.001f, "Full left");
        yield return Wait(2f);
        float movedLeft = k.transform.position.z - startZ;
        Debug.Log("[TouchSlider] moved " + movedRight + " holding right, " + movedLeft + " holding left");
        Assert.Greater(Mathf.Abs(movedRight), 0.5f, "The creature moved");
        Assert.Less(movedRight * movedLeft, 0f, "The creature moved the other way");

        // Hidden and silent while paused; a finger still down carries on afterwards.
        GameManager.Instance.Pause();
        yield return WaitUntil(() => GameManager.Instance.currentState == EGameState.Paused, "Did not pause");
        yield return null;
        Assert.IsFalse(slider.Visible, "Hidden while paused");
        Assert.AreEqual(0f, TouchSlider.Value, "No input while paused");
        GameManager.Instance.ResumeCurrentLevel();
        yield return WaitUntil(() => GameManager.Instance.currentState == EGameState.Play, "Did not resume");
        yield return null;
        Assert.AreEqual(-1f, TouchSlider.Value, 0.001f, "Still held after the pause");

        ExecuteEvents.ExecuteHierarchy(target, finger, ExecuteEvents.pointerUpHandler);
        Assert.AreEqual(0f, TouchSlider.Value, "Released");
        yield return new ExitPlayMode();
    }

    static void Drag(GameObject target, PointerEventData finger, Vector2 to)
    {
        finger.position = to;
        ExecuteEvents.ExecuteHierarchy(target, finger, ExecuteEvents.dragHandler);
    }

    static RaycastResult Raycast(Vector2 position)
    {
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, hits);
        return hits.Count > 0 ? hits[0] : new RaycastResult();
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
