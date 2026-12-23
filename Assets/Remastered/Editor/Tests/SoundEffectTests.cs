using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Sound effects: every one has a clip, tools are 2D and level objects positional on the SFX group, and
// in play the tools, buttons, creatures and fireworks sound when they should. How they sound is for ears.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter SoundEffectTests -testResults <results.xml> -logFile <log>
public class SoundEffectTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;

    static readonly List<ESound> played = new List<ESound>();

    static void Record(ESound sound) { played.Add(sound); }

    static void Listen()
    {
        played.Clear();
        Sfx.Played -= Record;
        Sfx.Played += Record;
    }

    static IEnumerable<string> Prefabs(string folder)
    {
        return AssetDatabase.FindAssets("t:Prefab", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath);
    }

    [Test]
    public void EverySoundHasClips()
    {
        var bank = Resources.Load<SoundBank>("Settings/SoundBank");
        Assert.IsNotNull(bank, "Koboto > Audio > Set Up Sound Routing And Level Music makes the bank");
        foreach (ESound sound in System.Enum.GetValues(typeof(ESound)))
        {
            var entry = bank.Get(sound);
            Assert.IsNotNull(entry, sound + " is not in the bank");
            Assert.IsNotEmpty(entry.takes, sound.ToString());
            foreach (var take in entry.takes)
            {
                Assert.IsNotNull(take.clip, sound + " has an empty take");
                Assert.Greater(take.volume, 0f, sound.ToString());
            }
        }
    }

    [Test]
    public void ToolsAre2DAndLevelObjectsPositional()
    {
        foreach (string path in Prefabs("Assets/Remastered/Resources/Prefabs/Attachments"))
        {
            foreach (var s in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<AudioSource>(true))
            {
                if (s.resource == null) continue;
                Assert.AreEqual(0f, s.spatialBlend, path + " " + s.name);
                Assert.AreEqual("SFX", s.outputAudioMixerGroup.name, path + " " + s.name);
            }
        }
        foreach (string name in new[] { "BonusToken", "BreakableWall", "JetStream", "Windmill", "Stomper", "SpikeBlock", "SmokePuff" })
        {
            var sources = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Original/Prefabs/LevelObject/" + name + ".prefab").GetComponentsInChildren<AudioSource>(true);
            Assert.IsNotEmpty(sources, name);
            foreach (var s in sources)
            {
                Assert.AreEqual(1f, s.spatialBlend, name + " " + s.name);
                Assert.AreEqual(AudioRolloffMode.Linear, s.rolloffMode, name + " " + s.name);
                Assert.Less(s.maxDistance, 100f, name + " " + s.name);
                Assert.AreEqual("SFX", s.outputAudioMixerGroup.name, name + " " + s.name);
            }
        }
    }

    static IEnumerator Wait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end) yield return null;
    }

    static IEnumerator Until(System.Func<bool> done, string what, float timeout = Timeout)
    {
        double end = EditorApplication.timeSinceStartup + timeout;
        while (!done())
        {
            Assert.Less(EditorApplication.timeSinceStartup, end, what);
            yield return null;
        }
    }

    static Level Level { get { return GameManager.Instance != null ? GameManager.Instance.currentLevel : null; } }

    static IEnumerator Play(System.Action open)
    {
        yield return Until(() => AppController.Instance != null && ProgressManager.instance != null, "AppController did not start");
        yield return Wait(2f);
        open();
        yield return Until(() => Level != null && GameManager.Instance.currentState == EGameState.Play
            && Level.kobotos != null && Level.kobotos.Count > 0, "The level did not reach Play");
        yield return Wait(1f);
        Listen();
    }

    static AudioSource Source(AttachmentBase tool, string clip)
    {
        return tool.GetComponentsInChildren<AudioSource>(true).First(s => s.resource != null && s.resource.name == clip);
    }

    [UnityTest]
    public IEnumerator ToolsAndButtonsSound()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return Play(() => AppController.Instance.PlayToolTestLevel());
        yield return ToolsAndButtons();
        yield return new ExitPlayMode();
    }

    // Apart from the test, as entering play mode reloads the code and loses what lambdas have captured.
    static IEnumerator ToolsAndButtons()
    {
        Koboto a = Level.GetSelectedKoboto();

        // Fitting and taking off, by the HUD's button.
        var button = Object.FindObjectsByType<UIAttachmentButton>(FindObjectsSortMode.None).First(b => b.attachmentType == EAttachmentType.Propellor);
        button.GetComponent<Button>().onClick.Invoke();
        CollectionAssert.AreEqual(new[] { ESound.ToolOn }, played.Where(p => p != ESound.Impact));
        var engine = Source(a.GetAttachment<AttachmentPropeller>(EAttachmentType.Propellor), "helicopter_3b");
        yield return Wait(1f);
        Assert.IsTrue(engine.isPlaying, "propeller");
        Assert.Greater(engine.volume, 0.4f, "propeller volume");
        Debug.Log("[Sound] propeller volume " + engine.volume + " pitch " + engine.pitch);

        // Quiet while the settings are open, and back after.
        var settings = Object.FindAnyObjectByType<SettingsScreen>();
        settings.Open();
        yield return Wait(0.5f);
        Assert.IsFalse(engine.isPlaying, "propeller with the settings open");
        settings.Close();
        yield return Wait(0.6f);
        Assert.IsTrue(engine.isPlaying, "propeller after the settings");

        // And while paused.
        GameManager.Instance.Pause();
        yield return Wait(0.5f);
        Assert.IsFalse(engine.isPlaying, "propeller while paused");
        GameManager.Instance.ResumeCurrentLevel();
        yield return Wait(0.6f);
        Assert.IsTrue(engine.isPlaying, "propeller after the pause");

        played.Clear();
        button.GetComponent<Button>().onClick.Invoke();
        CollectionAssert.Contains(played, ESound.ToolOff);

        // The jetpack fires, and refuses when empty.
        var jetpack = a.GetAttachment<AttachmentJetpack>(EAttachmentType.Jetpack);
        jetpack.count = 1;
        played.Clear();
        a.JetpackButtonPressed();
        Assert.IsTrue(Source(jetpack, "jetpack").isPlaying, "jetpack");
        CollectionAssert.DoesNotContain(played, ESound.Error);
        a.JetpackButtonPressed();
        CollectionAssert.Contains(played, ESound.Error);
        yield return Wait(2f);

        // The magnet, with the other creature within reach above.
        a.AddAttachment(EAttachmentType.Magnet);
        var beam = Source(a.GetAttachment<AttachmentMagnet>(EAttachmentType.Magnet), "magnoPulse");
        yield return Wait(0.3f);
        Koboto b = Level.kobotos.First(k => k != a);
        b.Body.position = a.transform.position + Vector3.up * 2.2f;
        b.Body.linearVelocity = Vector3.zero;
        yield return Until(() => beam.isPlaying, "magnet beam", 3f);
        a.RemoveAttachmentOfType(EAttachmentType.Magnet);

        // Other buttons click.
        played.Clear();
        var pause = Object.FindAnyObjectByType<UIGame>().GetComponentsInChildren<Button>(true).First(x => x.GetComponent<UIAttachmentButton>() == null);
        pause.onClick.Invoke();
        CollectionAssert.Contains(played, ESound.Click);
    }

    [UnityTest]
    public IEnumerator MagnetSteeringHums()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return Play(() => AppController.Instance.PlayToolTestLevel());
        var controls = Object.FindAnyObjectByType<MagnetControls>();
        ETouchStyle before = TouchSettings.Style;
        TouchSettings.Set(ETouchStyle.Magnets, TouchSettings.Strength);
        controls.ShowForTouch();
        Assert.IsTrue(controls.Visible);
        var hum = controls.GetComponent<AudioSource>();
        Assert.IsFalse(hum.isPlaying, "hum before a press");
        var press = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
        { pointerId = 5, position = new Vector2(Screen.width * 0.05f, Screen.height * 0.5f) };
        ((UnityEngine.EventSystems.IPointerDownHandler)controls).OnPointerDown(press);
        yield return Wait(0.5f);
        Assert.IsTrue(hum.isPlaying, "hum while held");
        CollectionAssert.DoesNotContain(played, ESound.Click);
        ((UnityEngine.EventSystems.IPointerUpHandler)controls).OnPointerUp(press);
        yield return Wait(0.6f);
        Assert.IsFalse(hum.isPlaying, "hum after letting go");
        TouchSettings.Set(before, TouchSettings.Strength);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator DyingWinningAndFireworksSound()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return Play(() => AppController.Instance.PlayTestScene("World1/Level01"));
        Level.kobotos[0].Kill(KobotoDeath.Imapaled, Level.transform);
        Level.kobotos[0].Kill(KobotoDeath.Imapaled, Level.transform);
        Assert.AreEqual(1, played.Count(p => p == ESound.Splat), "one splat a death");
        yield return Until(() => GameManager.Instance.currentState == EGameState.Lost, "Lost");
        yield return Until(() => GameManager.Instance.currentState == EGameState.Play, "Play again");
        yield return Wait(1f);
        played.Clear();
        foreach (var k in Level.kobotos) k.Rescue(null);
        CollectionAssert.Contains(played, ESound.Celebrate);
        yield return Until(() => GameManager.Instance.currentState == EGameState.Won, "Won");
        yield return Wait(5f);
        int bangs = played.Count(p => p == ESound.Firework);
        Debug.Log("[Sound] fireworks in 5 s: " + bangs);
        Assert.Greater(bangs, 5, "fireworks");
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator RollingStopsWithoutWheels()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return Play(() => AppController.Instance.PlayToolTestLevel());
        Koboto a = Level.GetSelectedKoboto();
        foreach (var wheels in new[] { EAttachmentType.Wheels, EAttachmentType.DoubleWheels })
        {
            if (!a.HasTool(wheels)) a.AddAttachment(wheels);
            yield return Wait(0.5f);
            Assert.IsTrue(a.soundPlayer.rollSound.isPlaying, wheels + " on");
            a.RemoveAttachmentOfType(wheels);
            yield return Wait(0.3f);
            Assert.IsFalse(a.soundPlayer.rollSound.isPlaying, wheels + " off");
        }
        yield return new ExitPlayMode();
    }

    // Each world's map has the world select screen's music, its houses and cards sound, and so does the
    // map view in a level.
    [UnityTest]
    public IEnumerator MapsHaveMusicAndSounds()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return MapSounds();
        yield return new ExitPlayMode();
    }

    static string[] Music()
    {
        return Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
            .Where(s => s.isPlaying && s.outputAudioMixerGroup != null && s.outputAudioMixerGroup.name == "Music").Select(s => s.resource.name).ToArray();
    }

    static void Press(string method)
    {
        played.Clear();
        Object.FindAnyObjectByType<UIGame>().GetComponentsInChildren<Button>(true)
            .Single(b => b.onClick.GetPersistentEventCount() > 0 && b.onClick.GetPersistentMethodName(0) == method).onClick.Invoke();
    }

    static IEnumerator MapSounds()
    {
        yield return Until(() => Object.FindAnyObjectByType<WorldSelect>() != null && !AppController.Instance.InTransition, "World select");
        CollectionAssert.AreEqual(new[] { "kubrik_map_final1" }, Music(), "world select");
        foreach (int world in new[] { 3, 2, 1 })
        {
            AppController.Instance.LoadWorldMap(world);
            yield return Until(() => !AppController.Instance.InTransition && Object.FindAnyObjectByType<WorldMap>() != null, "map " + world);
            yield return Wait(0.5f);
            CollectionAssert.AreEqual(new[] { "kubrik_map_final1" }, Music(), "map " + world);
        }

        Listen();
        var house = Object.FindAnyObjectByType<WorldMap>().GetComponentsInChildren<LevelSelector>()[0];
        house.OnSelect();
        CollectionAssert.AreEqual(new[] { ESound.Click }, played, "opening a card");
        yield return Wait(0.5f);
        played.Clear();
        house.playButton.onClick.Invoke();
        house.OnSelect();
        CollectionAssert.AreEqual(new[] { ESound.StartLevel }, played, "playing the level");
        // The level's music starts with its intro.
        yield return Until(() => Level != null && GameManager.Instance.currentState == EGameState.Intro, "The level's intro did not start");
        yield return Wait(0.3f);
        Assert.AreEqual(EGameState.Intro, GameManager.Instance.currentState, "The intro was too short to check");
        Assert.AreEqual(1, Music().Length, "music in the intro");
        var levelMusic = Object.FindAnyObjectByType<MusicPlayer>().GetComponentInChildren<AudioSource>();
        yield return Until(() => GameManager.Instance.currentState == EGameState.Play, "The level did not reach Play");
        float at = levelMusic.time;
        Assert.Greater(at, 0.2f, "seconds of music by the end of the intro");
        yield return Wait(1f);
        Assert.Greater(levelMusic.time, at, "The music started again when the intro ended");
        Assert.AreEqual(1, Music().Length, string.Join(", ", Music()));
        CollectionAssert.DoesNotContain(Music(), "kubrik_map_final1");

        Press("MapButtonPressed");
        yield return Until(() => GameManager.Instance.currentState == EGameState.Map, "Map view");
        CollectionAssert.AreEqual(new[] { ESound.MapOpen }, played.Where(p => p != ESound.Impact), "opening the map view");
        yield return Wait(0.6f);
        Press("MapBackButtonPressed");
        yield return Until(() => GameManager.Instance.currentState == EGameState.Play, "Back to play");
        CollectionAssert.AreEqual(new[] { ESound.MapClose }, played.Where(p => p != ESound.Impact), "closing the map view");
    }

    // Platforms sound as they move (World 1 level 7's carries the house).
    [UnityTest]
    public IEnumerator MovingPlatformsSound()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return Play(() => AppController.Instance.PlayTestScene("World1/Level07"));
        yield return PlatformsPlay();
        yield return new ExitPlayMode();
    }

    static IEnumerator PlatformsPlay()
    {
        var platforms = Object.FindObjectsByType<MovingSound>(FindObjectsSortMode.None);
        Assert.IsNotEmpty(platforms);
        yield return Until(() => platforms.Any(p => p.GetComponent<AudioSource>().isPlaying), "no platform sounds", 10f);
    }
}
