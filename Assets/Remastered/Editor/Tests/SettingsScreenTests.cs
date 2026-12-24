using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

// The settings screen: its button in the menus and in a level, the volumes, the touch style, shadows, and the
// switch that opens every level without touching the save. Puts the save file and settings back.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter SettingsScreenTests -testResults <results.xml> -logFile <log>
public class SettingsScreenTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;
    static readonly string[] Keys = { "VolumeMusic", "VolumeSfx", "MoveStrength", "MoveRampTime", "TouchStyle", "AllLevelsPlayable", "Shadows" };

    static string SavePath
    {
        get { return Path.Combine(Application.persistentDataPath, "Koboto", "kSave_v1_0.json"); }
    }

    // The backups are files, written only if they are not there yet: entering play mode reloads the
    // scripts, which loses fields and runs SetUp again, after the test has begun changing things.
    // The settings are written last, so if they are there both are.
    static string SaveBackup { get { return SavePath + ".settingstest"; } }
    static string SettingsBackup { get { return SavePath + ".settingstest.prefs"; } }

    [SetUp]
    public void KeepSaveAndSettings()
    {
        if (File.Exists(SettingsBackup)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
        if (File.Exists(SavePath)) File.Copy(SavePath, SaveBackup, true);
        else if (File.Exists(SaveBackup)) File.Delete(SaveBackup);
        File.WriteAllLines(SettingsBackup, Keys.Select(key => !PlayerPrefs.HasKey(key) ? ""
            : IsFloat(key) ? PlayerPrefs.GetFloat(key).ToString("R", CultureInfo.InvariantCulture)
            : PlayerPrefs.GetInt(key).ToString()).ToArray());

        // A new player's save and settings.
        if (File.Exists(SavePath)) File.Delete(SavePath);
        foreach (string key in Keys) PlayerPrefs.DeleteKey(key);
    }

    [TearDown]
    public void PutBack()
    {
        if (!File.Exists(SettingsBackup)) return;
        if (File.Exists(SaveBackup)) File.Copy(SaveBackup, SavePath, true);
        else if (File.Exists(SavePath)) File.Delete(SavePath);
        string[] values = File.ReadAllLines(SettingsBackup);
        for (int i = 0; i < Keys.Length; i++)
        {
            if (i >= values.Length || values[i] == "") PlayerPrefs.DeleteKey(Keys[i]);
            else if (IsFloat(Keys[i])) PlayerPrefs.SetFloat(Keys[i], float.Parse(values[i], CultureInfo.InvariantCulture));
            else PlayerPrefs.SetInt(Keys[i], int.Parse(values[i]));
        }
        PlayerPrefs.Save();
        File.Delete(SettingsBackup);
        if (File.Exists(SaveBackup)) File.Delete(SaveBackup);
    }

    static bool IsFloat(string key)
    {
        return key.StartsWith("Volume") || key.StartsWith("Move");
    }

    static AppController App { get { return AppController.Instance; } }
    static ProgressManager Progress { get { return ProgressManager.instance; } }

    static bool OnMenu
    {
        get
        {
            return App != null && !App.InTransition && GameManager.Instance != null
                && GameManager.Instance.currentState == EGameState.Unloaded && GameObject.Find("SettingsButton") != null;
        }
    }

    [UnityTest]
    public IEnumerator SettingsWorkEverywhere()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return WaitUntil(() => OnMenu && App.OnWorldSelect, "No settings button on world select");
        Assert.AreEqual(ETouchStyle.Magnets, TouchSettings.Style, "Magnets are the default");
        string before = File.ReadAllText(SavePath);

        // World select: open, volumes, style, all levels.
        Press("SettingsButton");
        yield return null;
        Assert.IsTrue(SettingsScreen.IsOpen, "Opened");
        Assert.AreEqual(0f, Time.timeScale, "Stopped");
        yield return CheckVolume("MusicSlider", "MusicVolume");
        yield return CheckVolume("SfxSlider", "SfxVolume");
        Assert.AreEqual(TouchSettings.DefaultRampTime, TouchSettings.RampTime, 0.001f, "Ramp at first");
        Press("RampSlider");
        Assert.AreEqual(TouchSettings.LongestRampTime * 0.5f, TouchSettings.RampTime, 0.011f, "Ramp pressed in the middle");
        Press("StrengthSlider");
        Assert.AreEqual(0.5f, TouchSettings.Strength, 0.026f, "Strength pressed in the middle");
        Press("Hold");
        Assert.AreEqual(ETouchStyle.Hold, TouchSettings.Style, "Style chosen");
        Press("Magnets");
        Assert.AreEqual(ETouchStyle.Magnets, TouchSettings.Style, "And back");
        Assert.AreEqual(ShadowQuality.All, QualitySettings.shadows, "Shadows at first");
        Press("Shadows");
        Assert.AreEqual(ShadowQuality.Disable, QualitySettings.shadows, "Shadows off");
        Assert.IsFalse(ShadowSettings.On, "Remembered");
        Assert.IsFalse(Progress.IsWorldUnlocked(3), "World 3 is locked in a new save");
        Press("AllLevels");
        Press("Close");
        Assert.AreEqual(1f, Time.timeScale, "Running again");
        yield return null;
        yield return WaitUntil(() => OnMenu && App.OnWorldSelect, "World select did not come back");
        yield return null;
        foreach (var w in Object.FindAnyObjectByType<WorldSelect>().worlds) Assert.IsTrue(w.unlocked, "World " + w.worldNumber + " open");

        // The arrows move along the worlds.
        Assert.IsNull(GameObject.Find("LeftArrow"), "Nothing left of World 1");
        Press("RightArrow");
        Press("RightArrow");
        yield return null;
        yield return null;
        Assert.IsNull(GameObject.Find("RightArrow"), "Nothing right of the last world");
        Press("LeftArrow");
        yield return null;
        yield return null;
        Assert.IsNotNull(GameObject.Find("RightArrow"), "Back one");

        // The world map has the button, and every house.
        App.LoadWorldMap(3);
        yield return null;
        yield return WaitUntil(() => OnMenu && !App.OnWorldSelect, "No settings button on the map");
        yield return null;
        Assert.AreEqual(ProgressManager.levelCounts[2], Object.FindObjectsByType<LevelSelector>(FindObjectsSortMode.None).Length, "Houses");

        // Its back button.
        Press("Worlds");
        yield return null;
        yield return WaitUntil(() => OnMenu && App.OnWorldSelect, "The map's button did not go back to world select");

        // A level: finding a token and finishing it changes nothing.
        App.PlayLevel(3, 2);
        yield return WaitUntil(() => GameManager.Instance != null && GameManager.Instance.currentState == EGameState.Play, "3-2 did not start");
        yield return null;
        yield return null;
        Progress.CollectBonusToken(3, 2, 0);
        Assert.IsFalse(Progress.GetBonusTokenCollected(3, 2, 0), "Token not kept");
        Press("SettingsButton");
        yield return null;
        Assert.AreEqual(0f, Time.timeScale, "The level stops");
        Assert.AreEqual(ShadowQuality.Disable, QualitySettings.shadows, "Shadows still off in a level");
        Press("Shadows");
        Assert.AreEqual(ShadowQuality.All, QualitySettings.shadows, "Shadows on again");
        Press("Shadows");
        Press("AllLevels"); // off again, in the middle of the level
        Press("Close");
        Progress.MarkCurrentLevelComplete();
        Assert.AreEqual(before, File.ReadAllText(SavePath), "The save is untouched");
        GameManager.Instance.Pause();
        yield return WaitUntil(() => GameManager.Instance.currentState == EGameState.Paused, "Did not pause");
        yield return null;
        Assert.IsNotNull(GameObject.Find("SettingsButton"), "Settings button while paused");
        GameManager.Instance.ReturnToMenu();
        yield return WaitUntil(() => App.InTransition, "Did not leave the level");
        yield return null;
        yield return WaitUntil(() => OnMenu, "Did not return to a menu");
        Assert.IsTrue(App.OnWorldSelect, "Back to world select, as the save has not opened World 3");
        Assert.IsFalse(Progress.IsWorldUnlocked(3), "World 3 locked again");
        Assert.AreEqual(1, ProgressManager.CurrentWorldNumber, "Where the save has got to");

        // Recording works again.
        Progress.SetCurrentLevel(1, 1);
        Progress.MarkCurrentLevelComplete();
        Assert.IsTrue(Progress.IsLevelUnlocked(1, 2), "1-2 opened");
        Assert.AreNotEqual(before, File.ReadAllText(SavePath), "Saved");
        yield return new ExitPlayMode();
        Assert.AreEqual(ShadowQuality.All, QualitySettings.shadows, "The project's own setting is left alone");
    }

    static IEnumerator CheckVolume(string sliderName, string parameter)
    {
        var mixer = Resources.Load<MusicPlayer>("Music/MusicPlayer").mixerGroup.audioMixer;
        var slider = GameObject.Find(sliderName).GetComponent<Slider>();
        Assert.AreEqual(1f, slider.value, "Full at first");
        Press(sliderName);
        yield return null;
        Assert.AreEqual(0.5f, slider.value, 0.02f, sliderName + " pressed in the middle");
        float db;
        Assert.IsTrue(mixer.GetFloat(parameter, out db), "The mixer has " + parameter);
        Assert.AreEqual(-6f, db, 0.4f, parameter + " at half");
        slider.value = 0f;
        mixer.GetFloat(parameter, out db);
        Assert.AreEqual(-80f, db, 0.1f, parameter + " silent");
        slider.value = 1f;
        mixer.GetFloat(parameter, out db);
        Assert.AreEqual(0f, db, 0.1f, parameter + " full");
    }

    // Presses the middle of a control as a finger would, so it must be the topmost thing there.
    static void Press(string controlName)
    {
        GameObject target = GameObject.Find(controlName);
        Assert.IsNotNull(target, "No " + controlName);
        Canvas.ForceUpdateCanvases();
        var corners = new Vector3[4];
        ((RectTransform)target.transform).GetWorldCorners(corners);
        Vector2 position = (corners[0] + corners[2]) * 0.5f;
        var finger = new PointerEventData(EventSystem.current)
        {
            pointerId = 0, position = position, pressPosition = position, button = PointerEventData.InputButton.Left
        };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(finger, hits);
        Assert.Greater(hits.Count, 0, "Nothing to press at " + position + " for " + controlName);
        GameObject hit = hits[0].gameObject;
        finger.pointerPressRaycast = finger.pointerCurrentRaycast = hits[0];
        Assert.IsTrue(hit.transform.IsChildOf(target.transform), hit.name + " is over " + controlName);
        ExecuteEvents.ExecuteHierarchy(hit, finger, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.ExecuteHierarchy(hit, finger, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.ExecuteHierarchy(hit, finger, ExecuteEvents.pointerClickHandler);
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
}
