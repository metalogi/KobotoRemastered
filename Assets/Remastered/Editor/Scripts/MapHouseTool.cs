using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds remastered level houses (World1_menu_house) to the World 1 map where the original map had
// level buttons (LevelSelectButton objects named l0, l1, ...; the original numbered levels from 0,
// so "l6" is level 7), and hides the original buttons, which do nothing in the remaster.
// WorldMap numbers houses by their order in the hierarchy, so new houses go after the last one.
//
// Koboto > Map > Survey World 1 map           logs houses and original buttons with world positions.
// Koboto > Map > Add World 1 houses up to 10  adds houses for missing levels up to 10 and saves.
public static class MapHouseTool {

    const string MapScene = "Assets/Remastered/Scenes/World1_Map.unity";
    const string HousePrefab = "Assets/Remastered/Prefabs/Menus/World1_menu_house.prefab";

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

    [MenuItem("Koboto/Map/Add World 1 houses up to 10")]
    public static void AddUpTo10() {
        AddHouses(10);
    }

    public static void AddHouses(int upToLevel) {
        var scene = EditorSceneManager.OpenScene(MapScene);
        LevelSelector[] houses = Houses();
        Transform last = houses.Last().transform;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HousePrefab);
        var buttons = OriginalButtons();

        for (int level = houses.Length + 1; level <= upToLevel; level++) {
            Transform button = buttons.FirstOrDefault(b => b.name == "l" + (level - 1));
            if (button == null) {
                Debug.LogError("[MapHouseTool] No original button l" + (level - 1) + " for level " + level);
                return;
            }
            var house = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            house.name = "Level" + level.ToString("00");
            house.transform.SetParent(last.parent, false);
            house.transform.localRotation = last.localRotation;
            house.transform.localScale = last.localScale;
            // Stand the house where the original button stood along the path, at the same depth as
            // the existing houses, with its base at the button's base.
            house.transform.position = new Vector3(last.position.x, button.position.y, button.position.z);
            Vector3 offset = Bottom(button) - Bottom(house.transform);
            house.transform.position += new Vector3(0f, offset.y, 0f);
            house.transform.SetSiblingIndex(last.GetSiblingIndex() + 1);
            last = house.transform;
            Debug.Log("[MapHouseTool] Added " + house.name + " at " + V(house.transform.position) + " (button " + button.name + " at " + V(button.position) + ")");
        }

        foreach (Transform b in buttons) {
            b.gameObject.SetActive(false);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[MapHouseTool] Hid " + buttons.Length + " original buttons and saved " + MapScene);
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
