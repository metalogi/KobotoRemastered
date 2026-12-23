using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// Plays the title screen (Scenes/Splash, built by Koboto > Splash > Set Up Splash Scene) on screens of
// several shapes: nothing is missing a mesh or material, the Play button comes up, the creatures and
// the logo are in view, the sky and the ground reach both sides, and Play leads to world select.
// With KUBRIK_SMOKE_SHOTS set (and graphics), saves a picture of each shape.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter SplashTests -testResults <results.xml> -logFile <log>
public class SplashTests
{
    const string SplashScene = "Assets/Remastered/Scenes/Splash/Splash.unity";
    const float Timeout = 30f;

    // 19.5:9 and 20:9 phones, 16:9, 3:2, an iPad, and a phone held upright.
    static readonly Vector2Int[] Screens =
    {
        new Vector2Int(1280, 591), new Vector2Int(1280, 576), new Vector2Int(1280, 720),
        new Vector2Int(960, 640), new Vector2Int(1024, 768), new Vector2Int(591, 1280),
    };

    [UnityTest]
    public IEnumerator FillsEveryScreen()
    {
        EditorSceneManager.OpenScene(SplashScene);
        yield return new EnterPlayMode();
        yield return CheckSplash();
        yield return new ExitPlayMode();
    }

    // As in a browser, which plays no sound before a tap.
    [UnityTest]
    public IEnumerator WaitsForATapInABrowser()
    {
        EditorSceneManager.OpenScene(SplashScene);
        Object.FindAnyObjectByType<SplashIntro>().waitForTap = true;
        yield return new EnterPlayMode();
        yield return CheckWaiting();
        yield return new ExitPlayMode();
    }

    static IEnumerator CheckWaiting()
    {
        var splash = Object.FindAnyObjectByType<SplashIntro>();
        yield return Until(() => Prompt(splash) != null, "No prompt");
        double end = EditorApplication.timeSinceStartup + 3;
        while (EditorApplication.timeSinceStartup < end) yield return null;
        Assert.AreEqual(1f, splash.companyLogo.alpha, "The logo did not wait");
        Assert.IsFalse(splash.music.isPlaying, "The tune started before the tap");
        splash.waitForTap = false; // as a tap
        yield return Until(() => splash.music.isPlaying, "The tune did not start");
        yield return null;
        Assert.IsTrue(Prompt(splash) == null, "The prompt is still there");
        yield return Until(() => splash.playButton.interactable, "The Play button did not come up");
        Assert.IsTrue(splash.music.isPlaying, "The tune stopped");
    }

    static UnityEngine.UI.Text Prompt(SplashIntro splash)
    {
        return splash.companyScreen.GetComponentInChildren<UnityEngine.UI.Text>();
    }

    // Apart from the test itself: entering play mode loses what a test's lambdas hold.
    static IEnumerator CheckSplash()
    {
        var splash = Object.FindAnyObjectByType<SplashIntro>();
        Assert.IsNotNull(splash, "No SplashIntro in the splash scene");
        foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            Assert.IsNotNull(filter.sharedMesh, filter.name + " has no mesh");
            Assert.IsTrue(filter.GetComponent<Renderer>().sharedMaterials.All(m => m != null), filter.name + " is missing a material");
        }

        yield return Until(() => splash.companyLogo.alpha >= 1f, "The company logo did not appear");
        yield return Until(() => splash.companyScreen.alpha < 1f, "The company screen did not fade");
        Assert.IsTrue(splash.music.isPlaying, "The title tune is not playing");
        Assert.AreEqual(0f, splash.companyLogo.alpha, "The company logo was still showing when the scene appeared");

        // The wide view must be covered during the camera's move too.
        yield return Until(() => splash.companyScreen.alpha < 0.5f, "The company logo did not fade");
        yield return CheckScreen(splash, Screens[1], "moving");
        yield return Until(() => splash.playButton.interactable && splash.playButton.alpha >= 1f, "The Play button did not come up");
        yield return Until(() => splash.intro.All(a => !a.isPlaying), "The logo did not land");

        foreach (var screen in Screens)
            yield return CheckScreen(splash, screen, "landed");

        splash.playButton.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return Until(() => Object.FindAnyObjectByType<WorldSelect>() != null, "Play did not lead to the world select screen");
    }

    static IEnumerator CheckScreen(SplashIntro splash, Vector2Int screen, string moment)
    {
        string name = screen.x + "x" + screen.y + " " + moment;
        var target = new RenderTexture(screen.x, screen.y, 24);
        splash.cam.targetTexture = target;
        yield return null;
        yield return null;
        Capture(splash.cam, target, "Splash_" + name.Replace(' ', '_') + ".png");
        Assert.AreEqual(screen.x / (float)screen.y, splash.cam.aspect, 0.01f, name);

        foreach (float x in new[] { 0f, 0.5f, 1f })
            foreach (float y in new[] { 0f, 0.5f, 1f })
                Assert.IsTrue(Hits(splash.backdrop, splash.cam, x, y), name + ": the sky does not reach " + x + ", " + y);
        // The ground's far corners must be past both sides.
        foreach (float side in new[] { -5f, 5f })
        {
            Vector3 corner = splash.cam.WorldToViewportPoint(splash.ground.TransformPoint(new Vector3(side, 0f, 5f)));
            Assert.IsTrue(side < 0f ? corner.x < 0f : corner.x > 1f, name + ": the ground stops at " + corner.x + " across the screen");
        }
        if (moment == "landed")
        {
            var subjects = Object.FindObjectsByType<FaceBlink>(FindObjectsSortMode.None).Select(b => b.GetComponent<Renderer>()).ToList();
            Assert.AreEqual(5, subjects.Count, "Creatures that blink");
            subjects.Add(splash.intro[1].GetComponent<Renderer>());
            foreach (var r in subjects)
            {
                Vector3 centre = splash.cam.WorldToViewportPoint(r.bounds.center);
                Assert.IsTrue(centre.z > 0f && centre.x > 0.05f && centre.x < 0.95f && centre.y > 0.05f && centre.y < 0.95f,
                              name + ": " + r.name + " is out of view at " + centre);
            }
        }
        splash.cam.targetTexture = null;
        Object.Destroy(target);
    }

    static bool Hits(Transform plane, Camera cam, float x, float y)
    {
        Ray ray = cam.ViewportPointToRay(new Vector3(x, y, 0f));
        if (!new Plane(plane.up, plane.position).Raycast(ray, out float distance)) return false;
        Vector3 hit = ray.GetPoint(distance);
        if (cam.WorldToViewportPoint(hit).z > cam.farClipPlane) return false;
        Vector3 at = plane.InverseTransformPoint(hit);
        return Mathf.Abs(at.x) <= 5f && Mathf.Abs(at.z) <= 5f; // Unity's plane is 10 across
    }

    static IEnumerator Until(System.Func<bool> done, string failure)
    {
        double start = EditorApplication.timeSinceStartup;
        while (!done())
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, failure);
            yield return null;
        }
    }

    // Draws the overlay through the camera, so that the picture shows it in place.
    static void Capture(Camera cam, RenderTexture target, string file)
    {
        string dir = System.Environment.GetEnvironmentVariable("KUBRIK_SMOKE_SHOTS");
        if (string.IsNullOrEmpty(dir) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        Directory.CreateDirectory(dir);
        var canvas = Object.FindAnyObjectByType<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var before = RenderTexture.active;
        RenderTexture.active = target;
        var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        RenderTexture.active = before;
        File.WriteAllBytes(Path.Combine(dir, file), picture.EncodeToPNG());
        Object.Destroy(picture);
    }
}
