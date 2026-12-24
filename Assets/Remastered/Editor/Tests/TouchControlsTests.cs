using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

// The on-screen steering controls: plays the tool test level (built by ToolSetupTool), works each one
// through the event system as a finger would, and checks the input, the creature and when it shows.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter TouchControlsTests -testResults <results.xml> -logFile <log>
public class TouchControlsTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;

    // Turning tilt on crashes the web build, so a saved choice of it must not come back.
    [Test]
    public void TiltIsNotRemembered()
    {
        const string key = "TouchStyle";
        bool had = PlayerPrefs.HasKey(key);
        int before = PlayerPrefs.GetInt(key);
        var loaded = typeof(TouchSettings).GetField("loaded", BindingFlags.NonPublic | BindingFlags.Static);
        try
        {
            PlayerPrefs.SetInt(key, (int)ETouchStyle.Tilt);
            loaded.SetValue(null, false);
            Assert.AreEqual(ETouchStyle.Magnets, TouchSettings.Style, "A saved tilt is ignored");
            PlayerPrefs.DeleteKey(key);
            loaded.SetValue(null, false);
            Assert.AreEqual(ETouchStyle.Magnets, TouchSettings.Style, "The default");

            TouchSettings.Set(ETouchStyle.Tilt, TouchSettings.Strength);
            Assert.IsFalse(PlayerPrefs.HasKey(key), "Tilt is not saved");

            PlayerPrefs.SetInt(key, (int)ETouchStyle.Slider);
            loaded.SetValue(null, false);
            Assert.AreEqual(ETouchStyle.Slider, TouchSettings.Style, "The others are remembered");
            TouchSettings.Set(ETouchStyle.Magnets, TouchSettings.Strength);
            loaded.SetValue(null, false);
            Assert.AreEqual(ETouchStyle.Magnets, TouchSettings.Style, "Magnets are remembered");
        }
        finally
        {
            if (had) PlayerPrefs.SetInt(key, before);
            else PlayerPrefs.DeleteKey(key);
            loaded.SetValue(null, false);
        }
    }

    // Starts the game from Main, as a player does, then opens the test level.
    static IEnumerator StartLevel()
    {
        yield return WaitUntil(() => AppController.Instance != null && ProgressManager.instance != null, "AppController did not start");
        yield return Wait(2f);
        AppController.Instance.PlayToolTestLevel();
        yield return WaitUntil(() => GameManager.Instance != null && GameManager.Instance.currentLevel != null
            && GameManager.Instance.currentState == EGameState.Play
            && GameManager.Instance.currentLevel.kobotos != null
            && GameManager.Instance.currentLevel.kobotos.Count > 0, "Tool test level did not reach Play");
        yield return Wait(1f);
    }

    [UnityTest]
    public IEnumerator HoldingASidePushes()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        TouchSettings.Set(ETouchStyle.Hold, TouchSettings.DefaultStrength, false);
        yield return StartLevel();

        var hold = Object.FindAnyObjectByType<HoldControls>();
        Assert.IsNotNull(hold, "No hold controls on the HUD");
        Assert.IsFalse(hold.Visible, "Hidden until the screen is touched");
        hold.ShowForTouch();
        Assert.IsTrue(hold.Visible, "Shown after a touch");
        Assert.IsFalse(Object.FindAnyObjectByType<TouchSlider>().Visible, "Only the chosen control shows");
        yield return null;

        var kobotos = GameManager.Instance.currentLevel.kobotos;
        kobotos[0].AddAttachment(EAttachmentType.Wheels);
        yield return Wait(0.5f);

        var rightThumb = Press(0, new Vector2(0.75f, 0.3f), hold.gameObject);
        Assert.AreEqual(1f, SideControls.Direction, "Right");
        float startZ = kobotos[0].transform.position.z;
        yield return Wait(1f);
        Assert.AreEqual(TouchSettings.DefaultStrength, InputManager.Instance.Read().move, 0.001f, "The same as an arrow key");
        Assert.AreEqual(kobotos.Count(x => x.currentState == KobotoState.Alive), hold.ArrowsShown, "An arrow for every creature");
        float movedRight = kobotos[0].transform.position.z - startZ;

        // The other thumb goes down before the first lifts, then the first takes over again.
        var leftThumb = Press(1, new Vector2(0.25f, 0.3f), hold.gameObject);
        Assert.AreEqual(-1f, SideControls.Direction, "The last thumb down steers");
        startZ = kobotos[0].transform.position.z;
        yield return Wait(2f);
        float movedLeft = kobotos[0].transform.position.z - startZ;
        Debug.Log("[HoldControls] moved " + movedRight + " holding right, " + movedLeft + " holding left");
        Assert.Greater(movedRight, 0.5f, "The creature moved right");
        Assert.Less(movedLeft, 0f, "The creature moved left");
        ExecuteEvents.Execute(hold.gameObject, leftThumb, ExecuteEvents.pointerUpHandler);
        Assert.AreEqual(1f, SideControls.Direction, "Back to the first thumb");

        Drag(hold.gameObject, rightThumb, new Vector2(0.25f * Screen.width, 0.3f * Screen.height));
        Assert.AreEqual(-1f, SideControls.Direction, "Sliding across the middle changes direction");

        // The strength applies at once, and the settings screen stops the game and the input.
        TouchSettings.Set(ETouchStyle.Hold, 0.6f, false);
        yield return Wait(0.2f);
        Assert.AreEqual(-0.6f, InputManager.Instance.Read().move, 0.001f, "Strength");
        var settings = Object.FindAnyObjectByType<SettingsScreen>();
        settings.Open();
        yield return null;
        yield return null;
        Assert.AreEqual(0f, SideControls.Direction, "No input under the settings screen");
        Assert.AreEqual(0f, Time.timeScale, "Stopped");
        Assert.AreNotEqual(hold.gameObject, Raycast(new Vector2(Screen.width, Screen.height) * 0.3f).gameObject, "Presses do not reach the game");
        settings.Close();
        Assert.AreEqual(1f, Time.timeScale, "Running again");
        yield return null;
        yield return null;

        ExecuteEvents.Execute(hold.gameObject, rightThumb, ExecuteEvents.pointerUpHandler);
        Assert.AreEqual(0f, SideControls.Direction, "Released");
        yield return null;
        yield return null;
        Assert.AreEqual(0, hold.ArrowsShown, "No arrows");
        foreach (string button in new[] { "Pause", "Map" })
        {
            var corners = new Vector3[4];
            ((RectTransform)GameManager.Instance.gameUI.transform.Find(button)).GetWorldCorners(corners);
            Assert.AreNotEqual(hold.gameObject, Raycast((corners[0] + corners[2]) * 0.5f).gameObject, button + " button stays on top");
        }
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator MagnetsPull()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        TouchSettings.Set(ETouchStyle.Magnets, TouchSettings.DefaultStrength, false);
        yield return StartLevel();

        var magnets = Object.FindAnyObjectByType<MagnetControls>();
        Assert.IsNotNull(magnets, "No magnets on the HUD");
        magnets.ShowForTouch();
        Assert.IsTrue(magnets.Visible, "Shown after a touch");
        Assert.IsFalse(Object.FindAnyObjectByType<HoldControls>().Visible, "Only the chosen control shows");
        yield return null;

        var kobotos = GameManager.Instance.currentLevel.kobotos;
        kobotos[0].AddAttachment(EAttachmentType.Wheels);
        yield return Wait(0.5f);
        Assert.IsNull(magnets.Target, "No lines until a side is held");
        ToolsAreAboveTheMagnet("at rest", 0f);

        // The middle third, around the creature, does not steer.
        foreach (float x in new[] { 0.35f, 0.5f, 0.65f })
        {
            foreach (float y in new[] { 0.3f, 0.5f })
                Assert.AreNotEqual(magnets.gameObject, Raycast(new Vector2(x * Screen.width, y * Screen.height)).gameObject, "Nothing to press at " + x);
        }
        // A thumb that slides into it keeps pulling, and changes direction at the far side.
        var slid = Press(0, new Vector2(0.3f, 0.3f), magnets.gameObject);
        Assert.AreEqual(-1f, SideControls.Direction, "Left");
        Drag(magnets.gameObject, slid, new Vector2(0.6f * Screen.width, 0.3f * Screen.height));
        Assert.AreEqual(-1f, SideControls.Direction, "Still left in the middle");
        Drag(magnets.gameObject, slid, new Vector2(0.7f * Screen.width, 0.3f * Screen.height));
        Assert.AreEqual(1f, SideControls.Direction, "Right at the far side");
        ExecuteEvents.Execute(magnets.gameObject, slid, ExecuteEvents.pointerUpHandler);
        yield return Wait(0.5f);

        foreach (float side in new[] { 1f, -1f })
        {
            var thumb = Press(0, new Vector2(0.5f + 0.25f * side, 0.3f), magnets.gameObject);
            Assert.AreEqual(side, SideControls.Direction, "Direction");
            float startZ = kobotos[0].transform.position.z;
            yield return Wait(2f);
            Assert.AreEqual(TouchSettings.DefaultStrength * side, InputManager.Instance.Read().move, 0.001f, "The same as an arrow key");
            Koboto nearest = kobotos.Where(x => x.currentState == KobotoState.Alive).OrderBy(x => x.transform.position.z * side).Last();
            Assert.AreEqual(nearest, magnets.Target, "Lines from the creature nearest the magnet");
            if (side < 0f) Assert.AreEqual(0f, magnets.HeightError, 60f, "The magnet lines up with the creature");
            else Assert.Less(magnets.HeightError, 60f, "The magnet is not above the creature");
            ToolsAreAboveTheMagnet("held on side " + side, side > 0f ? 40f : 0f);
            float moved = (kobotos[0].transform.position.z - startZ) * side;
            Debug.Log("[MagnetControls] moved " + moved + " towards the magnet on side " + side);
            Assert.Greater(moved, 0f, "The creature moved towards the magnet");
            ExecuteEvents.Execute(magnets.gameObject, thumb, ExecuteEvents.pointerUpHandler);
            yield return null;
            yield return null;
            Assert.AreEqual(0f, SideControls.Direction, "Released");
            Assert.IsNull(magnets.Target, "No lines after letting go");
        }
        yield return new ExitPlayMode();
    }

    // On a level with two creatures, a tap near one selects it, wherever it is on the screen.
    [UnityTest]
    public IEnumerator TappingSelectsACreature()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        TouchSettings.Set(ETouchStyle.Magnets, TouchSettings.DefaultStrength, false);
        yield return WaitUntil(() => AppController.Instance != null && ProgressManager.instance != null, "AppController did not start");
        yield return Wait(2f);
        AppController.Instance.PlayTestScene("World1/Level17");
        yield return WaitUntil(() => Game != null && Game.currentLevel != null && Game.currentState == EGameState.Play
            && Game.currentLevel.kobotos != null && Game.currentLevel.kobotos.Count == 2, "The level did not start");
        yield return Wait(3f);

        Level level = Game.currentLevel;
        var magnets = Object.FindAnyObjectByType<MagnetControls>();
        var marker = Object.FindAnyObjectByType<SelectionMarker>();
        magnets.ShowForTouch();
        yield return null;
        yield return null;
        Koboto a = level.kobotos[0], b = level.kobotos[1];
        Assert.AreEqual(a, level.GetSelectedKoboto(), "The first to start with");
        Assert.AreEqual(a, marker.Target, "Marked");

        // A fingertip off its middle, away from the other creature.
        Vector2 offset = Vector2.right * (Mathf.Sign(OnScreen(b).x - OnScreen(a).x) * Screen.width * 0.04f);
        Tap(level, OnScreen(b) + offset);
        Assert.AreEqual(b, level.GetSelectedKoboto(), "Tapping near the second selects it");
        yield return null;
        yield return null;
        Assert.AreEqual(b, marker.Target, "The marker follows");
        Tap(level, OnScreen(a) - offset);
        Assert.AreEqual(a, level.GetSelectedKoboto(), "And back");
        Tap(level, new Vector2(Screen.width, Screen.height) * 0.02f);
        Assert.AreEqual(a, level.GetSelectedKoboto(), "Tapping elsewhere changes nothing");

        // Where holding steers, only a quick press selects.
        TouchSettings.Set(ETouchStyle.Hold, TouchSettings.DefaultStrength, false);
        Object.FindAnyObjectByType<HoldControls>().ShowForTouch();
        magnets.ShowForTouch();
        yield return null;
        Assert.IsTrue(SideControls.Steers(OnScreen(b)), "The whole screen steers");
        level.PressStarted(0, OnScreen(b));
        Assert.AreEqual(a, level.GetSelectedKoboto(), "Not until it lifts");
        yield return Wait(0.6f);
        level.PressEnded(0, OnScreen(b));
        Assert.AreEqual(a, level.GetSelectedKoboto(), "A long press only steers");
        Tap(level, OnScreen(b));
        Assert.AreEqual(b, level.GetSelectedKoboto(), "A tap selects");

        // Each magnet's lines go to the creature on its side, whichever is selected.
        TouchSettings.Set(ETouchStyle.Magnets, TouchSettings.DefaultStrength, false);
        yield return null;
        yield return null;
        foreach (float side in new[] { 1f, -1f })
        {
            var thumb = Press(0, new Vector2(0.5f + 0.4f * side, 0.2f), magnets.gameObject);
            yield return null;
            yield return null;
            Koboto nearest = OnScreen(a).x * side > OnScreen(b).x * side ? a : b;
            Assert.AreEqual(nearest, magnets.Target, "Lines on side " + side);
            ExecuteEvents.Execute(magnets.gameObject, thumb, ExecuteEvents.pointerUpHandler);
        }

        // Once the selected creature is home, the other is selected, with nothing left to choose.
        b.SetState(KobotoState.Rescued);
        yield return null;
        yield return null;
        Assert.AreEqual(a, level.GetSelectedKoboto(), "The one still out");
        Assert.IsNull(marker.Target, "No marker");
        yield return new ExitPlayMode();
    }

    static Vector2 OnScreen(Koboto koboto)
    {
        return Game.currentLevel.cameraController.mainCamera.WorldToScreenPoint(koboto.Center);
    }

    static void Tap(Level level, Vector2 position)
    {
        level.PressStarted(0, position);
        level.PressEnded(0, position);
    }

    // Presses at a position given as a fraction of the screen, checking what is there.
    static PointerEventData Press(int id, Vector2 at, GameObject expected)
    {
        var position = new Vector2(at.x * Screen.width, at.y * Screen.height);
        var finger = new PointerEventData(EventSystem.current) { pointerId = id, position = position };
        finger.pointerPressRaycast = finger.pointerCurrentRaycast = Raycast(position);
        Assert.AreEqual(expected, finger.pointerPressRaycast.gameObject, "What the touch reaches");
        ExecuteEvents.Execute(expected, finger, ExecuteEvents.pointerDownHandler);
        return finger;
    }

    // Up to three tools have large buttons, and four have smaller ones, on any screen.
    [Test]
    public void FewToolsAreLarger([Values(870f, 890f, 1020f, 1242f, 1656f)] float hudHeight)
    {
        float four = UIGame.ToolSize(4, hudHeight);
        Assert.That(four, Is.InRange(100f, 150f), "four tools");
        for (int tools = 1; tools <= 3; tools++)
        {
            float size = UIGame.ToolSize(tools, hudHeight);
            Assert.That(size, Is.InRange(175f, 210f), tools + " tools");
            Assert.LessOrEqual(size * tools + MagnetControls.RestingTop, hudHeight, tools + " tools end above the resting magnet");
        }
    }

    // The tool buttons end above the right magnet, whichever tools the level has; when held it may go
    // a little way behind the last (overlap, in HUD units).
    static void ToolsAreAboveTheMagnet(string when, float overlap)
    {
        var corners = new Vector3[4];
        var magnet = Object.FindAnyObjectByType<MagnetControls>().GetComponentsInChildren<RectTransform>()
            .Where(x => x.name == "Magnet").OrderBy(x => x.position.x).Last();
        magnet.GetWorldCorners(corners);
        float top = corners.Max(x => x.y) - overlap * magnet.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
        var buttons = Object.FindObjectsByType<UIAttachmentButton>(FindObjectsSortMode.None);
        Assert.Greater(buttons.Length, 0, "Tools shown");
        foreach (var button in buttons)
        {
            ((RectTransform)button.transform).GetWorldCorners(corners);
            Assert.GreaterOrEqual(corners.Min(x => x.y), top - 1f, button.name + " is above the magnet, " + when);
            Assert.Less(corners.Max(x => x.x), Screen.width, button.name + " is on the screen");
            Assert.Less(corners.Max(x => x.y), Screen.height, button.name + " is on the screen");
        }
    }

    [Test]
    public void SteeringEasesIn()
    {
        bool saved = PlayerPrefs.HasKey("MoveRampTime");
        float before = TouchSettings.RampTime;
        try
        {
            TouchSettings.RampTime = 0.1f;
            var ramp = new InputRamp();
            Assert.AreEqual(0f, ramp.Next(0f, 0.01f), "Nothing held");
            Assert.AreEqual(0.1f, ramp.Next(1f, 0.01f), 0.001f, "Starts gently, at once");
            for (int i = 0; i < 4; i++) ramp.Next(1f, 0.01f);
            Assert.AreEqual(0.6f, ramp.Next(1f, 0.01f), 0.001f, "Part way");
            for (int i = 0; i < 10; i++) ramp.Next(1f, 0.01f);
            Assert.AreEqual(1f, ramp.Next(1f, 0.01f), 0.001f, "Full");
            Assert.AreEqual(-0.1f, ramp.Next(-1f, 0.01f), 0.001f, "The other way starts again");
            Assert.AreEqual(0f, ramp.Next(0f, 0.01f), "Stops at once");
            TouchSettings.RampTime = 0f;
            Assert.AreEqual(1f, ramp.Next(1f, 0.01f), "No ramp");
        }
        finally
        {
            TouchSettings.RampTime = before;
            if (!saved) PlayerPrefs.DeleteKey("MoveRampTime");
        }
    }

    [Test]
    public void KeysSteerLikeTouch()
    {
        ETouchStyle style = TouchSettings.Style;
        float strength = TouchSettings.Strength;
        try
        {
            TouchSettings.Set(style, 0.8f, false);
            // A held key also pushes the axis all the way.
            Assert.AreEqual(0.8f, InputModuleKeys.Steer(false, true, false, 1f), 0.001f, "Right");
            Assert.AreEqual(-0.8f, InputModuleKeys.Steer(true, false, false, -1f), 0.001f, "Left");
            Assert.AreEqual(1f, InputModuleKeys.Steer(false, true, true, 1f), 0.001f, "Shift");
            Assert.AreEqual(0f, InputModuleKeys.Steer(true, true, false, 0f), 0.001f, "Both");
            Assert.AreEqual(-0.3f, InputModuleKeys.Steer(false, false, false, -0.3f), 0.001f, "Stick");
            TouchSettings.Set(style, 0.6f, false);
            Assert.AreEqual(0.6f, InputModuleKeys.Steer(false, true, false, 1f), 0.001f, "Follows the setting");
        }
        finally
        {
            TouchSettings.Set(style, strength, false);
        }
    }

    [UnityTest]
    public IEnumerator SliderSteers()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        TouchSettings.Set(ETouchStyle.Slider, TouchSettings.DefaultStrength, false);
        yield return StartLevel();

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
        Assert.AreEqual(TouchSettings.DefaultStrength, InputManager.Instance.Read().move, 0.001f, "The slider's end is the set strength");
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

        // Hidden and silent while paused, and a finger still down has to press again afterwards.
        GameManager.Instance.Pause();
        yield return WaitUntil(() => GameManager.Instance.currentState == EGameState.Paused, "Did not pause");
        yield return null;
        Assert.IsFalse(slider.Visible, "Hidden while paused");
        Assert.AreEqual(0f, TouchSlider.Value, "No input while paused");
        GameManager.Instance.ResumeCurrentLevel();
        yield return WaitUntil(() => GameManager.Instance.currentState == EGameState.Play, "Did not resume");
        yield return null;
        Assert.AreEqual(0f, TouchSlider.Value, "Let go by the pause");

        ExecuteEvents.ExecuteHierarchy(target, finger, ExecuteEvents.pointerUpHandler);
        Assert.AreEqual(0f, TouchSlider.Value, "Released");
        yield return new ExitPlayMode();
    }

    // Not kept in a local that the waits use: entering play mode would lose it.
    static GameManager Game
    {
        get { return GameManager.Instance; }
    }

    // A finger held down while the level restarts must not go on steering, in any touch style.
    [UnityTest]
    public IEnumerator RestartingLetsGo()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        TouchSettings.Set(ETouchStyle.Hold, TouchSettings.DefaultStrength, false);
        yield return StartLevel();

        foreach (ETouchStyle style in new[] { ETouchStyle.Hold, ETouchStyle.Magnets, ETouchStyle.Slider })
        {
            TouchSettings.Set(style, TouchSettings.DefaultStrength, false);
            TouchControl control = style == ETouchStyle.Hold ? Object.FindAnyObjectByType<HoldControls>()
                : style == ETouchStyle.Magnets ? (TouchControl)Object.FindAnyObjectByType<MagnetControls>()
                : Object.FindAnyObjectByType<TouchSlider>();
            control.ShowForTouch();
            yield return null;
            Vector2 at = PressPoint(control);

            // Dying.
            PointerEventData finger = Press(0, at, control.gameObject);
            yield return Wait(0.2f);
            Assert.AreNotEqual(0f, InputManager.Instance.Read().move, style + ": steers while held");
            Game.currentLevel.kobotos[0].SetState(KobotoState.Dead);
            yield return WaitUntil(() => Game.currentState == EGameState.Lost, style + ": did not lose");
            yield return WaitUntil(() => Game.currentState == EGameState.Play, style + ": did not restart");
            yield return CheckLetGo(control, finger, style + " after dying");

            // It works again when pressed again, and the old finger lifting does no harm.
            ExecuteEvents.Execute(control.gameObject, finger, ExecuteEvents.pointerUpHandler);
            finger = Press(1, at, control.gameObject);
            yield return Wait(0.2f);
            Assert.AreNotEqual(0f, InputManager.Instance.Read().move, style + ": steers when pressed again");

            // The restart button in the pause menu.
            Game.Pause();
            yield return WaitUntil(() => Game.currentState == EGameState.Paused, style + ": did not pause");
            Game.RestartCurrentLevel();
            yield return WaitUntil(() => Game.currentState == EGameState.Play, style + ": did not restart from pause");
            yield return CheckLetGo(control, finger, style + " after restarting");
            ExecuteEvents.Execute(control.gameObject, finger, ExecuteEvents.pointerUpHandler);
        }
        yield return new ExitPlayMode();
    }

    // With the finger still down, and moving a little as real ones do.
    static IEnumerator CheckLetGo(TouchControl control, PointerEventData finger, string when)
    {
        yield return Wait(0.2f);
        Drag(control.gameObject, finger, finger.position + Vector2.right);
        yield return Wait(0.2f);
        Assert.IsTrue(control.Visible, when + ": showing");
        Assert.AreEqual(0f, InputManager.Instance.Read().move, when + ": no input");
    }

    // Somewhere on the control that steers, as a fraction of the screen.
    static Vector2 PressPoint(TouchControl control)
    {
        if (!(control is TouchSlider)) return new Vector2(0.75f, 0.3f);
        var corners = new Vector3[4];
        ((RectTransform)control.transform).GetWorldCorners(corners);
        return new Vector2(Mathf.Lerp(corners[0].x, corners[2].x, 0.75f) / Screen.width,
            Mathf.Lerp(corners[0].y, corners[2].y, 0.5f) / Screen.height);
    }

    // Leaving the map with a finger still dragging it ends the drag, so coming back does not make the
    // map jump.
    [UnityTest]
    public IEnumerator LeavingTheMapEndsItsDrag()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return StartLevel();
        yield return Wait(2f); // the camera is still gliding into place, and takes no other change until then
        DragCam map = Game.currentLevel.mapCam;
        yield return ShowMap();

        var finger = new PointerEventData(EventSystem.current) { pointerId = 0, position = new Vector2(Screen.width, Screen.height) * 0.5f };
        UIEvents.Trigger(EPointerEvent.DragStart, finger);
        Vector3 before = map.transform.position;
        DragMap(finger);
        Assert.Greater(Vector3.Distance(before, map.transform.position), 0.1f, "The map follows the finger");

        Game.HideMap();
        yield return WaitUntil(() => Game.currentState == EGameState.Play, "Did not leave the map");
        yield return Wait(1f);
        yield return ShowMap();
        before = map.transform.position;
        DragMap(finger);
        Assert.AreEqual(0f, Vector3.Distance(before, map.transform.position), 0.001f, "The old drag has ended");

        UIEvents.Trigger(EPointerEvent.DragEnd, finger);
        UIEvents.Trigger(EPointerEvent.DragStart, finger);
        DragMap(finger);
        Assert.Greater(Vector3.Distance(before, map.transform.position), 0.1f, "A new drag works");
        yield return new ExitPlayMode();
    }

    static IEnumerator ShowMap()
    {
        Game.ShowMap();
        yield return WaitUntil(() => Game.currentState == EGameState.Map, "Did not show the map");
        yield return Wait(1f);
    }

    static void DragMap(PointerEventData finger)
    {
        finger.delta = new Vector2(Screen.width * 0.05f, 0f);
        finger.position += finger.delta;
        UIEvents.Trigger(EPointerEvent.Drag, finger);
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
