using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Stage 3 asset setup: the Catapult tool prefab, the Catapult and Jetpack HUD buttons, and the
// tool test level.

// Each step can be re-run; it replaces what it made before.
// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod ToolSetupTool.SetUpAll
public static class ToolSetupTool
{
    const string CatapultPrefabPath = "Assets/Remastered/Resources/Prefabs/Attachments/Catapult.prefab";
    const string CatapultModelPath = "Assets/Original/Local Assets/Models/Tools/catapult_fbx.fbx";
    const string CatapultSourceMaterialPath = "Assets/Original/Local Assets/Models/Tools/Materials/catapult-catapult_shader.mat";
    const string CatapultMaterialPath = "Assets/Remastered/Materials/Attachments/Catapult.mat";
    const string CatapultSoundPath = "Assets/Original/FX/catapult_02d.wav";
    const string CatapultIconPath = "Assets/Remastered/Sprites/AttachmentIcons/Catapult.png";
    const string JetpackIconPath = "Assets/Remastered/Sprites/AttachmentIcons/Jetpack.png";

    const string GamePrefabPath = "Assets/Remastered/Resources/Game.prefab";
    const string TestLevelSource = "Assets/Remastered/Scenes/World1/Level06.unity";
    const string TestLevelPath = "Assets/Remastered/Scenes/Test/ToolTest.unity";

    [MenuItem("Koboto/Tools/Set Up Everything (Catapult, HUD buttons, test level)")]
    public static void SetUpAll()
    {
        BuildCatapultPrefab();
        AddCatapultButton();
        AddJetpackButton();
        BuildToolTestLevel();
    }


    // ---------------------------------------------------------------- Catapult prefab

    [MenuItem("Koboto/Tools/Build Catapult Prefab")]
    public static void BuildCatapultPrefab()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(CatapultModelPath);
        if (model == null) { Debug.LogError("ToolSetup: missing " + CatapultModelPath); return; }

        var root = new GameObject("Catapult");
        var catapult = root.AddComponent<AttachmentCatapult>();
        catapult.attachmentType = EAttachmentType.Catapult;
        catapult.colliderType = EColliderType.Capsule;

        // The model is the arm that flips. Its rest pose mirrors the original's catapult on the
        // creature's back; turn it in the prefab if it faces the wrong way.
        var arm = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(arm, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        arm.name = "catapult_model";
        arm.transform.SetParent(root.transform, false);
        arm.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        arm.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        foreach (var c in arm.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        catapult.arm = arm.transform;

        var material = CatapultMaterial();
        if (material != null)
        {
            foreach (var r in arm.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                r.sharedMaterials = mats;
            }
        }

        var audio = root.AddComponent<AudioSource>();
        audio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(CatapultSoundPath);
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;
        if (audio.clip == null) Debug.LogWarning("ToolSetup: missing " + CatapultSoundPath);

        PrefabUtility.SaveAsPrefabAsset(root, CatapultPrefabPath);
        Object.DestroyImmediate(root);
        Debug.Log("ToolSetup: wrote " + CatapultPrefabPath);
    }

    // A Standard-shader copy of the original catapult material, like the other remastered tools.
    static Material CatapultMaterial()
    {
        var source = AssetDatabase.LoadAssetAtPath<Material>(CatapultSourceMaterialPath);
        var material = AssetDatabase.LoadAssetAtPath<Material>(CatapultMaterialPath);
        if (material == null)
        {
            EnsureFolder(Path.GetDirectoryName(CatapultMaterialPath).Replace('\\', '/'));
            material = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(material, CatapultMaterialPath);
        }
        if (source != null && source.mainTexture != null) material.mainTexture = source.mainTexture;
        material.SetFloat("_Glossiness", 0.2f);
        EditorUtility.SetDirty(material);
        return material;
    }

    // ---------------------------------------------------------------- HUD button

    [MenuItem("Koboto/Tools/Add Catapult HUD Button")]
    public static void AddCatapultButton()
    {
        AddButtonCopiedFromHammer(EAttachmentType.Catapult, CatapultIconPath, "CatapultButton", false);
    }

    // Game.prefab never had a jetpack button (the only one was a stray copy in the unused
    // EasyJet scene), so jetpacks fitted at spawn could not be fired or counted.
    [MenuItem("Koboto/Tools/Add Jetpack HUD Button")]
    public static void AddJetpackButton()
    {
        AddButtonCopiedFromHammer(EAttachmentType.Jetpack, JetpackIconPath, "JetpackButton", true);
    }

    static void AddButtonCopiedFromHammer(EAttachmentType type, string iconPath, string name, bool jetpack)
    {
        var icon = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
        if (icon == null) { Debug.LogError("ToolSetup: " + iconPath + " is not imported as a sprite"); return; }

        var game = PrefabUtility.LoadPrefabContents(GamePrefabPath);
        try
        {
            UIAttachmentButton hammer = null;
            foreach (var b in game.GetComponentsInChildren<UIAttachmentButton>(true))
            {
                if (b.attachmentType == type)
                {
                    Object.DestroyImmediate(b.gameObject);
                    continue;
                }
                if (b.attachmentType == EAttachmentType.Hammer) hammer = b;
            }
            if (hammer == null) { Debug.LogError("ToolSetup: no Hammer button in Game.prefab to copy"); return; }


            Sprite hammerIcon = null;
            foreach (var img in hammer.GetComponentsInChildren<Image>(true))
            {
                if (img.sprite != null && img.sprite.name == "Hammer") hammerIcon = img.sprite;
            }

            var copy = Object.Instantiate(hammer.gameObject, hammer.transform.parent);
            copy.name = name;
            if (jetpack)
            {
                // Last in the row, apart from the fit/remove tool buttons.
                copy.transform.SetAsLastSibling();
                Object.DestroyImmediate(copy.GetComponent<UIAttachmentButton>());
                copy.AddComponent<UIJetpackButton>().attachmentType = type;
            }
            else
            {
                copy.transform.SetSiblingIndex(hammer.transform.GetSiblingIndex() + 1);
                copy.GetComponent<UIAttachmentButton>().attachmentType = type;
            }

            int swapped = 0;
            foreach (var img in copy.GetComponentsInChildren<Image>(true))
            {
                if (img.sprite != null && (img.sprite == hammerIcon || img.sprite.name == "Hammer"))
                {
                    img.sprite = icon;
                    swapped++;
                }
            }
            if (swapped == 0) Debug.LogWarning("ToolSetup: could not find the hammer icon on the copied button; set the " + type + " icon by hand");
            PrefabUtility.SaveAsPrefabAsset(game, GamePrefabPath);
            Debug.Log("ToolSetup: added the " + type + " button to Game.prefab");

        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(game);
        }
    }

    // ---------------------------------------------------------------- Tool test level

    // A copy of Level 6 (for its cameras, lighting, goal and breakable walls) with a flat test
    // strip added below the level, two creatures, every tool, and 99 jetpacks.
    // Play it from the level list (L on the world map) with the "Tool test level" debug button.
    // The original's flame flickered between the two frames of its texture (Anibox).
    [MenuItem("Koboto/Tools/Add Jetpack Flame Flicker")]
    public static void AddJetpackFlicker()
    {
        const string path = "Assets/Remastered/Resources/Prefabs/Attachments/JetPack.prefab";
        var original = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Original/Prefabs/Components/JetPack.prefab");
        var flicker = original.GetComponentInChildren<Kubrik.Legacy.Anibox>(true);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name != flicker.name) continue;
            foreach (var old in r.GetComponents<FaceBlink>()) Object.DestroyImmediate(old);
            Debug.Log("ToolSetup: jetpack flame flickers: " + (FaceBlink.Add(r.gameObject, flicker.faceimation) != null));
        }
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    [MenuItem("Koboto/Tools/Build Tool Test Level")]
    public static void BuildToolTestLevel()
    {
        EnsureFolder(Path.GetDirectoryName(TestLevelPath).Replace('\\', '/'));
        AssetDatabase.DeleteAsset(TestLevelPath);
        if (!AssetDatabase.CopyAsset(TestLevelSource, TestLevelPath))
        {
            Debug.LogError("ToolSetup: could not copy " + TestLevelSource);
            return;
        }
        var scene = EditorSceneManager.OpenScene(TestLevelPath, OpenSceneMode.Single);

        Level level = Object.FindFirstObjectByType<Level>();
        if (level == null || level.kobotoSpawnInfo == null || level.kobotoSpawnInfo.Length == 0)
        {
            Debug.LogError("ToolSetup: Level06 copy has no Level or spawn point");
            return;
        }

        // Find the floor of the level geometry so the strip sits clear below it.
        Bounds levelBounds = new Bounds(level.kobotoSpawnInfo[0].spawnPoint.position, Vector3.one);
        foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (col.isTrigger) continue;
            levelBounds.Encapsulate(col.bounds);
        }

        // A scene root, so the level's own scaling does not apply to the strip.
        var strip = new GameObject("ToolTestStrip").transform;
        float y0 = levelBounds.min.y - 30f;
        float z0 = levelBounds.min.z + 10f;
        strip.position = new Vector3(0f, y0, z0);

        Material floorMat = FindFloorMaterial();
        Material magnetMat = new Material(Shader.Find("Standard")) { color = new Color(0.75f, 0.2f, 0.2f) };
        EnsureFolder("Assets/Remastered/Scenes/Test");
        AssetDatabase.CreateAsset(magnetMat, "Assets/Remastered/Scenes/Test/ToolTestMagnetic.mat");

        // Layout along the strip (z metres from the start, y metres above the floor top).
        Block(strip, "Floor", floorMat, -10f, 160f, -1f, 0f);
        Block(strip, "BackWall", floorMat, -12f, -10f, 0f, 12f);
        Block(strip, "EndWall", floorMat, 160f, 162f, 0f, 12f);
        // 1: magnetic ceiling (Magnet pulls up to it).
        var magnetic = Block(strip, "MagneticCeiling", magnetMat, 10f, 20f, 5f, 5.6f);
        magnetic.tag = "magnetic";
        // 2: a loose box to land on with the Spring, or knock with the Hammer.
        var box = Block(strip, "LooseBox", floorMat, 28f, 29.2f, 0f, 1.2f);
        var rb = box.AddComponent<Rigidbody>();
        rb.mass = 3f;
        rb.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezeRotationY | RigidbodyConstraints.FreezeRotationZ;
        // 3: a breakable wall copied from the level (Hammer).
        CopyBreakableWall(level, strip, 40f);
        // 4: ramp up to a high ledge, then a drop (Parachute, Propeller, Jetpack, Spring).
        Ramp(strip, floorMat, 52f, 66f, 0f, 6f);
        Block(strip, "Ledge", floorMat, 66f, 86f, 5f, 6f);
        Block(strip, "LedgeSupport", floorMat, 66f, 67f, 0f, 5f);
        // 5: a low tunnel with a ceiling to drive along (DoubleWheels).
        Block(strip, "TunnelCeiling", floorMat, 100f, 120f, 3f, 3.6f);
        Ramp(strip, floorMat, 94f, 100f, 0f, 3f);
        // 6: a pit with a far edge (Jetpack, Propeller over a gap).
        Block(strip, "PitEdge", floorMat, 135f, 136f, 0f, 2.5f);

        // Two creatures (Magnet links, Catapult): spawn A on the left, B just behind it.
        var spawnA = level.kobotoSpawnInfo[0].spawnPoint;
        spawnA.position = strip.position + new Vector3(0f, 1.2f, 0f);
        var spawnB = new GameObject("SpawnPointB").transform;
        spawnB.SetParent(spawnA.parent, true);
        spawnB.position = strip.position + new Vector3(0f, 1.2f, -3f);
        level.kobotoSpawnInfo = new[] {
            level.kobotoSpawnInfo[0],
            new KobotoSpawnInfo { kobotoType = level.kobotoSpawnInfo[0].kobotoType, spawnPoint = spawnB },
        };

        level.availableAttachments = new List<EAttachmentType>();
        foreach (EAttachmentType t in System.Enum.GetValues(typeof(EAttachmentType))) level.availableAttachments.Add(t);
        level.startingJetpacks = 99;
        level.toolLimits = new List<ToolLimit>();

        // Widen the world zone to take in the strip, so creatures there count as inside the level.
        var world = Object.FindFirstObjectByType<LevelZoneWorld>();
        if (world != null)
        {
            Vector3 c = world.transform.position;
            float minY = y0 - 8f, maxZ = z0 + 170f, minZ = z0 - 20f;
            world.extentVNeg = Mathf.Max(world.extentVNeg, c.y - minY);
            world.extentHNeg = Mathf.Max(world.extentHNeg, c.z - minZ);
            world.extentHPos = Mathf.Max(world.extentHPos, maxZ - c.z);
            EditorUtility.SetDirty(world);
        }
        else
        {
            Debug.LogWarning("ToolSetup: no LevelZoneWorld found; creatures on the strip may count as out of bounds");
        }

        EditorUtility.SetDirty(level);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        // Keep it in the build list (the copy gets a new GUID each time) so AppController can load it.
        var buildScenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        buildScenes.RemoveAll(s => s.path == TestLevelPath);
        buildScenes.Add(new EditorBuildSettingsScene(TestLevelPath, true));
        EditorBuildSettings.scenes = buildScenes.ToArray();

        Debug.Log("ToolSetup: wrote " + TestLevelPath + " (strip at y " + y0 + ", z " + z0 + ")");
    }

    static GameObject Block(Transform strip, string name, Material mat, float z1, float z2, float y1, float y2)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(strip, false);
        go.transform.localPosition = new Vector3(0f, (y1 + y2) * 0.5f, (z1 + z2) * 0.5f);
        go.transform.localScale = new Vector3(6f, y2 - y1, z2 - z1);
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static void Ramp(Transform strip, Material mat, float z1, float z2, float y1, float y2)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Ramp";
        go.transform.SetParent(strip, false);
        float dz = z2 - z1, dy = y2 - y1;
        float length = Mathf.Sqrt(dz * dz + dy * dy);
        float angle = Mathf.Atan2(dy, dz) * Mathf.Rad2Deg;
        go.transform.localRotation = Quaternion.Euler(-angle, 0f, 0f);
        // Put the top surface on the line from (z1, y1) to (z2, y2).
        Vector3 mid = new Vector3(0f, (y1 + y2) * 0.5f, (z1 + z2) * 0.5f);
        go.transform.localPosition = mid - go.transform.localRotation * Vector3.up * 0.25f;
        go.transform.localScale = new Vector3(6f, 0.5f, length);
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static void CopyBreakableWall(Level level, Transform strip, float z)
    {
        var group = Object.FindFirstObjectByType<LevelObjectBreakableGroup>();
        if (group == null) { Debug.LogWarning("ToolSetup: no breakable wall in the level to copy"); return; }
        var copy = Object.Instantiate(group.gameObject, group.transform.parent);
        copy.name = "TestBreakableWall";
        // Sit the copy on the strip floor at z.
        Bounds b = RendererBounds(copy);
        Vector3 target = strip.position + new Vector3(0f, 0f, z);
        copy.transform.position += new Vector3(target.x - b.center.x, target.y - b.min.y, target.z - b.center.z);
    }

    static Bounds RendererBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    static Material FindFloorMaterial()
    {
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.name.StartsWith("w1p1-floor") && r.sharedMaterial != null) return r.sharedMaterial;
        }
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.GetComponent<Collider>() != null && r.sharedMaterial != null) return r.sharedMaterial;
        }
        return null;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
