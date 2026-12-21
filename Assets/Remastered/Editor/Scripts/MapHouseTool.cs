using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using L = Kubrik.Legacy;

// Adds remastered level houses (World1_menu_house) to a world map where the original map had level
// buttons (LevelSelectButton objects named l0, l1, ...; the original numbered levels from 0 within
// each world, so "l6" is the world's level 7), and hides the original buttons, which do nothing in
// the remaster. WorldMap numbers houses by their order in the hierarchy and gives house i the i-th
// live level, so the houses must follow GameData's live levels for that world in order. Each house
// is named after its level's scene (Level15 for World1/Level15) and stands at that level's original
// button, so a level that is not live yet leaves a gap on the path until it is.
// World numbers count live worlds, as the game does.
//
// Koboto > Map > Survey World N map                 logs houses and original buttons with world positions.
// Koboto > Map > Add World N houses for live levels adds a house for each live level that lacks one,
//                                                   puts them in GameData's order and saves.
// Batch: -executeMethod MapHouseTool.AddHousesForLiveLevels (World 1)
//        -executeMethod MapHouseTool.AddWorld2HousesForLiveLevels
public static class MapHouseTool {

    const string HousePrefab = "Assets/Remastered/Prefabs/Menus/World1_menu_house.prefab";
    const string IglooHousePrefab = "Assets/Remastered/Prefabs/Menus/World2_menu_house.prefab";

    // World 2's houses are igloos (see MakeWorld2HousesIgloos); the others, cottages.
    static string HousePrefabFor(int world) {
        return world == 2 && AssetDatabase.LoadAssetAtPath<GameObject>(IglooHousePrefab) != null ? IglooHousePrefab : HousePrefab;
    }

    public static string MapScene(int world) {
        return "Assets/Remastered/Scenes/World" + world + "_Map.unity";
    }

    // House names for World 1's live levels, in GameData order ("Level15" for World1/Level15).
    public static string[] LiveHouseNames() {
        return LiveHouseNames(1);
    }

    public static string[] LiveHouseNames(int world) {
        var gameData = Resources.Load<GameData>("GameData/GameData");
        return gameData.worldData.Where(w => w.live).ElementAt(world - 1).levelData
            .Where(l => l.live)
            .Select(l => System.IO.Path.GetFileName(l.scenePath))
            .ToArray();
    }

    static int SlotOf(string houseName) {
        return int.Parse(houseName.Substring("Level".Length));
    }

    [MenuItem("Koboto/Map/Add World 1 houses for live levels")]
    public static void AddHousesForLiveLevels() {
        AddHouses(1);
    }

    [MenuItem("Koboto/Map/Add World 2 houses for live levels")]
    public static void AddWorld2HousesForLiveLevels() {
        AddHouses(2);
    }

    static void AddHouses(int world) {
        var scene = EditorSceneManager.OpenScene(MapScene(world));
        if (!AddHousesInScene(world, scene, null)) return;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[MapHouseTool] Houses: " + string.Join(", ", Houses(scene).Select(h => h.name)) + "; saved " + MapScene(world));
    }

    // Adds the missing houses to an open map scene. The new houses copy the template's parent,
    // rotation, scale and depth (x); without a template, the scene's last house is the template.
    public static bool AddHousesInScene(int world, UnityEngine.SceneManagement.Scene scene, Transform template) {
        var houses = Houses(scene).ToDictionary(h => h.name, h => h.transform);
        if (template == null) {
            var all = Houses(scene);
            if (all.Length == 0) {
                Debug.LogError("[MapHouseTool] " + scene.path + " has no house to copy; build the map first");
                return false;
            }
            template = all.Last().transform;
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HousePrefabFor(world));
        var buttons = OriginalButtons(scene);

        Transform previous = null;
        foreach (string name in LiveHouseNames(world)) {
            Transform house;
            if (!houses.TryGetValue(name, out house)) {
                int slot = SlotOf(name);
                Transform button = buttons.FirstOrDefault(b => b.name == "l" + (slot - 1));
                if (button == null) {
                    Debug.LogError("[MapHouseTool] No original button l" + (slot - 1) + " for " + name + " in " + scene.path);
                    return false;
                }
                house = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene)).transform;
                house.name = name;
                house.SetParent(template.parent, false);
                house.localRotation = template.localRotation;
                house.localScale = template.localScale;
                // Stand the house where the original button stood along the path, at the same depth
                // as the existing houses, with its base at the button's base.
                house.position = new Vector3(template.position.x, button.position.y, button.position.z);
                Vector3 offset = Bottom(button) - Bottom(house);
                house.position += new Vector3(0f, offset.y, 0f);
                Debug.Log("[MapHouseTool] Added " + name + " at " + V(house.position) + " (button " + button.name + " at " + V(button.position) + ")");
            }
            if (previous != null && house.parent == previous.parent) {
                house.SetSiblingIndex(previous.GetSiblingIndex() + 1);
            } else if (previous == null) {
                house.SetSiblingIndex(0);
            }
            previous = house;
        }

        foreach (Transform b in buttons) {
            b.gameObject.SetActive(false);
        }
        return true;
    }

    [MenuItem("Koboto/Map/Survey World 1 map")]
    public static void Survey() {
        Survey(1);
    }

    [MenuItem("Koboto/Map/Survey World 2 map")]
    public static void SurveyWorld2() {
        Survey(2);
    }

    static void Survey(int world) {
        var scene = EditorSceneManager.OpenScene(MapScene(world));
        var sb = new StringBuilder("[MapHouseTool] Survey World " + world + "\n");
        foreach (LevelSelector house in Houses(scene)) {
            Transform t = house.transform;
            sb.AppendFormat("house {0} pos {1} rot {2} scale {3} parent {4}\n", t.name, V(t.position), V(t.eulerAngles), V(t.lossyScale), t.parent.name);
        }
        foreach (Transform b in OriginalButtons(scene)) {
            sb.AppendFormat("button {0} pos {1} active {2} renderersBottom {3}\n", b.name, V(b.position), b.gameObject.activeSelf, V(Bottom(b)));
        }
        Debug.Log(sb.ToString());
    }

    public static LevelSelector[] Houses(UnityEngine.SceneManagement.Scene scene) {
        WorldMap map = null;
        foreach (var root in scene.GetRootGameObjects()) {
            map = root.GetComponentInChildren<WorldMap>(true);
            if (map != null) break;
        }
        return map != null ? map.GetComponentsInChildren<LevelSelector>(true) : new LevelSelector[0];
    }

    // The original level buttons (LevelSelectButton objects named l0, l1, ...), in number order.
    public static Transform[] OriginalButtons(UnityEngine.SceneManagement.Scene scene) {
        return scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<L.LevelSelectButton>(true))
            .Select(b => b.transform)
            .Where(t => System.Text.RegularExpressions.Regex.IsMatch(t.name, @"^l\d+$"))
            .OrderBy(t => int.Parse(t.name.Substring(1)))
            .ToArray();
    }

    // The original maps joined their floor pieces with RuntimeConnector slopes built when the map
    // loaded; the remaster keeps only their data (a Legacy stand-in), so the slopes were missing.
    // Builds each one as a Connector in place (its two floor pieces, its bottom material, twice
    // its points like the levels' connectors) and removes the stand-in. Saves the map.
    //   -executeMethod MapHouseTool.BuildConnectorsFromCommandLine -world 2
    public static void BuildConnectorsFromCommandLine() {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-world");
        BuildConnectors(i >= 0 ? int.Parse(args[i + 1]) : 2);
    }

    [MenuItem("Koboto/Map/Build World 2 map connectors")]
    public static void BuildWorld2Connectors() { BuildConnectors(2); }

    static void BuildConnectors(int world) {
        var scene = EditorSceneManager.OpenScene(MapScene(world));
        var sb = new StringBuilder("[MapHouseTool] Build World " + world + " map connectors\n");
        int built = 0;
        foreach (var rtc in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<L.RuntimeConnector>(true)).ToList()) {
            var go = rtc.gameObject;
            if (rtc.parentLeft == null || rtc.parentRight == null
                || rtc.parentLeft.GetComponent<MeshFilter>() == null || rtc.parentRight.GetComponent<MeshFilter>() == null) {
                sb.AppendFormat("  {0}: its floor pieces are missing; left as it is\n", go.name);
                continue;
            }
            var c = go.AddComponent<Connector>();
            c.SetParentObjs(rtc.parentLeft, rtc.parentRight);
            c.Init(rtc.worldMaterial);
            c.UpdateMesh(Mathf.Max(rtc.nPoints, 2) * UpdateConnectors.PointsMultiplier);
            sb.AppendFormat("  {0}: {1} to {2}, {3} points\n", go.name, rtc.parentLeft.name, rtc.parentRight.name, c.numPoints);
            Object.DestroyImmediate(rtc);
            built++;
        }
        Debug.Log(sb.ToString());
        if (built > 0) {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    [MenuItem("Koboto/Map/Rest World 1 houses on platforms")]
    public static void RestWorld1Houses() { RestHouses(1, false); }

    [MenuItem("Koboto/Map/Rest World 2 houses on platforms")]
    public static void RestWorld2Houses() { RestHouses(2, false); }

    // -executeMethod MapHouseTool.RestHousesFromCommandLine -world 2 [-dryRun]
    public static void RestHousesFromCommandLine() {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-world");
        RestHouses(i >= 0 ? int.Parse(args[i + 1]) : 2, args.Contains("-dryRun"));
    }

    // Stands each house on the floor under it (the "-floor" pieces and built connectors; not trees
    // or clouds): its base HouseSink into the floor's top, the whole house on floor. A house that
    // hangs off its floor moves along the path (z) by the least that puts it all on floor, keeping
    // close to its height. Logs each move; with dryRun, changes nothing.
    static void RestHouses(int world, bool dryRun) {
        var scene = EditorSceneManager.OpenScene(MapScene(world));
        var floors = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true))
            .Where(f => f.sharedMesh != null && f.GetComponent<Renderer>() != null && f.GetComponent<Renderer>().enabled
                        && f.gameObject.activeInHierarchy && IsFloor(f.transform))
            .ToList();
        var added = floors.Select(f => f.gameObject.AddComponent<MeshCollider>()).ToList();
        foreach (var c in added) c.sharedMesh = c.GetComponent<MeshFilter>().sharedMesh;
        Physics.SyncTransforms();
        var sb = new StringBuilder("[MapHouseTool] Rest World " + world + " houses on platforms" + (dryRun ? " (dry run)" : "") + "\n");
        int moved = 0;
        foreach (LevelSelector house in Houses(scene)) {
            Bounds b;
            if (!ShownBounds(house.transform, out b)) continue;
            float step = b.size.z * 0.05f, reach = b.size.z * 2f;
            float best = float.NaN, bestTop = 0f;
            for (float d = 0f; d <= reach && float.IsNaN(best); d += step) {
                foreach (float shift in d == 0f ? new[] { 0f } : new[] { -d, d }) {
                    if (Supported(b, shift, added, out float top)) { best = shift; bestTop = top; break; }
                }
            }
            if (float.IsNaN(best)) {
                sb.AppendFormat("  {0}: no floor under it within {1:0.0}; left at {2}\n", house.name, reach, V(house.transform.position));
                continue;
            }
            float dy = bestTop - HouseSink - b.min.y;
            bool moves = Mathf.Abs(dy) > 0.01f || Mathf.Abs(best) > 0.01f;
            sb.AppendFormat("  {0}: base {1:0.00} on floor {2:0.00}, move y {3:+0.00;-0.00;0}, z {4:+0.00;-0.00;0}{5}\n",
                house.name, b.min.y, bestTop, dy, best, moves ? "" : " (already there)");
            if (moves && !dryRun) {
                Undo.RecordObject(house.transform, "Rest house on platform");
                house.transform.position += new Vector3(0f, dy, best);
                moved++;
            }
        }
        foreach (var c in added) Object.DestroyImmediate(c);
        Debug.Log(sb.ToString());
        if (moved > 0) {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[MapHouseTool] Moved " + moved + " houses; saved " + MapScene(world));
        }
    }

    // How far a house's base sits into its floor: the median of the World 1 houses as placed by hand.
    const float HouseSink = 0.15f;

    static bool IsFloor(Transform t) {
        for (; t != null; t = t.parent)
            if (t.name.Contains("-floor") || t.GetComponent<Connector>() != null || t.GetComponent<L.Connector>() != null) return true;
        return false;
    }

    // Whether the house's footprint, moved by shift along z, is all on floor: rays down at its
    // back, middle and front each find a floor top within a house height of its base, not too
    // steep between them. Top is the lowest of them: on a slope the house's downhill side rests on
    // the floor and its uphill side sits into it, as on World 1's S-slope.
    static bool Supported(Bounds b, float shift, System.Collections.Generic.List<MeshCollider> floors, out float top) {
        top = float.NegativeInfinity;
        float margin = b.size.z * 0.15f;
        float lowest = float.PositiveInfinity, highest = float.NegativeInfinity;
        foreach (float z in new[] { b.min.z + margin, b.center.z, b.max.z - margin }) {
            var origin = new Vector3(b.center.x, b.max.y + b.size.y, z + shift);
            var hits = Physics.RaycastAll(origin, Vector3.down, b.size.y * 4f)
                .Where(h => floors.Contains(h.collider as MeshCollider) && Mathf.Abs(h.point.y - b.min.y) < b.size.y)
                .OrderBy(h => Mathf.Abs(h.point.y - b.min.y)).ToList();
            if (hits.Count == 0) return false;
            highest = Mathf.Max(highest, hits[0].point.y);
            lowest = Mathf.Min(lowest, hits[0].point.y);
        }
        top = lowest;
        return highest - lowest < b.size.y * 0.5f;
    }

    // Lowest point of the object's shown renderers, or its position if it has none.
    public static Vector3 Bottom(Transform t) {
        Bounds b;
        if (!ShownBounds(t, out b)) return t.position;
        return new Vector3(b.center.x, b.min.y, b.center.z);
    }

    // The bounds of what the object shows: its enabled renderers (not particles) that are active up
    // to it, whether or not the object itself is active.
    static bool ShownBounds(Transform root, out Bounds b) {
        b = default(Bounds);
        bool any = false;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            bool shown = true;
            for (Transform t = r.transform; t != null && t != root; t = t.parent)
                if (!t.gameObject.activeSelf) { shown = false; break; }
            if (!shown) continue;
            if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; }
        }
        return any;
    }

    // World 2's houses are igloos, as the original level buttons showed in World 2 (its
    // LevelSelectButton holds the three worlds' house models). Makes World2_menu_house, a variant of
    // World1_menu_house whose model wrapper (Selector/world1_house, which the select animation
    // scales and turns by that name) holds the igloo, at the size the original button gave it, in
    // place of the cottage. Then makes each World 2 map house one, keeping its place along the path,
    // and rests it on the floor.
    //   -executeMethod MapHouseTool.MakeWorld2HousesIgloos
    [MenuItem("Koboto/Map/Make World 2 houses igloos")]
    public static void MakeWorld2HousesIgloos() {
        GameObject igloo = IglooHouse();
        var scene = EditorSceneManager.OpenScene(MapScene(2));
        var sb = new StringBuilder("[MapHouseTool] World 2 houses made igloos\n");
        int made = 0;
        foreach (LevelSelector house in Houses(scene)) {
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(house.gameObject);
            if (root != house.gameObject || PrefabUtility.GetCorrespondingObjectFromSource(root) == igloo) continue;
            Bounds before, after;
            ShownBounds(house.transform, out before);
            PrefabUtility.ReplacePrefabAssetOfPrefabInstance(root, igloo,
                new PrefabReplacingSettings { changeRootNameToAssetName = false }, InteractionMode.AutomatedAction);
            ShownBounds(house.transform, out after);
            house.transform.position += new Vector3(0f, 0f, before.center.z - after.center.z);
            sb.AppendFormat("  {0}\n", house.name);
            made++;
        }
        Debug.Log(sb.ToString());
        if (made > 0) {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        RestHouses(2, false);
    }

    const string IglooModel = "Assets/Original/Local Assets/Models/World/world2_house_fbx.fbx";
    const string IglooMaterials = "Assets/Original/Local Assets/Models/World/Materials/world2_house-ig_";

    static GameObject IglooHouse() {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(IglooHousePrefab);
        if (existing != null) return existing;
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HousePrefab));
        try {
            Transform wrapper = instance.transform.Find("Selector/world1_house");
            Transform cottage = wrapper.Find("world1_house");
            cottage.gameObject.SetActive(false);
            var cottageRenderer = cottage.GetComponent<MeshRenderer>();
            // As houseW2 and the original button: the dome, and its snow skirt a little below it.
            var dome = Part("world2_house", wrapper, IglooMesh(4300000), "lambert4.mat", cottageRenderer);
            // The original button scaled the igloo 0.04669 where the cottage was 0.05.
            dome.localScale = Vector3.one * (0.04669f / 0.05f);
            var skirt = Part("ig:pPlane1", dome, IglooMesh(4300002), "lambert8.mat", cottageRenderer);
            skirt.localPosition = new Vector3(0f, -0.10462539f, -0.14771807f);
            return PrefabUtility.SaveAsPrefabAsset(instance, IglooHousePrefab);
        } finally {
            Object.DestroyImmediate(instance);
        }
    }

    static Transform Part(string name, Transform parent, Mesh mesh, string material, MeshRenderer like) {
        var go = new GameObject(name);
        go.layer = like.gameObject.layer;
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(IglooMaterials + material);
        r.shadowCastingMode = like.shadowCastingMode;
        r.receiveShadows = like.receiveShadows;
        if (r.sharedMaterial == null) throw new System.Exception("[MapHouseTool] Missing " + IglooMaterials + material);
        return go.transform;
    }

    static Mesh IglooMesh(long fileId) {
        foreach (var m in AssetDatabase.LoadAllAssetsAtPath(IglooModel).OfType<Mesh>()) {
            string guid; long id;
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m, out guid, out id) && id == fileId) return m;
        }
        throw new System.Exception("[MapHouseTool] No mesh " + fileId + " in " + IglooModel);
    }

    static string V(Vector3 v) {
        return string.Format("({0:0.00}, {1:0.00}, {2:0.00})", v.x, v.y, v.z);
    }
}
