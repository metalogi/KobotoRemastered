using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class AppController : MonoBehaviour {

    static AppController instance;


    public static AppController Instance {
        get {
            return instance;
        }
    }
	
	void Awake() {
        instance = this;
        ProgressManager.Init(forceNewGame);
	}

    public Animator splashScreenAnimator;
    public bool forceNewGame = false;
    const string sceneRoot = "Remastered/Scenes/";

    Scene currentLevelScene;
    string currentLevelScenePath;

    bool inTransition;

    // True while one scene is being swapped for another.
    public bool InTransition {
        get { return inTransition; }
    }

    Scene currentMapScene;

    public const string WorldSelectScenePath = sceneRoot + "WorldSelect";

    // True while the world select screen is loaded (or loading).
    public bool OnWorldSelect { get; private set; }


    void Start(){
        if (GetComponent<LevelListMenu>() == null) gameObject.AddComponent<LevelListMenu>();
        if (GetComponent<PhysicsDebugPanel>() == null) gameObject.AddComponent<PhysicsDebugPanel>();
        if (GetComponent<SettingsScreen>() == null) gameObject.AddComponent<SettingsScreen>();

        GameEvents.AddGameStateEnteredListener(GameStateEnteredListener);

        GameEvents.AddListener<BonusTokenData>(EGameEvent.CollectedBonusToken, OnCollectedBonusToken);

        LoadWorldSelect();


        int autoWorld, autoLevel;
        if (TryGetPlayLevelArgument(out autoWorld, out autoLevel)) {
            StartCoroutine(PlayLevelWhenReady(autoWorld, autoLevel));
        } else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-play-tool-test") >= 0) {
            StartCoroutine(PlayLevelWhenReady(0, 0));
        }
    }

    // "-play-level <world> <level>" on the command line opens that level once the map has loaded
    // (for automated checks of player builds). "-play-tool-test" opens the tool test level.
    static bool TryGetPlayLevelArgument(out int world, out int level) {
        world = level = 0;
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-play-level");
        return i >= 0 && i + 2 < args.Length && int.TryParse(args[i + 1], out world) && int.TryParse(args[i + 2], out level);
    }

    IEnumerator PlayLevelWhenReady(int world, int level) {
        yield return null;
        while (inTransition) {
            yield return null;
        }
        if (world == 0) {
            Debug.Log("Command line: playing the tool test level");
            PlayToolTestLevel();
            yield break;
        }
        Debug.Log("Command line: playing world " + world + " level " + level);
        PlayLevel(world, level);
    }
        
    public const string ToolTestScenePath = sceneRoot + "Test/ToolTest";

    // True while the tool test level is loaded; it is not a real level, so winning it records nothing.
    public bool PlayingToolTestLevel { get; private set; }

    // The tool test level (Scenes/Test/ToolTest, built by Koboto > Tools in the editor).
    public void PlayToolTestLevel() {
        if (!Application.CanStreamedLevelBeLoaded(FullPath(ToolTestScenePath))) {
            Debug.LogError("The tool test level is not in the build list; run Koboto > Tools > Build Tool Test Level");
            return;
        }
        PlayTestScene(ToolTestScenePath);
    }

    // Plays a level scene that is not (yet) in GameData, such as a converted level waiting for its
    // wave (Stage 5), like the tool test level: winning or leaving it records nothing and returns
    // to the map. scenePath is relative to Assets/Remastered/Scenes, without ".unity"
    // (for example "World1/Level11").
    public void PlayTestScene(string scenePath) {
        if (!scenePath.StartsWith(sceneRoot)) scenePath = sceneRoot + scenePath;
        if (!Application.CanStreamedLevelBeLoaded(FullPath(scenePath))) {
            Debug.LogError("Scene " + scenePath + " is not in the build list");
            return;
        }
        PlayingToolTestLevel = true;
        StartCoroutine(TransitionToScene(scenePath, EGameState.Intro));
    }

    // The world select screen (Scenes/WorldSelect, the original worldSelectScreen): the splash
    // screen leads here, the map's back button returns here, and finishing a world comes back here
    // to show the next world opening.
    public void LoadWorldSelect() {
        PlayingToolTestLevel = false;
        if (!Application.CanStreamedLevelBeLoaded(FullPath(WorldSelectScenePath))) {
            Debug.LogWarning("The world select scene is not in the build; showing the world map");
            LoadWorldMap(ProgressManager.CurrentWorldNumber);
            return;
        }
        StartCoroutine(TransitionToScene(WorldSelectScenePath, EGameState.Unloaded));
    }

    // The settings screen's switch that opens every level: shows the menu again with the right locks.
    // In a level nothing changes until the player leaves it.
    public void PlayableLevelsChanged() {
        if (GameManager.Instance.currentState != EGameState.Unloaded) return;
        if (OnWorldSelect) {
            ProgressManager.instance.SetCurrentLevelToLastUnlocked();
            LoadWorldSelect();
        } else {
            LoadWorldMap(ProgressManager.CurrentWorldNumber);
        }
    }

    public void LoadWorldMap(int world) {
        PlayingToolTestLevel = false;
        if (ProgressManager.instance.LeaveUnrecordedLevel(world)) {
            LoadWorldSelect();
            return;
        }

        if (ProgressManager.CurrentWorldNumber != world) {
            // set current world, and level to last unlocked in that world
            ProgressManager.instance.SetCurrentLevelToLastUnlockedInWorld(world);
        }
        string scenePath = WorldMapScenePath(world);
        if (!Application.CanStreamedLevelBeLoaded(FullPath(scenePath))) {
            // Only World 1 has a map scene so far; use it for every world until the others are built.
            Debug.LogWarning("No map scene for world " + world + " in the build; showing the World 1 map");
            scenePath = WorldMapScenePath(1);
        }
        StartCoroutine(TransitionToScene(scenePath, EGameState.Unloaded));
    }

    string WorldMapScenePath(int world) {
        return sceneRoot + "World" + world.ToString("0") + "_Map";
    }

    // Starts a level and makes it the current one for progress tracking.
    public void PlayLevel(int world, int level) {
        ProgressManager.instance.SetCurrentLevel(world, level);
        LoadLevel(world, level);
    }

    public void LoadLevel(int world, int level) {
        PlayingToolTestLevel = false;


        string scenePath = ProgressManager.instance.GetScenePath(world, level);
        if (string.IsNullOrEmpty(scenePath))
        {
            Debug.LogError("couldn't load world " + world + " level " + level);
            return;
        }
        StartCoroutine(TransitionToScene(sceneRoot + scenePath, EGameState.Intro));
    }

    void GameStateEnteredListener(EGameState state, EGameState fromState) {
        Debug.Log("App controller detected game state change: " + state);
        if (currentLevelScene == null) {
            return;
        }
        if (PlayingToolTestLevel) {
            if (state == EGameState.LoadNextLevel || state == EGameState.ReturnToMenu) {
                LoadWorldMap(ProgressManager.CurrentWorldNumber);
            }
            return;
        }
        switch (state) {
        case EGameState.Won:
            ProgressManager.instance.MarkCurrentLevelComplete();
            break;
        case EGameState.LoadNextLevel:


            int currentWorld = ProgressManager.CurrentWorldNumber;
            if (!ProgressManager.instance.AdvanceToNextLevel()) {
                // Finished the last level of the last world.
                Debug.Log("Game complete");
                LoadWorldMap(currentWorld);
                LevelListMenu.ShowGameComplete();
            } else if (ProgressManager.CurrentWorldNumber != currentWorld) {
                // Crossed into a new world: the world select screen shows it opening.
                LoadWorldSelect();

            } else {
                LoadLevel(ProgressManager.CurrentWorldNumber, ProgressManager.CurrentLevelNumber);
            }
            break;
        case EGameState.ReturnToMenu:
            LoadWorldMap(ProgressManager.CurrentWorldNumber);
            break;
        }
    }

    void OnCollectedBonusToken(BonusTokenData tokenData)
    {
        ProgressManager.instance.CollectBonusToken(tokenData.worldNumber, tokenData.levelNumber, tokenData.index);
    }

    IEnumerator TransitionToScene(string scenePath, EGameState endState) {
        if (inTransition) {
            yield break;
        }

        inTransition = true;
        OnWorldSelect = scenePath == WorldSelectScenePath;

        yield return StartCoroutine(ShowLoadingScreen());


        if (!string.IsNullOrEmpty(currentLevelScenePath)) {
            Debug.Log("unloading scene from path " + FullPath(currentLevelScenePath));
            AsyncOperation unloader = SceneManager.UnloadSceneAsync(FullPath(currentLevelScenePath));
            while (!unloader.isDone) {
                yield return null;
            }
        }
       
        Debug.Log("Loading scene from path " + scenePath);
       

        AsyncOperation loader = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Additive);
        while (!loader.isDone) {
            yield return null;
        }

        string fullPath = FullPath(scenePath);

        currentLevelScene = SceneManager.GetSceneByPath(fullPath);
        currentLevelScenePath = scenePath;



        SceneManager.SetActiveScene(currentLevelScene);



        yield return StartCoroutine(HideLoadingScreen());

        GameManager.Instance.RequestState(endState);

        inTransition = false;


    }

    string FullPath(string shortPath) {
        return "Assets/" + shortPath + ".unity";
    }

    IEnumerator ShowLoadingScreen() {
        yield break;
    }

    IEnumerator HideLoadingScreen() {
        yield break;
    }
	
}
