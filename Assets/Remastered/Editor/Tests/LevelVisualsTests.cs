using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// What a level shows as it starts and runs: the first frames, overlapping clouds, jet streams, lines
// and the jetpack. Set KUBRIK_SMOKE_SHOTS to a folder to save pictures (needs a graphics device).
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter LevelVisualsTests -testResults <results.xml> -logFile <log>
public class LevelVisualsTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;

    // Not kept in locals that the waits use: entering play mode would lose them.
    static GameManager Game { get { return GameManager.Instance; } }
    static Level Level { get { return Game.currentLevel; } }
    static Transform View { get { return Level.cameraController.mainCamera.transform; } }

    // From the first frame the level draws, the view is the intro's start, not the game camera's.
    [UnityTest]
    public IEnumerator FirstFramesShowTheIntrosStart([Values("World1/Level01", "World2/Level02", "World3/Level03")] string scene)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode(); // only works from the test itself
        yield return StartGame();
        AppController.Instance.PlayTestScene(scene);
        yield return WaitUntil(() => Object.FindFirstObjectByType<Level>() != null, "Level did not load");
        Level level = Object.FindFirstObjectByType<Level>();

        int frames = 0, framesBeforeIntro = 0;
        while (Game.currentState != EGameState.Intro || frames == 0)
        {
            Assert.Less(frames, 600, "The intro did not start");
            yield return null;
            if (Game.currentLevel != level) continue; // its Start has not run yet
            frames++;
            if (Game.currentState == EGameState.Intro) break;
            framesBeforeIntro++;
            AssertAtIntroStart(level, 0.01f, "frame " + frames + " before the intro");
        }
        // The path has barely begun as the intro starts.
        AssertAtIntroStart(level, 1f, "the intro's first frame");
        Assert.Greater(Vector3.Distance(level.gameCam.transform.position, View.position), 1f, "the game camera is elsewhere, so this shows something");
        Debug.Log("[LevelVisuals] " + scene + ": " + framesBeforeIntro + " frames before the intro");
        yield return new ExitPlayMode();
    }

    static void AssertAtIntroStart(Level level, float within, string when)
    {
        var path = level.introCam.splineAttach;
        Vector3 offset = level.introCam.transform.position - path.transform.position;
        Assert.AreEqual(0f, Vector3.Distance(path.line.ReadPoint(0f) + offset, View.position), within, when);
    }

    // Clouds put over one another keep their own depth and draw farthest first, also when Unity does
    // not sort the background, as on phones.
    [UnityTest]
    public IEnumerator OverlappingCloudsAreLayered([Values("World1/Level02", "World1/Level05", "World2/Level19")] string scene)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode(); // only works from the test itself
        yield return StartGame();
        yield return Play(scene);
        var clouds = Object.FindObjectsByType<CloudDrift>(FindObjectsSortMode.None).OrderBy(c => c.transform.position.x).ToArray();
        Assert.Greater(clouds.Length, 1, "clouds");
        for (int i = 1; i < clouds.Length; i++)
        {
            Assert.GreaterOrEqual(clouds[i].transform.position.x - clouds[i - 1].transform.position.x, 0.99f, "depth between clouds");
            Assert.Greater(Queues(clouds[i]).Min(), Queues(clouds[i - 1]).Max(), "nearer clouds draw later");
        }
        foreach (int queue in clouds.SelectMany(Queues)) Assert.That(queue, Is.InRange(1003, 1022));

        // Pile them up in view for the pictures, one with the phones' lack of sorting.
        Game.Pause();
        yield return Wait(0.5f);
        Camera cam = Level.cameraController.mainCamera;
        for (int i = 0; i < clouds.Length; i++)
        {
            clouds[i].enabled = false;
            Transform t = clouds[i].transform;
            float depth = cam.transform.position.x - t.position.x;
            float size = clouds[i].GetComponentsInChildren<Renderer>().Max(r => r.bounds.size.z);
            Vector3 up = cam.ViewportPointToRay(new Vector3(0.5f, 0.8f, 0f)).direction; // the sky
            Vector3 centre = cam.transform.position + up * (depth / -up.x);
            t.position = new Vector3(t.position.x, centre.y + size * 0.1f * (i % 2), centre.z + size * 0.35f * (i - (clouds.Length - 1) * 0.5f));
        }
        string shot = "Clouds_" + scene.Replace('/', '_');
        LevelSmokeTests.Capture(shot + ".png");
        cam.opaqueSortMode = UnityEngine.Rendering.OpaqueSortMode.NoDistanceSort;
        LevelSmokeTests.Capture(shot + "_unsorted.png");
        yield return new ExitPlayMode();
    }

    static int[] Queues(CloudDrift cloud)
    {
        return cloud.GetComponentsInChildren<Renderer>().Select(r => r.sharedMaterial.renderQueue).ToArray();
    }

    // The game camera is off until play begins, and the creature is selected as it does: it has to
    // hear that while off, or it follows nothing and the map view cannot open.
    [UnityTest]
    public IEnumerator GameCameraHearsSelectionWhileOff()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode(); // only works from the test itself
        yield return StartGame();
        yield return Play("World1/Level01");
        var go = new GameObject("Camera switched off", typeof(Camera));
        go.SetActive(false);
        var cam = go.AddComponent<GameCam>();
        cam.enabled = false;
        go.SetActive(true);
        Koboto koboto = Level.GetSelectedKoboto();
        Koboto.Events.Trigger(KEventEnum.Selected, koboto);
        Assert.AreEqual(koboto.transform, cam.target, "target");
        Object.Destroy(go);

        Game.ShowMap();
        yield return WaitUntil(() => Level.cameraController.IsCamActive("Map"), "The map view did not open");
        yield return new ExitPlayMode();
    }

    // A camera zone moves the whole view by its offset, and lets it go when the creature leaves, or, if
    // it stays after leaving, when the level restarts. Level 10 has two creatures.
    [UnityTest]
    public IEnumerator CameraZonesMoveTheViewByTheirOffset([Values("World2/Level07", "World2/Level10")] string scene)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return StartGame();
        yield return Play(scene);
        yield return CrossCameraZone(); // on its own, as it uses a lambda
        yield return new ExitPlayMode();
    }

    static IEnumerator CrossCameraZone()
    {
        var cam = Object.FindAnyObjectByType<GameCam>();
        var koboto = Level.GetSelectedKoboto();
        var zone = Object.FindObjectsByType<LevelZoneCameraModifier>(FindObjectsSortMode.None).First(z => z.setsOffset);
        zone.offset = new Vector3(6f, -8f, 3f); // not the level's own, which is there to be tuned
        // The bad cloud would catch the creature while this waits.
        foreach (var c in Object.FindObjectsByType<LevelObjectChaser>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);
        foreach (var k in Object.FindObjectsByType<Koboto>(FindObjectsSortMode.None)) k.Body.isKinematic = true;
        Vector3 inside = zone.transform.position, outside = inside + (zone.extentVPos + 5f) * Vector3.up;
        inside.x = outside.x = koboto.transform.position.x;

        Vector3 before = Vector3.zero;
        foreach (string step in new[] { "before", "inside", "left", "inside again", "stayed", "restarted" })
        {
            if (step == "inside again") zone.staysAfterLeaving = true;
            if (step == "restarted") cam.Reset();
            Vector3 at = step.StartsWith("inside") ? inside : outside;
            koboto.transform.position = at;
            koboto.Body.position = at;
            yield return Wait(7f);
            Vector3 view = cam.transform.position - at;
            Debug.Log("Camera zone " + step + ": " + view);
            if (step == "before") before = view;
            else Assert.Less(Vector3.Distance(view - before, step == "left" || step == "restarted" ? Vector3.zero : zone.offset), 0.5f, step + " " + view + ", before " + before);
        }
    }

    // The jet streams blow steam from their base, and lift a creature with no tools at all.
    [UnityTest]
    public IEnumerator JetStreamsLift()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode(); // only works from the test itself
        yield return StartGame();
        yield return Play("World3/Level03");
        var streams = Object.FindObjectsByType<LevelZoneJetStream>(FindObjectsSortMode.None);
        Assert.AreEqual(3, streams.Length, "jet streams");
        foreach (var s in streams)
        {
            Assert.AreEqual(12.5f, s.extentHPos, 0.01f, "length");
            Assert.AreEqual(5f, s.extentVPos, 0.01f, "half width");
        }
        yield return Wait(1f);
        var steam = Object.FindObjectsByType<FollowTransform>(FindObjectsSortMode.None);
        Assert.AreEqual(3, steam.Length, "steam");
        foreach (var s in steam)
        {
            Assert.Greater(s.GetComponent<ParticleSystem>().particleCount, 30, "particles");
            Assert.AreEqual(0f, Vector3.Distance(s.transform.position, s.target.position), 0.5f, "steam stays on its platform");
        }

        Koboto koboto = Level.kobotos[0];
        LevelZoneJetStream stream = streams.OrderBy(s => s.transform.position.y).First();
        Vector3 at = stream.transform.position + Vector3.up * 2f;
        at.x = koboto.transform.position.x;
        koboto.Body.linearVelocity = Vector3.zero;
        koboto.Body.position = at;
        koboto.transform.position = at;
        Physics.SyncTransforms();
        float top = 0f;
        double end = EditorApplication.timeSinceStartup + 2.5;
        yield return Wait(0.35f);
        LevelSmokeTests.Capture("JetStream.png");
        while (EditorApplication.timeSinceStartup < end && koboto != null)
        {
            top = Mathf.Max(top, koboto.transform.position.y - at.y);
            if (Time.frameCount % 10 == 0) Debug.Log("[LevelVisuals] trace " + Time.time.ToString("F2") + " " + (koboto.transform.position - at) + " v " + koboto.Body.linearVelocity + " state " + koboto.currentState);
            yield return null;
        }
        Debug.Log("[LevelVisuals] the jet stream threw the creature " + top + " m up");
        Assert.Greater(top, 12f, "thrown above the stream");
        yield return new ExitPlayMode();
    }

    // Lines shrank with the levels: the original's were 1 or 5 of its units wide, a tenth of that here.
    [Test]
    public void LinesAreThin()
    {
        foreach (string path in System.IO.Directory.GetFiles("Assets/Remastered/Scenes", "Level*.unity", System.IO.SearchOption.AllDirectories))
        {
            EditorSceneManager.OpenScene(path.Replace('\\', '/'));
            foreach (var line in Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Where(l => l.enabled))
                Assert.LessOrEqual(line.widthMultiplier, 0.5f, path + " " + line.name);
        }
    }

    // A jetpack flies from its button to the creature, shows while it burns, then falls away.
    [UnityTest]
    public IEnumerator JetpackComesAndGoes()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode(); // only works from the test itself
        yield return StartGame();
        AppController.Instance.PlayToolTestLevel();
        yield return WaitForPlay();
        Koboto koboto = Level.GetSelectedKoboto();
        var jetpack = koboto.GetAttachment<AttachmentJetpack>(EAttachmentType.Jetpack);
        Assert.IsFalse(jetpack.packModel.enabled, "no pack before the first burn");

        koboto.JetpackButtonPressed();
        Assert.IsTrue(jetpack.packModel.enabled, "the pack shows as it burns");
        var flight = Object.FindFirstObjectByType<ToolFlight>();
        Assert.IsNotNull(flight, "a pack flies from the button");
        Vector2 button;
        float size;
        Assert.IsTrue(Game.gameUI.LocateButton(EAttachmentType.Jetpack, out button, out size));
        Camera cam = Level.cameraController.mainCamera;
        Assert.Less(Vector2.Distance(button, cam.WorldToScreenPoint(flight.transform.position)), 2f, "it starts on the button");
        yield return null;
        LevelSmokeTests.Capture("Jetpack1_flying.png");
        yield return Wait(0.4f);
        Assert.IsNull(Object.FindFirstObjectByType<ToolFlight>(), "it has arrived");
        LevelSmokeTests.Capture("Jetpack2_burning.png");

        yield return WaitUntil(() => Object.FindFirstObjectByType<SpentJetpack>() != null, "The spent pack was not dropped");
        var spent = Object.FindFirstObjectByType<SpentJetpack>();
        Assert.IsFalse(jetpack.packModel.enabled, "the creature's pack is gone");
        float height = spent.transform.position.y;
        yield return Wait(0.35f);
        LevelSmokeTests.Capture("Jetpack3_falling.png");
        yield return Wait(0.25f);
        Assert.Less(spent.transform.position.y, height + 5f);
        Assert.Less(spent.GetComponent<Rigidbody>().linearVelocity.y, koboto.Body.linearVelocity.y, "it falls away from the creature");
        yield return Wait(1f);
        Assert.IsNull(Object.FindFirstObjectByType<SpentJetpack>(), "it has faded away");
        yield return new ExitPlayMode();
    }

    static IEnumerator StartGame()
    {
        yield return WaitUntil(() => AppController.Instance != null && ProgressManager.instance != null, "AppController did not start");
        yield return Wait(2f);
    }

    static IEnumerator Play(string scene)
    {
        AppController.Instance.PlayTestScene(scene);
        yield return WaitForPlay();
    }

    static IEnumerator WaitForPlay()
    {
        yield return WaitUntil(() => Game != null && Level != null && Game.currentState == EGameState.Play, "The level did not reach Play");
        yield return Wait(2.5f); // the camera's glide from the intro
    }

    static IEnumerator WaitUntil(System.Func<bool> done, string failure)
    {
        double start = EditorApplication.timeSinceStartup;
        while (!done())
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, failure);
            yield return null;
        }
    }

    static IEnumerator Wait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end) yield return null;
    }
}
