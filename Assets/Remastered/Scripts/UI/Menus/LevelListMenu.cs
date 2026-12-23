using System.Collections.Generic;
using UnityEngine;

// A plain list of every live level, grouped by world, shown over the world map.
// Open it with the "Levels" button on the map or the L key; Escape closes it. Release web builds have
// neither: there it only shows the message for finishing the game.
// Development builds and the editor also get debug buttons: play locked levels, unlock all,
// clear progress (asks to confirm) and the tool test level.

public class LevelListMenu : MonoBehaviour {

    static bool gameCompletePending;
    static LevelListMenu instance;
    static int escapeFrame = -1;

    // True while the list is open, or if Escape closed it this frame (so the map's own Escape
    // handling does not also act on the same key press).
    public static bool IsOpenOrJustClosed {
        get { return (instance != null && instance.visible) || escapeFrame == Time.frameCount; }
    }

    void Awake() {
        instance = this;
    }


    bool visible;
    bool showGameComplete;
    bool unlockAllView;
    bool confirmClear;
    Vector2 scroll;


    // Called when the player finishes the last level of the last world.
    public static void ShowGameComplete() {
        gameCompletePending = true;
    }

    bool OnMap {
        get {
            return GameManager.Instance != null
                && GameManager.Instance.currentState == EGameState.Unloaded
                && ProgressManager.instance != null
                && AppController.Instance != null && !AppController.Instance.OnWorldSelect;

        }
    }

    bool DebugAvailable {
        get { return Application.isEditor || Debug.isDebugBuild; }
    }

    static bool CanBrowse {
        get { return Application.platform != RuntimePlatform.WebGLPlayer || Debug.isDebugBuild; }
    }

    void Update() {
        if (!OnMap) {
            visible = false;
            return;
        }
        if (gameCompletePending) {
            gameCompletePending = false;
            showGameComplete = true;
            visible = true;
        }
        if (CanBrowse && !SettingsScreen.IsOpen && Input.GetKeyDown(KeyCode.L)) {
            visible = !visible;
        }
        if (visible && Input.GetKeyDown(KeyCode.Escape)) {
            visible = false;
            escapeFrame = Time.frameCount;
        }

    }

    void OnGUI() {
        if (!OnMap || SettingsScreen.IsOpen) {
            return;
        }
        GUIScale.Apply();
        float w = GUIScale.Width;
        float h = GUIScale.Height;

        if (!visible) {
            confirmClear = false;
            if (CanBrowse && GUI.Button(new Rect(w - 130, 10, 120, 36), "Levels (L)")) {
                visible = true;
                Sfx.Click();
            }
            return;
        }


        float panelW = Mathf.Min(520f, w - 40f);
        float panelH = h - 40f;
        GUILayout.BeginArea(new Rect((w - panelW) / 2f, 20f, panelW, panelH), GUIScale.Box);

        GUILayout.BeginHorizontal();
        GUILayout.Label("Levels");
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Close", GUILayout.Width(80))) {
            visible = false;
            showGameComplete = false;
            Sfx.Click();
        }
        GUILayout.EndHorizontal();

        if (showGameComplete) {
            GUILayout.Label("You have finished every level. Congratulations!");
        }

        if (DebugAvailable) {
            GUILayout.BeginHorizontal();
            unlockAllView = GUILayout.Toggle(unlockAllView, " Play locked levels (debug)");
            if (!ProgressManager.AllLevelsPlayable && GUILayout.Button("Unlock all in save", GUILayout.Width(150))) {
                ProgressManager.instance.UnlockAll();
                AppController.Instance.LoadWorldMap(ProgressManager.CurrentWorldNumber);
            }
            if (GUILayout.Button("Tool test level", GUILayout.Width(130))) {
                visible = false;
                AppController.Instance.PlayToolTestLevel();
            }
            GUILayout.EndHorizontal();

            // Not while the save is being left alone.
            GUI.enabled = !ProgressManager.AllLevelsPlayable;
            GUILayout.BeginHorizontal();
            if (!confirmClear) {
                if (GUILayout.Button("Clear progress", GUILayout.Width(150))) {
                    confirmClear = true;
                }
            } else {
                GUILayout.Label("Forget every passed level and collected token?");
                if (GUILayout.Button("Yes, clear", GUILayout.Width(100))) {
                    confirmClear = false;
                    unlockAllView = false;
                    ProgressManager.instance.ClearProgress();
                    AppController.Instance.LoadWorldMap(ProgressManager.CurrentWorldNumber);
                }
                if (GUILayout.Button("Cancel", GUILayout.Width(80))) {
                    confirmClear = false;
                }
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUI.enabled = true;
        }


        scroll = GUILayout.BeginScrollView(scroll);
        for (int world = 1; world <= ProgressManager.worldCount; world++) {
            GUILayout.Space(6);
            GUILayout.Label("World " + world + ": " + ProgressManager.instance.GetWorldName(world));

            int levels = ProgressManager.levelCounts[world - 1];
            const int perRow = 5;
            for (int row = 0; row < levels; row += perRow) {
                GUILayout.BeginHorizontal();
                for (int level = row + 1; level <= Mathf.Min(row + perRow, levels); level++) {
                    LevelButton(world, level);
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
        }
        if (DebugAvailable) {
            ConvertedLevelButtons();
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    void LevelButton(int world, int level) {
        LevelProgress progress = ProgressManager.instance.GetLevelProgress(world, level);
        bool unlocked = progress != null && progress.unlocked;
        bool playable = unlocked || unlockAllView;

        string label = world + "-" + level;
        if (progress != null && progress.passed) {
            label += " ✓";
        }
        int tokens = CountTokens(progress);
        if (tokens > 0) {
            label += "\n" + new string('*', tokens);
        } else if (!unlocked) {
            label += "\nlocked";
        }

        bool wasEnabled = GUI.enabled;
        GUI.enabled = playable;
        if (GUILayout.Button(label, GUILayout.Width(88), GUILayout.Height(44))) {
            visible = false;
            showGameComplete = false;
            Sfx.Click();
            AppController.Instance.PlayLevel(world, level);
        }
        GUI.enabled = wasEnabled;
    }

    // Debug: levels made by the level converter (Stage 4) that are in the build but not yet in
    // GameData. They play like the tool test level, recording nothing. Docs/10-level-conversion.md
    // says which are complete and which still need mechanics.
    List<string> convertedScenes;

    void ConvertedLevelButtons() {
        if (convertedScenes == null) {
            var live = new HashSet<string>();
            for (int world = 1; world <= ProgressManager.worldCount; world++) {
                for (int level = 1; level <= ProgressManager.levelCounts[world - 1]; level++) {
                    live.Add(ProgressManager.instance.GetScenePath(world, level));
                }
            }
            convertedScenes = new List<string>();
            for (int world = 1; world <= 3; world++) {
                for (int slot = 1; slot <= 20; slot++) {
                    string path = "World" + world + "/Level" + slot.ToString("00");
                    if (!live.Contains(path) && Application.CanStreamedLevelBeLoaded("Remastered/Scenes/" + path)) {
                        convertedScenes.Add(path);
                    }
                }
            }
        }
        if (convertedScenes.Count == 0) {
            return;
        }
        GUILayout.Space(10);
        GUILayout.Label("Converted levels, not in the game yet (debug; see doc 10)");
        const int perRow = 5;
        for (int i = 0; i < convertedScenes.Count; i += perRow) {
            GUILayout.BeginHorizontal();
            for (int j = i; j < Mathf.Min(i + perRow, convertedScenes.Count); j++) {
                string path = convertedScenes[j];
                string label = path.Replace("World", "W").Replace("/Level", "-");
                if (GUILayout.Button(label, GUILayout.Width(88), GUILayout.Height(32))) {
                    visible = false;
                    AppController.Instance.PlayTestScene(path);
                }
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }
    }

    static int CountTokens(LevelProgress progress) {
        int n = 0;
        if (progress != null && progress.bonusTokens != null) {
            foreach (bool t in progress.bonusTokens) {
                if (t) n++;
            }
        }
        return n;
    }
}
