using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds remastered level houses (World1_menu_house) to the World 1 map where the original map had
// level buttons (LevelSelectButton objects named l0, l1, ...; the original numbered levels from 0,
// so "l6" is level 7), and hides the original buttons, which do nothing in the remaster.
// WorldMap numbers houses by their order in the hierarchy and gives house i the i-th live level, so
// the houses must follow GameData's live World 1 levels in order. Each house is named after its
// level's scene (Level15 for World1/Level15) and stands at that level's original button, so a level
// that is not live yet (14, say) leaves a gap on the path until it is.
//
// Koboto > Map > Survey World 1 map                 logs houses and original buttons with world positions.
// Koboto > Map > Add World 1 houses for live levels adds a house for each live level that lacks one,
//                                                   puts them in GameData's order and saves.
// Batch: -executeMethod MapHouseTool.AddHousesForLiveLevels
public static class MapHouseTool {

    const string MapScene = "Assets/Remastered/Scenes/World1_Map.unity";
    const string HousePrefab = "Assets/Remastered/Prefabs/Menus/World1_menu_house.prefab";

    // House names for World 1's live levels, in GameData order ("Level15" for World1/Level15).
    public static string[] LiveHouseNames() {
        var gameData = Resources.Load<GameData>("GameData/GameData");
        return gameData.worldData.First(w => w.live).levelData
            .Where(l => l.live)
            .Select(l => System.IO.Path.GetFileName(l.scenePath))
            .ToArray();
    }

    static int SlotOf(string houseName) {
        return int.Parse(houseName.Substring("Level".Length));
    }

    [MenuItem("Koboto/Map/Add World 1 houses for live levels")]
    public static void AddHousesForLiveLevels() {
        var scene = EditorSceneManager.OpenScene(MapScene);
        var houses = Houses().ToDictionary(h => h.name, h => h.transform);
        Transform template = Houses().Last().transform;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HousePrefab);
        var buttons = OriginalButtons();

        Transform previous = null;
        foreach (string name in LiveHouseNames()) {
            Transform house;
            if (!houses.TryGetValue(name, out house)) {
                int slot = SlotOf(name);
                Transform button = buttons.FirstOrDefault(b => b.name == "l" + (slot - 1));
                if (button == null) {
                    Debug.LogError("[MapHouseTool] No original button l" + (slot - 1) + " for " + name);
                    return;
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
            }
            previous = house;
        }

        foreach (Transform b in buttons) {
            b.gameObject.SetActive(false);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[MapHouseTool] Houses: " + string.Join(", ", Houses().Select(h => h.name)) + "; saved " + MapScene);
    }

    [MenuItem("Koboto/Map/Survey World 1 map")]
    public static void Survey() {
        EditorSceneManager.OpenScene(MapScene);
        var sb = new StringBuilder("[MapHouseTool] Survey\n");
        foreach (LevelSelector house in Houses()) {
            Transform t = house.transform;
            sb.AppendFormat("house {0} pos {1} rot {2} scale {3} parent {4}\n", t.name, V(t.position), V(t.eulerAngles), V(t.lossyScale), t.parent.name);
        }
        foreach (Transform b in OriginalButtons()) {
            sb.AppendFormat("button {0} pos {1} active {2} renderersBottom {3}\n", b.name, V(b.position), b.gameObject.activeSelf, V(Bottom(b)));
        }
        Debug.Log(sb.ToString());
    }

    static LevelSelector[] Houses() {
        var map = Object.FindFirstObjectByType<WorldMap>();
        return map.GetComponentsInChildren<LevelSelector>(true);
    }

    static Transform[] OriginalButtons() {
        return Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => System.Text.RegularExpressions.Regex.IsMatch(t.name, @"^l\d+$") && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
            .OrderBy(t => int.Parse(t.name.Substring(1)))
            .ToArray();
    }

    // Lowest point of the object's renderers, or its position if it has none.
    static Vector3 Bottom(Transform t) {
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
