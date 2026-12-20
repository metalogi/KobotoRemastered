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
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HousePrefab);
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

    // Lowest point of the object's renderers, or its position if it has none.
    public static Vector3 Bottom(Transform t) {
        var renderers = t.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return t.position;
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return new Vector3(b.center.x, b.min.y, b.center.z);
    }

    static string V(Vector3 v) {
        return string.Format("({0:0.00}, {1:0.00}, {2:0.00})", v.x, v.y, v.z);
    }
}
