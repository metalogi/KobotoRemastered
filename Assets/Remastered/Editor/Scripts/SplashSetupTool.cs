using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using L = Kubrik.Legacy;

// Builds Scenes/Splash/Splash.unity from the original 3D title screen (Original/Scenes/
// splash_3d.unity), never touching the original:
//   1. copies the scene text over the splash scene (which keeps its GUID and place in the build list),
//      pointing three creatures' models at the FBX conversions in the repo. The camera's move and the
//      logo's drop, introCam_fbx and introCam_plane_fbx, were exported from the Maya files with the
//      Maya files' GUIDs and sub-asset IDs, so their references resolve as they are;
//   2. brings the creatures, whose FBX models are a tenth of the original's size, up to size;
//   3. replaces the original scripts with SplashIntro, FaceBlink and CloudDrift, and drops the
//      physics and sound effects, which this screen never used;
//   4. adds the company logo and the Play button, which the original drew with OnGUI. Its Facebook
//      and Twitter links and sound switch are left out (the game's settings screen has the sound).
// Re-running starts again from the original.
// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod SplashSetupTool.SetUp
public static class SplashSetupTool
{
    const string SourcePath = "Assets/Original/Scenes/splash_3d.unity";
    const string ScenePath = "Assets/Remastered/Scenes/Splash/Splash.unity";
    const string ArtFolder = "Assets/Remastered/SplashScreen/";
    const string ModelFolder = "Assets/Original/Local Assets/Models/Characters/";
    const string SkyMaterial = "Assets/Original/Local Assets/Materials/SplashScreenBackground.mat";
    const string MixerPath = "Assets/Remastered/Audio/AudioMix.mixer";

    // Maya model GUID -> its FBX conversion (both have the mesh as 4300000).
    static readonly Dictionary<string, string> Models = new Dictionary<string, string>
    {
        { "20ee56fade18149c19ee526f8494da25", "tvBunny/tvbunny_fbx.fbx" },
        { "97b0de812fb144e93b266e69086a4711", "Rushton/rushton_fbx.fbx" },
        { "d3369d943641541cc95d991832a1bef8", "shoebox_fbx.fbx" },
    };

    // The creature FBX files import at the remaster's scale, a tenth of the original's.
    const float CreatureScale = 10f;

    [MenuItem("Koboto/Splash/Set Up Splash Scene")]
    public static void SetUp()
    {
        CopyScene();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
        foreach (var t in all)
        {
            if (PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                PrefabUtility.UnpackPrefabInstance(t.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }

        var camera = all.Select(t => t.GetComponent<Camera>()).First(c => c != null);
        var cameraMove = camera.GetComponentInParent<Animation>();
        var logo = all.First(t => t.name == "introCam_plane").GetComponent<Animation>();
        var sky = camera.transform.Find("Plane");
        var ground = all.First(t => t.name == "Plane" && t.parent == null
                                    && t.GetComponent<Renderer>().sharedMaterial.name == "splashScreenGround");

        foreach (var t in all)
        {
            var face = t.GetComponent<L.Anibox>();
            if (face == null) continue;
            t.localScale *= CreatureScale;
            AddBlink(t.gameObject, face.faceimation);
        }

        var clouds = new List<CloudDrift>();
        foreach (var cloud in all.Select(t => t.GetComponent<L.CloudSplashScreen>()).Where(c => c != null))
        {
            var drift = cloud.gameObject.AddComponent<CloudDrift>();
            drift.speed = cloud.cloudSpeed;
            drift.alongZ = false;
            clouds.Add(drift);
        }

        // The camera rides on a cube, which it is inside of.
        Object.DestroyImmediate(cameraMove.GetComponent<MeshRenderer>());
        Object.DestroyImmediate(cameraMove.GetComponent<MeshFilter>());
        foreach (var a in new[] { cameraMove, logo })
        {
            a.playAutomatically = false;
            a.cullingType = AnimationCullingType.AlwaysAnimate;
        }
        sky.GetComponent<Renderer>().sharedMaterial = OpaqueSky();

        RemoveUnused(all, camera);
        var music = camera.GetComponent<AudioSource>();
        music.playOnAwake = false; // SplashIntro starts it
        music.outputAudioMixerGroup =
            AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath).FindMatchingGroups(string.Empty).First(g => g.name == "Music");

        var splash = new GameObject("Splash");
        var intro = splash.AddComponent<SplashIntro>();
        intro.cam = camera;
        intro.backdrop = sky;
        intro.ground = ground;
        intro.clouds = clouds.ToArray();
        intro.intro = new[] { cameraMove, logo };
        intro.music = music;
        var leave = splash.AddComponent<SimpleSplash>();
        leave.music = music;
        AddOverlay(intro, leave);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("SplashSetup: wrote " + ScenePath);
    }

    static void CopyScene()
    {
        string text = File.ReadAllText(SourcePath);
        foreach (var model in Models)
        {
            string fbx = AssetDatabase.AssetPathToGUID(ModelFolder + model.Value);
            text = text.Replace("fileID: 4300000, guid: " + model.Key, "fileID: 4300000, guid: " + fbx);
        }
        File.WriteAllText(ScenePath, text);
        AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
    }

    static void AddBlink(GameObject creature, L.FaceimationDef face)
    {
        if (face.materialId < 0) return;
        var blink = creature.AddComponent<FaceBlink>();
        blink.materialIndex = face.materialId;
        blink.framesAcross = face.uvAnimationTileX;
        blink.framesDown = face.uvAnimationTileY;
        blink.framesPerSecond = face.framesPerSecond;
        blink.idleTime = face.idleTime;
        blink.offsetTime = face.offsetTime;
    }

    // The original faded the sky in from its material's saved alpha, 0.
    static Material OpaqueSky()
    {
        const string path = ArtFolder + "SplashSky.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (sky == null)
        {
            sky = new Material(AssetDatabase.LoadAssetAtPath<Material>(SkyMaterial));
            AssetDatabase.CreateAsset(sky, path);
        }
        sky.color = Color.white;
        EditorUtility.SetDirty(sky);
        AssetDatabase.SaveAssets();
        return sky;
    }

    static void RemoveUnused(List<Transform> all, Camera camera)
    {
        var unused = new[] { "Sounds", "SplashScreenHost", "blob shadow projector" };
        foreach (var t in all.Where(t => unused.Contains(t.name)).ToList())
            if (t != null) Object.DestroyImmediate(t.gameObject);
        foreach (var t in all.Where(t => t != null))
        {
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            foreach (var c in t.GetComponents<MonoBehaviour>())
                if (c.GetType().Namespace == "Kubrik.Legacy") Object.DestroyImmediate(c);
            foreach (var c in t.GetComponents<Collider>()) Object.DestroyImmediate(c);
            foreach (var c in t.GetComponents<Joint>()) Object.DestroyImmediate(c);
            foreach (var c in t.GetComponents<Rigidbody>()) Object.DestroyImmediate(c);
            if (t != camera.transform)
                foreach (var c in t.GetComponents<AudioSource>()) Object.DestroyImmediate(c);
        }
    }

    static void AddOverlay(SplashIntro intro, SimpleSplash splash)
    {
        var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        // The same rule as the camera's: a 3:2 area that always fits the screen.
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 960f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // The original's button: centred 55% down the screen, 27% of its width by 20% of its height.
        Image play = AddImage(canvas.transform, "PlayButton", "playButtonSplash.png");
        play.preserveAspect = true;
        play.rectTransform.anchoredPosition = new Vector2(0f, -48f);
        play.rectTransform.sizeDelta = new Vector2(389f, 192f);
        var button = play.gameObject.AddComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        UnityEventTools.AddPersistentListener(button.onClick, splash.LoadMain);
        intro.playButton = play.gameObject.AddComponent<CanvasGroup>();

        Image sheet = AddImage(canvas.transform, "CompanyScreen", null);
        Stretch(sheet.rectTransform);
        intro.companyScreen = sheet.gameObject.AddComponent<CanvasGroup>();
        intro.companyScreen.blocksRaycasts = false;

        // Fills the screen without stretching.
        Image company = AddImage(sheet.transform, "CompanyLogo", "qwrkii_iPad.png");
        Stretch(company.rectTransform);
        var fitter = company.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectRatio = 4f / 3f;
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        intro.companyLogo = company.gameObject.AddComponent<CanvasGroup>();

        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    static Image AddImage(Transform parent, string name, string sprite)
    {
        var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(parent, false);
        if (sprite != null) image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + sprite);
        return image;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
