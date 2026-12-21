using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Builds a world's map scene from the original game's map for that world, the way World1_Map was
// made from the original menu.unity: the original scene with its scenery and (hidden) level
// buttons, plus the remastered map controller (WorldMap, its cameras and canvases) and the event
// system copied from World1_Map, and a house for each live level at its original button.
// The original scene is never modified. Rebuilding overwrites the map scene in place, so it keeps
// its GUID and its place in the build list.
//
// Koboto > Map > Build World 2 map, Build World 3 map
// Batch: -executeMethod WorldMapSetupTool.BuildWorld2Map (or BuildWorld3Map)
public static class WorldMapSetupTool {

    const string World1Map = "Assets/Remastered/Scenes/World1_Map.unity";

    [MenuItem("Koboto/Map/Build World 2 map")]
    public static void BuildWorld2Map() {
        Build(2, "Assets/Original/Scenes/menuSnow.unity");
    }

    // World 3's map, from the original menuMachine, then finished as World 2's was by hand: its
    // slopes built, its houses made nut huts and rested on the path.
    [MenuItem("Koboto/Map/Build World 3 map")]
    public static void BuildWorld3Map() {
        if (!Build(3, "Assets/Original/Scenes/menuMachine.unity")) return;
        MapHouseTool.BuildConnectors(3);
        MapHouseTool.MakeLocalHouses(3);
    }

    static bool Build(int world, string originalScene) {
        string mapPath = MapHouseTool.MapScene(world);
        if (System.IO.File.Exists(mapPath)) {
            System.IO.File.Copy(originalScene, mapPath, true);
            AssetDatabase.ImportAsset(mapPath, ImportAssetOptions.ForceUpdate);
        } else if (!AssetDatabase.CopyAsset(originalScene, mapPath)) {
            Debug.LogError("[WorldMapSetupTool] Could not copy " + originalScene + " to " + mapPath);
            return false;
        }

        Scene map = EditorSceneManager.OpenScene(mapPath, OpenSceneMode.Single);
        Scene w1 = EditorSceneManager.OpenScene(World1Map, OpenSceneMode.Additive);

        // The original front-end camera (MenuHud, MenuCamera) does nothing in the remaster; World 1's
        // map has it switched off too. The map controller brings its own cameras.
        foreach (var root in map.GetRootGameObjects()) {
            if (root.name == "Main Camera") root.SetActive(false);
        }

        GameObject controller = CopyRoot(w1, "Controller", map);
        CopyRoot(w1, "EventSystem", map);

        // Keep one of World 1's houses as the template for depth, rotation and scale, then drop them.
        LevelSelector[] copied = controller.GetComponentsInChildren<LevelSelector>(true);
        Transform template = copied[0].transform;
        template.name = "_template";
        foreach (var house in copied.Skip(1)) Object.DestroyImmediate(house.gameObject);

        bool ok = MapHouseTool.AddHousesInScene(world, map, template);
        Object.DestroyImmediate(template.gameObject);
        if (!ok) {
            EditorSceneManager.CloseScene(w1, true);
            return false;
        }

        // Start the map camera where World 1's starts relative to its first house (WorldMap then
        // moves it on to the current level's house).
        Transform w1First = MapHouseTool.Houses(w1)[0].transform;
        Transform first = MapHouseTool.Houses(map)[0].transform;
        Vector3 shift = first.position - w1First.position;
        shift.x = 0f;
        foreach (var cam in controller.GetComponentsInChildren<Camera>(true)) {
            cam.transform.position += shift;
        }

        EditorSceneManager.CloseScene(w1, true);
        EditorSceneManager.MarkSceneDirty(map);
        EditorSceneManager.SaveScene(map);
        AddToBuildSettings(mapPath, MapHouseTool.MapScene(world - 1));
        Debug.Log("[WorldMapSetupTool] Built " + mapPath + ": houses " + string.Join(", ", MapHouseTool.Houses(map).Select(h => h.name))
                  + "; cameras moved by " + shift);
        return true;
    }

    static GameObject CopyRoot(Scene from, string name, Scene to) {
        GameObject source = from.GetRootGameObjects().First(r => r.name == name);
        GameObject copy = Object.Instantiate(source);
        copy.name = name;
        SceneManager.MoveGameObjectToScene(copy, to);
        return copy;
    }

    // Puts the map in the build list after the previous world's map (once).
    static void AddToBuildSettings(string path, string after) {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == path)) return;
        int i = scenes.FindIndex(s => s.path == after);
        scenes.Insert(i >= 0 ? i + 1 : scenes.Count, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
    }
}
