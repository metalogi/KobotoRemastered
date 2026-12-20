using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// The water levels (10 and 33) draw their reflections: a camera aimed at where a reflected
// object's mirror image should be sees a difference when the WaterReflection is switched off.
// When KUBRIK_SMOKE_SHOTS names a folder, the two views are saved there.
public class WaterReflectionTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    static int[] Levels = { 10, 33 };

    [UnityTest]
    public IEnumerator ReflectionsDraw([ValueSource(nameof(Levels))] int number)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        string path = LevelConverter.Get(number).ScenePath;
        double start = EditorApplication.timeSinceStartup;
        while (AppController.Instance == null || ProgressManager.instance == null) { Assert.Less(EditorApplication.timeSinceStartup - start, 60f); yield return null; }
        yield return Wait(2f);
        AppController.Instance.PlayTestScene(LevelConverter.Get(number).GameScenePath);
        start = EditorApplication.timeSinceStartup;
        while (GameManager.Instance == null || GameManager.Instance.currentState != EGameState.Play)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, 60f, "did not reach Play");
            yield return null;
        }
        yield return Wait(1f);
        int differ = Check(number);
        Assert.Greater(differ, 50, "pixels the reflection changes");
        yield return new ExitPlayMode();
    }

    static int Check(int number)
    {
        var water = Object.FindFirstObjectByType<WaterReflection>();
        Assert.IsNotNull(water, "WaterReflection");
        float h = water.transform.position.y;
        // A reflected piece of scenery not far above the water, else the creature (level 10's
        // balloon has floated away by now).
        var r = water.reflected.Where(x => x != null && x.transform.position.y > h + water.hideBelow && x.transform.position.y < h + 60f)
            .OrderBy(x => x.bounds.size.magnitude).LastOrDefault();
        Bounds b;
        if (r != null) b = r.bounds;
        else
        {
            var koboto = GameManager.Instance.currentLevel.kobotos[0];
            var parts = koboto.GetComponentsInChildren<Renderer>().Where(x => x.enabled && (x is MeshRenderer || x is SkinnedMeshRenderer)).ToList();
            Assert.IsNotEmpty(parts, "creature renderers");
            b = parts[0].bounds;
            foreach (var p in parts) b.Encapsulate(p.bounds);
            Assert.Greater(koboto.transform.position.y, h + water.hideBelow, "creature above the water");
        }
        Vector3 image = b.center; image.y = 2f * h - image.y;
        float size = Mathf.Clamp(b.size.magnitude, 2f, 20f);
        var go = new GameObject("TempReflectionCam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.farClipPlane = 5000f;
        // Above the water, in front of the level (the play plane faces +x), looking down at the image.
        go.transform.position = image + new Vector3(size * 2.5f, (h - image.y) + size * 1.5f, 0f);
        go.transform.LookAt(image);
        float dist = Vector3.Distance(go.transform.position, image);
        cam.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(size / dist) * Mathf.Rad2Deg, 2f, 40f); // frame the image
        var with = Render(cam);
        water.enabled = false;
        var without = Render(cam);
        water.enabled = true;
        int differ = 0;
        for (int i = 0; i < with.Length; i++)
            if (Mathf.Abs(with[i].r - without[i].r) + Mathf.Abs(with[i].g - without[i].g) + Mathf.Abs(with[i].b - without[i].b) > 0.02f) differ++;
        Save(with, number + "_reflection_on.png");
        Save(without, number + "_reflection_off.png");
        Debug.Log("REFLECTION level " + number + " " + (r != null ? r.name : "creature") + " image " + image + ": " + differ + " pixels differ");
        Object.Destroy(go);
        return differ;
    }

    static Color[] Render(Camera cam)
    {
        var rt = new RenderTexture(480, 270, 24);
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(480, 270, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 480, 270), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        var px = tex.GetPixels();
        Object.Destroy(tex);
        rt.Release();
        Object.Destroy(rt);
        return px;
    }

    static void Save(Color[] px, string name)
    {
        string dir = System.Environment.GetEnvironmentVariable("KUBRIK_SMOKE_SHOTS");
        if (string.IsNullOrEmpty(dir)) return;
        var tex = new Texture2D(480, 270, TextureFormat.RGB24, false);
        tex.SetPixels(px); tex.Apply();
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name), tex.EncodeToPNG());
        Object.Destroy(tex);
    }

    static IEnumerator Wait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end) yield return null;
    }
}
