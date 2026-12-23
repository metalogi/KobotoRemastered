using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Smoke test for levels made by LevelConverter (Stage 4): every converted level whose scene exists
// is checked for its parts in edit mode, then booted from Main through AppController.PlayTestScene
// and run for a few seconds. Any error or exception logged fails it. The creatures spawned must be
// the types the original level used.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter ConvertedLevelTests -testResults <xml> -logFile <log>
public class ConvertedLevelTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float LoadTimeout = 30f;
    const float RunSeconds = 4f;

    static IEnumerable<int> ConvertedLevels()
    {
        return LevelConverter.Levels
            .Where(l => !l.HandPorted && AssetDatabase.LoadAssetAtPath<SceneAsset>(l.ScenePath) != null)
            .Select(l => l.number);
    }

    [Test]
    public void ConvertedLevelHasItsParts([ValueSource(nameof(ConvertedLevels))] int number)
    {
        var spec = LevelConverter.Get(number);
        EditorSceneManager.OpenScene(spec.ScenePath);
        var level = Object.FindFirstObjectByType<Level>();
        Assert.IsNotNull(level, "Level component");
        Assert.IsNotEmpty(level.kobotoSpawnInfo, "spawn points");
        Assert.IsTrue(level.kobotoSpawnInfo.All(s => s.spawnPoint != null), "spawn point transforms");
        Assert.IsNotEmpty(level.availableAttachments, "tools");
        Assert.IsNotNull(level.cameraController, "camera controller");
        Assert.IsNotNull(Object.FindFirstObjectByType<LevelZoneWorld>(), "world bounds");
        Assert.IsNotNull(Object.FindFirstObjectByType<LevelObjectHome>(), "house");
        foreach (var s in level.kobotoSpawnInfo)
            Assert.IsNotNull(KobotoFactory.GetTemplate(s.kobotoType), "creature prefab " + s.kobotoType);
        // A platform under its own spline would be read as a control point (and hidden).
        foreach (var attach in Object.FindObjectsByType<LevelObjectLineAttach>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (attach.line != null)
                Assert.IsFalse(attach.transform.IsChildOf(attach.line.transform), "platform " + attach.name + " is under its own spline");
    }

    [UnityTest]
    public IEnumerator ConvertedLevelLoadsAndRuns([ValueSource(nameof(ConvertedLevels))] int number)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        // Entering play mode reloads the domain, and only serializable locals survive it.
        var spec = LevelConverter.Get(number);


        double start = EditorApplication.timeSinceStartup;
        while (AppController.Instance == null || ProgressManager.instance == null)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "AppController did not start");
            yield return null;
        }
        yield return WaitSeconds(2f);

        AppController.Instance.PlayTestScene(spec.GameScenePath);
        start = EditorApplication.timeSinceStartup;
        while (!string.Equals(SceneManager.GetActiveScene().path, spec.ScenePath, System.StringComparison.OrdinalIgnoreCase))
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout, "Level scene did not become active: " + spec.ScenePath);
            yield return null;
        }
        // The intro camera travels from the house to the start first; creatures spawn on Play.
        start = EditorApplication.timeSinceStartup;
        bool introShot = false;
        while (GameManager.Instance == null || GameManager.Instance.currentState != EGameState.Play)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, LoadTimeout,
                "Level did not reach Play (state " + (GameManager.Instance != null ? GameManager.Instance.currentState.ToString() : "no GameManager") + ")");
            if (!introShot && GameManager.Instance != null && GameManager.Instance.currentState == EGameState.Intro
                && EditorApplication.timeSinceStartup - start > 1.5)
            {
                LevelSmokeTests.Capture(string.Format("Converted_Level{0:00}_intro.png", number));
                introShot = true;
            }
            yield return null;
        }

        // Stompers must stomp: each head travels while the level runs (one-shots fire within idleTime).
        var stompers = Object.FindObjectsByType<LevelObjectStomper>(FindObjectsSortMode.None);
        var headStart = new Vector3[stompers.Length];
        var travel = new float[stompers.Length];
        for (int i = 0; i < stompers.Length; i++) headStart[i] = stompers[i].head.position;
        // Butterflies must flap: each wing turns while the level runs (each starts within
        // maxStartDelay of the level loading, before the intro ends or early in the run).
        var wings = Object.FindObjectsByType<Butterfly>(FindObjectsSortMode.None)
            .SelectMany(b => b.GetComponentsInChildren<Transform>().Where(t => t.name.EndsWith("Wing"))).ToArray();
        var wingStart = wings.Select(w => w.localRotation).ToArray();
        var wingTurn = new float[wings.Length];
        double runEnd = EditorApplication.timeSinceStartup + RunSeconds;
        while (EditorApplication.timeSinceStartup < runEnd)
        {
            for (int i = 0; i < stompers.Length; i++)
                travel[i] = Mathf.Max(travel[i], Vector3.Distance(headStart[i], stompers[i].head.position));
            for (int i = 0; i < wings.Length; i++)
                wingTurn[i] = Mathf.Max(wingTurn[i], Quaternion.Angle(wingStart[i], wings[i].localRotation));
            yield return null;
        }
        for (int i = 0; i < stompers.Length; i++)
            if (stompers[i].on && stompers[i].startDelay + stompers[i].idleTime < RunSeconds - 1f)
                Assert.Greater(travel[i], 0.5f, "stomper " + stompers[i].name + " did not stomp");
        for (int i = 0; i < wings.Length; i++)
            Assert.Greater(wingTurn[i], 10f, "butterfly wing " + wings[i].parent.name + "/" + wings[i].name + " did not flap");


        var level = Object.FindFirstObjectByType<Level>();
        Assert.IsNotNull(level, "Level");
        Assert.IsNotNull(level.kobotos, "creatures spawned");
        Assert.AreEqual(level.kobotoSpawnInfo.Length, level.kobotos.Count, "one creature per spawn point");
        for (int i = 0; i < level.kobotos.Count; i++)
            StringAssert.StartsWith(level.kobotoSpawnInfo[i].kobotoType.ToString(), level.kobotos[i].name, "creature type");

        // The world's background colour (GameData), where it has one, on every camera that draws.
        var world = ProgressManager.GetWorldData(spec.world);
        if (world != null && world.levelBackground.a > 0f)
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => c.isActiveAndEnabled))
                Assert.Less(Mathf.Abs(cam.backgroundColor.r - world.levelBackground.r) + Mathf.Abs(cam.backgroundColor.g - world.levelBackground.g)
                    + Mathf.Abs(cam.backgroundColor.b - world.levelBackground.b), 0.01f, cam.name + " background");

        LevelSmokeTests.AssertCloudsDrift();

        // One music track at a time: the level's, through MusicPlayer.
        var music = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
            .Where(s => s.isPlaying && s.volume > 0f && s.outputAudioMixerGroup != null && s.outputAudioMixerGroup.name == "Music")
            .Select(s => s.clip != null ? s.clip.name : s.name).ToArray();
        Assert.AreEqual(1, music.Length, "music playing: " + string.Join(", ", music));
        Assert.IsNotNull(Object.FindFirstObjectByType<MusicPlayer>(), "MusicPlayer plays the level's music");

        // Interest zones, with the creatures held inside one, along the level from its point. Pull back
        // only (the default): the aim stays on the creatures and the point is in view. Not: the aim goes
        // part of the way (the zone's weight) towards the point. With the camera's useInterestZones off:
        // the aim is on the creatures. The game camera looks straight across the level, so its z is its
        // aim's. A zone on something that moves is taken off it and left where it is, so the camera isn't
        // trailing it; one that is itself the moving thing (a rolling shell, whose trigger is a child with
        // a zone of its own) is taken last. The zone is checked alone: the level's other zones, which can
        // cover the same place, are switched off, and so is every collider but its trigger and the
        // creatures', as some zones are centred on a hazard or the goal, which would end the level.
        var zone = Object.FindObjectsByType<LevelObjectInterest>(FindObjectsSortMode.InstanceID)
            .Where(z => z.isActiveAndEnabled && z.enter && z.trigger != null && z.trigger.enabled && z.trigger.isTrigger)
            .OrderBy(z => z.trigger.gameObject != z.gameObject || z.GetComponent<Rigidbody>() != null ? 1 : 0)
            .FirstOrDefault();
        if (zone != null)
        {
            zone.transform.SetParent(null, true);
            foreach (var other in Object.FindObjectsByType<LevelObjectInterest>(FindObjectsSortMode.None))
                if (other != zone) other.enabled = false;
            foreach (var collider in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
                if (collider != zone.trigger && collider.GetComponentInParent<Koboto>() == null) collider.enabled = false;
            Bounds zoneBounds = zone.trigger.bounds;
            float along = -0.6f * Mathf.Min(zoneBounds.extents.y, zoneBounds.extents.z);
            var gameCam = level.gameCam;
            string[] modes = { "pull back", "aim", "off" };
            var aimed = new Dictionary<string, float>();
            Vector3 pointInView = Vector3.zero;
            float pulledBack = 0f;
            foreach (string mode in modes)
            {
                gameCam.useInterestZones = mode != "off";
                zone.pullBackOnly = mode == "pull back";
                double holdEnd = EditorApplication.timeSinceStartup + 1.5;
                while (EditorApplication.timeSinceStartup < holdEnd)
                {
                    Vector3 hold = zone.trigger.bounds.center + new Vector3(0f, 0f, along);
                    for (int i = 0; i < level.kobotos.Count; i++)
                    {
                        var rb = level.kobotos[i].GetComponent<Rigidbody>();
                        rb.position = hold + Vector3.up * (1.5f * i);
                        rb.linearVelocity = Vector3.zero;
                    }
                    yield return null;
                }
                // How far the aim has gone from the creatures towards the zone's point (0 to 1).
                float creaturesZ = zone.trigger.bounds.center.z + along;
                aimed[mode] = (gameCam.transform.position.z - creaturesZ) / (zone.transform.position.z - creaturesZ);
                foreach (var koboto in level.kobotos)
                    Assert.AreEqual(KobotoState.Alive, koboto.currentState, koboto.name + " held in interest zone " + zone.name);
                if (mode == "pull back")
                {
                    Assert.AreEqual(zone, LevelObjectInterest.Current, "creatures inside interest zone " + zone.name);
                    pointInView = gameCam.camera.WorldToViewportPoint(zone.transform.position);
                    pulledBack = Vector3.Distance(gameCam.transform.position, zone.trigger.bounds.center + new Vector3(0f, 0f, along));
                }
            }
            gameCam.useInterestZones = true;
            zone.pullBackOnly = true;
            string what = "camera and interest zone " + zone.name + ": aim " + string.Join(", ", modes.Select(m => m + " " + aimed[m]))
                + "; point at " + pointInView + " in view, pulled back to " + pulledBack;
            Assert.Less(Mathf.Abs(aimed["pull back"] - aimed["off"]), 0.15f, what);
            Assert.Greater(aimed["aim"] - aimed["off"], 0.6f * zone.weight, what);
            if (pulledBack < 0.95f * gameCam.maxInterestOutDist)
                Assert.IsTrue(pointInView.z > 0f && pointInView.x >= 0f && pointInView.x <= 1f && pointInView.y >= 0f && pointInView.y <= 1f, what);
        }

        LevelSmokeTests.Capture(string.Format("Converted_Level{0:00}.png", number));
        yield return new ExitPlayMode();
    }

    static IEnumerator WaitSeconds(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end)
            yield return null;
    }
}
