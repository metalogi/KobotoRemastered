using System;
using System.IO;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class ProgressManager : MonoBehaviour {

    public static ProgressManager instance;
    static string saveDirectory;
    static string savePath;

    public static int worldCount {
        get { return instance.gameProgress.Count; }
    }
    public static int[] levelCounts;
    public static int bonusTokensPerLevel = 3;

    public static GameData gameData;



    // current level
    int currentWorldIndex;
    int currentLevelIndex;

    List<List<LevelProgress>> gameProgress;
    List<WorldData> liveWorlds;

    #region saveFileContents
    [SerializeField]
    bool[] worldsUnlocked;
    [SerializeField]
    SavedLevelDictionary savedLevelsData;

    [SerializeField]
    SerializableDictionaryOfStringAndInt playerStats;

    [SerializeField]
    bool gameBeaten;

    #endregion

    // A world unlocked by the level just finished, not yet shown opening on the world select
    // screen (0: none). Not saved: the unlock plays once, straight after the level.
    int pendingWorldUnlock;


    // For development: every live level can be played, as if nothing had been done yet, and the save is
    // neither used nor changed. Remembered, but only the editor and development builds have it.
    const string allLevelsKey = "AllLevelsPlayable";

    public static bool AllLevelsPlayable {
        get { return SettingsScreen.DevelopmentOptions && PlayerPrefs.GetInt(allLevelsKey, 0) != 0; }
        set {
            PlayerPrefs.SetInt(allLevelsKey, value ? 1 : 0);
            if (value && instance != null) instance.unrecorded = true;
        }
    }

    // The current level was opened with every level playable, so it records nothing, even if that is
    // switched off before it is finished. Lasts until a level is chosen from a menu.
    bool unrecorded;

    // On the way to a world's map: once AllLevelsPlayable has been switched off, goes back to where the
    // save has got to. Returns true if the save has not opened that world, so its map cannot be shown.
    public bool LeaveUnrecordedLevel(int worldNumber) {
        if (!unrecorded || AllLevelsPlayable) return false;
        if (IsWorldUnlocked(worldNumber)) {
            SetCurrentLevelToLastUnlockedInWorld(worldNumber);
            return false;
        }
        SetCurrentLevelToLastUnlocked();
        return true;
    }

    public static void Init(bool forceNewGame) {
        if (instance != null) {
            return;
        }
            
        GameObject host = new GameObject("ProgressManager");
        instance = host.AddComponent<ProgressManager>();

       
#if UNITY_WEBGL && !UNITY_EDITOR
        // persistentDataPath depends on the page's address, which can change with each upload on
        // hosts like itch.io and would lose the save. /idbfs is the browser storage it lives in;
        // the page template (WebGLTemplates/Koboto) has every write there kept.
        saveDirectory = "/idbfs/KobotoSave";
#else
        saveDirectory = Path.Combine(Application.persistentDataPath, "Koboto");
#endif
        savePath = Path.Combine(saveDirectory, "kSave_v1_0.json");

        if (!instance.ProcessGameData())
        {
            Debug.LogAssertion("Failed to read static game data");
            return;
        }
       

        if (forceNewGame || !instance.InitFromSaveFile()) {
            instance.InitAsNewPlayer();
        }
        instance.SetCurrentLevelToLastUnlocked();
    }

    bool ProcessGameData()
    {
        string path = "GameData/GameData";
        gameData = Resources.Load<GameData>(path);

        if (gameData == null)
        {
            return false;
        }

        gameProgress = new List<List<LevelProgress>>();
        liveWorlds = new List<WorldData>();

        foreach(var world in gameData.worldData)
        {
            if (!world.live) continue;

            var worldProgress = new List<LevelProgress>();
            gameProgress.Add(worldProgress);
            liveWorlds.Add(world);

            foreach (var level in world.levelData)
            {
                if (!level.live) continue;

                var levelProgress = new LevelProgress();
                levelProgress.levelUID = level.levelUID;
                levelProgress.scenePath = level.scenePath;
                levelProgress.bonusTokens = new bool[3];
                levelProgress.bonusTokenCount = level.bonusTokenCount;

                worldProgress.Add(levelProgress);
               // savedLevelsProgress.Add(levelProgress);
            }

        }

        levelCounts = new int[gameProgress.Count];
        for (int i=0; i< gameProgress.Count; i++)
        {
            levelCounts[i] = gameProgress[i].Count;
        }

        return true;
    }


    public static int CurrentWorldNumber {
        get { return instance == null? 1 : instance.currentWorldIndex + 1;}
       
    }

    public static int CurrentLevelNumber {
        get { return instance == null? 1 : instance.currentLevelIndex + 1;}
      
    }

    public bool IsLevelUnlocked(int worldNumber, int levelNumber) {
        int levelIndex = levelNumber - 1;
        int worldIndex = worldNumber - 1;
        if (WorldExists(worldIndex, levelIndex))
        {
            return AllLevelsPlayable || gameProgress[worldIndex][levelIndex].unlocked;
        }

        return false;
    }

    public void MarkCurrentLevelComplete() {
        if (unrecorded) return;

        LevelProgress levelProgress = gameProgress[currentWorldIndex][currentLevelIndex];
        levelProgress.passed = true;
        WriteToSaveData(levelProgress.levelUID, (s) => s.passed = true);
       


        // unlock next level
        if (currentLevelIndex == levelCounts[currentWorldIndex] -1) { // final level in world, unlock next world
            if (currentWorldIndex == worldCount - 1) {
                gameBeaten = true;
            } else {
                if (!worldsUnlocked[currentWorldIndex + 1]) {
                    pendingWorldUnlock = currentWorldIndex + 2;
                }
                worldsUnlocked[currentWorldIndex + 1] = true;
                LevelProgress firstLevelNextWorldProgress = gameProgress[currentWorldIndex + 1][0];

                firstLevelNextWorldProgress.unlocked = true;

                WriteToSaveData(firstLevelNextWorldProgress.levelUID, (s) => s.unlocked = true);
            }
        } else {
            LevelProgress nextLevelProgress = gameProgress[currentWorldIndex][currentLevelIndex + 1];
            nextLevelProgress.unlocked = true;
            WriteToSaveData(nextLevelProgress.levelUID, (s) => s.unlocked = true);
        }
        SaveToFile();

    }

    public bool GetBonusTokenCollected(int worldNumber, int levelNumber, int index)
    {
        if (unrecorded) return false;
        int levelIndex = levelNumber - 1;
        int worldIndex = worldNumber - 1;
        if (WorldExists(worldIndex, levelIndex))
        {
            var levelProgress = gameProgress[worldIndex][levelIndex];
            return index >= 0 && index < levelProgress.bonusTokens.Length && levelProgress.bonusTokens[index];
        }
        return false;
    }

    public void CollectBonusToken(int worldNumber, int levelNumber, int index)
    {
        if (unrecorded) return;
        int levelIndex = levelNumber - 1;
        int worldIndex = worldNumber - 1;
        if (WorldExists(worldIndex, levelIndex))
        {
            var levelProgress = gameProgress[worldIndex][levelIndex];
            levelProgress.bonusTokens = BonusTokenArray.Grow(levelProgress.bonusTokens, index + 1);
            levelProgress.bonusTokens[index] = true;

            WriteToSaveData(levelProgress.levelUID, (s) => {
                s.bonusTokens = BonusTokenArray.Grow(s.bonusTokens, index + 1);
                s.bonusTokens[index] = true;
            });
            SaveToFile();
        }
    }

    void WriteToSaveData(string uid, Action<LevelSaveData> saveAction)
    {
        LevelSaveData saveData = null;
        if (!savedLevelsData.TryGetValue(uid, out saveData))
        {
            saveData = new LevelSaveData();
            savedLevelsData.Add(uid, saveData);
        }
        saveAction(saveData);
    }

  

    // Moves to the next live level. Returns false at the end of the last world (nothing to advance to).
    public bool AdvanceToNextLevel() {
        if (currentLevelIndex >= levelCounts[currentWorldIndex]-1) {
            if (currentWorldIndex < worldCount - 1) {
                currentWorldIndex = currentWorldIndex + 1;
                currentLevelIndex = 0;
                return true;
            }
            return false;
        }
        currentLevelIndex++;
        return true;
    }

    public bool GameBeaten {
        get { return gameBeaten; }
    }

    // For the world select screen. World numbers count live worlds, as everywhere else; a world
    // that is not live yet (no levels converted) is always locked.
    public bool IsWorldUnlocked(int worldNumber) {
        int i = worldNumber - 1;
        return i >= 0 && i < gameProgress.Count && worldsUnlocked != null && i < worldsUnlocked.Length && (AllLevelsPlayable || worldsUnlocked[i]);
    }

    // Returns the world that has just been unlocked and forgets it, so its unlock shows once.
    public int TakePendingWorldUnlock() {
        int world = pendingWorldUnlock;
        pendingWorldUnlock = 0;
        return world;
    }

    // Any world's GameData entry by number, live or not; null if there is none. Loads GameData if
    // nothing has yet (a level opened on its own in the editor).
    public static WorldData GetWorldData(int worldNumber) {
        if (gameData == null) {
            gameData = Resources.Load<GameData>("GameData/GameData");
        }
        if (gameData == null || worldNumber < 1 || worldNumber > gameData.worldData.Count) {
            return null;
        }
        return gameData.worldData[worldNumber - 1];
    }

    // Makes a scene's cameras clear to the world's background colour (GameData), where it has one.
    public static void ApplyWorldBackground(int worldNumber, UnityEngine.SceneManagement.Scene scene) {
        WorldData world = GetWorldData(worldNumber);
        if (world == null || world.levelBackground.a <= 0f) {
            return;
        }
        Color background = world.levelBackground;
        background.a = 1f;
        foreach (GameObject root in scene.GetRootGameObjects()) {
            foreach (Camera cam in root.GetComponentsInChildren<Camera>(true)) {
                cam.backgroundColor = background;
            }
        }
    }

    // Display name of any world in GameData by position, live or not (the world select screen
    // shows worlds whose levels are not converted yet).
    public static string GetAnyWorldName(int worldNumber) {
        if (gameData != null && worldNumber >= 1 && worldNumber <= gameData.worldData.Count) {
            var world = gameData.worldData[worldNumber - 1];
            return string.IsNullOrEmpty(world.displayName) ? world.worldUID : world.displayName;
        }
        return "World " + worldNumber;
    }


    // Debug: unlock every live level and world (does not mark anything passed).
    public void UnlockAll() {
        for (int w = 0; w < gameProgress.Count; w++) {
            worldsUnlocked[w] = true;
            foreach (var level in gameProgress[w]) {
                level.unlocked = true;
                WriteToSaveData(level.levelUID, (s) => s.unlocked = true);
            }
        }
        SaveToFile();
    }

    // Debug: forget every passed level, unlocked level and world, and collected bonus token, and
    // save, leaving the same state as a new player (only level 1 of world 1 unlocked).
    public void ClearProgress() {
        foreach (var world in gameProgress) {
            foreach (var level in world) {
                level.unlocked = false;
                level.passed = false;
                level.bonusTokens = new bool[bonusTokensPerLevel];
            }
        }
        gameBeaten = false;
        pendingWorldUnlock = 0;
        InitAsNewPlayer();

        SetCurrentLevelToLastUnlocked();
    }

    public LevelProgress GetLevelProgress(int worldNumber, int levelNumber) {

        if (WorldExists(worldNumber - 1, levelNumber - 1)) {
            LevelProgress progress = gameProgress[worldNumber - 1][levelNumber - 1];
            if (AllLevelsPlayable) return new LevelProgress { unlocked = true, bonusTokenCount = progress.bonusTokenCount };
            return progress;
        }
        return null;
    }

    public string GetWorldName(int worldNumber) {
        if (worldNumber >= 1 && worldNumber <= liveWorlds.Count) {
            var world = liveWorlds[worldNumber - 1];
            return string.IsNullOrEmpty(world.displayName) ? world.worldUID : world.displayName;
        }
        return "World " + worldNumber;
    }

    public string GetScenePath(int worldNumber, int levelNumber)
    {
        int worldIndex = worldNumber - 1;
        int levelIndex = levelNumber - 1;

        if (WorldExists(worldIndex, levelIndex))
        {
            return gameProgress[worldIndex][levelIndex].scenePath;
        }

        return null;
    }

    // World and level numbers count live entries only (non-live worlds and levels are skipped),
    // so check against gameProgress, which is built from the live entries.
    bool WorldExists(int worldIndex, int levelIndex)
    {
        return worldIndex >= 0 && worldIndex < gameProgress.Count
            && levelIndex >= 0 && levelIndex < gameProgress[worldIndex].Count;
    }

    public void SetCurrentLevel(int worldNumber, int levelNumber) {
        currentWorldIndex = worldNumber - 1;
        currentLevelIndex = levelNumber - 1;
        unrecorded = AllLevelsPlayable;
    }

    public void SetCurrentLevelToLastUnlockedInWorld(int worldNumber) {
        currentWorldIndex = worldNumber - 1;
        currentLevelIndex = 0;
        unrecorded = AllLevelsPlayable;
        if (unrecorded) return;

        for (int i=0; i<levelCounts[currentWorldIndex]; i++) {
            LevelProgress nextLevelProgress = gameProgress[currentWorldIndex][i];
            if (!nextLevelProgress.passed) {
                currentLevelIndex = i;
                break;
            }
        }

    }

    public void SetCurrentLevelToLastUnlocked() {
        currentWorldIndex = 0;
        currentLevelIndex = 0;
        unrecorded = AllLevelsPlayable;
        if (unrecorded) return;

        while (currentWorldIndex < (worldCount -1) && currentWorldIndex + 1 < worldsUnlocked.Length && worldsUnlocked[currentWorldIndex + 1]) {
            currentWorldIndex++;
        }

        for (int i=0; i<levelCounts[currentWorldIndex]; i++) {
            LevelProgress nextLevelProgress = gameProgress[currentWorldIndex][i];
            if (!nextLevelProgress.passed) {
                currentLevelIndex = i;
                break;
            }
        }

    }

    void InitAsNewPlayer() {

        savedLevelsData = new SavedLevelDictionary();
        worldsUnlocked = new bool[worldCount];

        playerStats = new SerializableDictionaryOfStringAndInt();
        playerStats.Add("TestStat", 1);

        currentWorldIndex = 0;
        currentLevelIndex = 0;

        worldsUnlocked[0] = true;
        gameProgress[0][0].unlocked = true;
        WriteToSaveData(gameProgress[0][0].levelUID, (s) => s.unlocked = true);

        if (!AllLevelsPlayable) SaveToFile();
    }

    bool InitFromSaveFile() {
        if (File.Exists(savePath)) {
            Debug.Log ("Loading save from : " + savePath);
            string jsonStr = File.ReadAllText(savePath);

            Debug.Log("Reading save file: " + jsonStr);
            JsonUtility.FromJsonOverwrite(jsonStr, this);

            if (savedLevelsData == null) savedLevelsData = new SavedLevelDictionary();
            if (playerStats == null) playerStats = new SerializableDictionaryOfStringAndInt();
            if (worldsUnlocked == null || worldsUnlocked.Length < worldCount) {
                var grown = new bool[worldCount];
                if (worldsUnlocked != null) worldsUnlocked.CopyTo(grown, 0);
                worldsUnlocked = grown;
            }
            worldsUnlocked[0] = true;

            foreach (var kvp in savedLevelsData)
            {
                string id = kvp.Key;
                LevelSaveData saveData = kvp.Value;
                
                var levelProgress = FindLevelProgress(id);
                if (levelProgress != null)
                {
                    levelProgress.LoadFromSave(saveData);
                }
            }

            UnlockLevelsAfterPassedOnes();
            return true;
                
        }
        return false;
        
    }

    // A save made before a level went live (added after the last level, or switched on between two
    // others) has it locked even though the level before it is passed. Unlock it, as finishing the
    // level before would have. The same goes for a world that went live after the player passed the
    // last level of the world before it. Likewise the game is no longer beaten once the last live
    // level is one the player has not passed. Saved only with the next save.
    void UnlockLevelsAfterPassedOnes() {
        for (int w = 0; w < gameProgress.Count; w++) {
            var world = gameProgress[w];
            for (int i = 1; i < world.Count; i++) {
                if (world[i - 1].passed && !world[i].unlocked) {
                    world[i].unlocked = true;
                    WriteToSaveData(world[i].levelUID, (s) => s.unlocked = true);
                }
            }
            if (w + 1 < gameProgress.Count && world.Count > 0 && world[world.Count - 1].passed
                && gameProgress[w + 1].Count > 0) {
                worldsUnlocked[w + 1] = true;
                var first = gameProgress[w + 1][0];
                if (!first.unlocked) {
                    first.unlocked = true;
                    WriteToSaveData(first.levelUID, (s) => s.unlocked = true);
                }
            }
        }
        var lastWorld = gameProgress[gameProgress.Count - 1];
        if (gameBeaten && !lastWorld[lastWorld.Count - 1].passed) {
            gameBeaten = false;
        }
    }

    LevelProgress FindLevelProgress(string levelUID)
    {
        foreach (var world in gameProgress)
        {
            foreach (var level in world)
            {
                if (level.levelUID == levelUID)
                {
                    return level;
                }
            }
        }
        
        return null;
    }

    void SaveToFile() {
        
        string jsonStr = JsonUtility.ToJson(this);

        if (!Directory.Exists(saveDirectory)) {
            Directory.CreateDirectory(saveDirectory);
        }

        if (!File.Exists(savePath)) {
            File.Create(savePath).Dispose();
        }
        File.WriteAllText(savePath, jsonStr);
        Debug.Log("Writing save file: " + jsonStr);
        Debug.Log("Wrote save file to " + savePath);
    }

}

public class LevelProgress {
    public string levelUID;
    public string scenePath;
    public bool unlocked;
    public bool passed;
    public bool[] bonusTokens = new bool[3];
    public int bonusTokenCount; // how many the level has; bonusTokens can be longer

    public void LoadFromSave(LevelSaveData from)
    {
        unlocked = from.unlocked;
        passed = from.passed;

        if (from.bonusTokens != null)
        {
            bonusTokens = BonusTokenArray.Grow(bonusTokens, from.bonusTokens.Length);
            for (int i = 0; i < from.bonusTokens.Length; i++)
            {
                bonusTokens[i] = from.bonusTokens[i];
            }
        }
    }
}

// Levels have different numbers of bonus tokens, so the per-level arrays grow to fit the highest
// index used. They start at three entries, which existing save files already have.
public static class BonusTokenArray
{
    public static bool[] Grow(bool[] tokens, int length)
    {
        if (tokens == null)
        {
            return new bool[Mathf.Max(length, 3)];
        }
        if (tokens.Length >= length)
        {
            return tokens;
        }
        var grown = new bool[length];
        tokens.CopyTo(grown, 0);
        return grown;
    }
}

[System.Serializable]
public class LevelSaveData
{
    public bool unlocked;
    public bool passed;
    public bool[] bonusTokens = new bool[3];
}
