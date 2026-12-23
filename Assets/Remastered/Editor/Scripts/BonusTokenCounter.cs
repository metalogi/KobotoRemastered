using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Keeps each level's bonusTokenCount in GameData (shown on the map's level cards) the same as the
// number of tokens in its scene: updated whenever a level scene is saved.
//
// Koboto > Levels > Count Bonus Tokens recounts every level.
// Batch: -executeMethod BonusTokenCounter.CountAll
[InitializeOnLoad]
public static class BonusTokenCounter {

    const string ScenesDir = "Assets/Remastered/Scenes/";

    static BonusTokenCounter() {
        EditorSceneManager.sceneSaved += Record;
    }

    [MenuItem("Koboto/Levels/Count Bonus Tokens")]
    public static void CountAll() {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var gameData = Resources.Load<GameData>("GameData/GameData");
        foreach (var level in gameData.worldData.SelectMany(w => w.levelData).ToList()) {
            string path = ScenesDir + level.scenePath + ".unity";
            if (System.IO.File.Exists(path)) Record(EditorSceneManager.OpenScene(path));
        }
    }

    // Counts them as LevelObjectBonusToken numbers them: every one in the scene.
    public static int Count(Scene scene) {
        return scene.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<LevelObjectBonusToken>(true).Length);
    }

    static void Record(Scene scene) {
        if (!scene.path.StartsWith(ScenesDir)) return;
        var gameData = Resources.Load<GameData>("GameData/GameData");
        if (gameData == null) return;
        var level = gameData.worldData.SelectMany(w => w.levelData).FirstOrDefault(l => ScenesDir + l.scenePath + ".unity" == scene.path);
        if (level == null) return;
        int count = Count(scene);
        if (level.bonusTokenCount == count) return;
        level.bonusTokenCount = count;
        EditorUtility.SetDirty(gameData);
        AssetDatabase.SaveAssetIfDirty(gameData);
        Debug.Log("[BonusTokenCounter] " + level.scenePath + " has " + count + " bonus tokens");
    }
}
