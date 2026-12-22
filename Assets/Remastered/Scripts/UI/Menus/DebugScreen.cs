using UnityEngine;
using UnityEngine.UI;

// Debug screen for trying out the touch controls: which style steers, and how hard it pushes.
// Opened with the small Debug button at the top of the screen; the game stops while it is open.
// In the editor, development builds and, for now, every web build, so it can be used on a phone.
public class DebugScreen : MonoBehaviour {

    static readonly ETouchStyle[] styles = { ETouchStyle.Hold, ETouchStyle.Slider, ETouchStyle.Magnets };
    static readonly string[] styleNames = { "Hold left / right", "Thumb slider", "Magnets" };

    static DebugScreen instance;

    GameObject blocker;
    float timeScaleBefore;
    GUIStyle sliderTrack, sliderThumb;

    public static bool IsOpen {
        get { return instance != null && instance.blocker != null; }
    }

    static bool Available {
        get { return Application.isEditor || Debug.isDebugBuild || Application.platform == RuntimePlatform.WebGLPlayer; }
    }

    // Bigger than the other menus on a touchscreen, for fingers.
    static float Scale {
        get { return Mathf.Max(1f, Screen.height / (TouchControl.UsingTouch ? 400f : 720f)); }
    }

    void Awake() {
        instance = this;
    }

    void OnDisable() {
        Close();
    }

    public void Open() {
        if (blocker != null) return;
        // Dims the game and keeps presses from reaching it.
        blocker = new GameObject("DebugScreenBlocker");
        var canvas = blocker.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        blocker.AddComponent<GraphicRaycaster>();
        blocker.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);
        DontDestroyOnLoad(blocker);
        timeScaleBefore = Time.timeScale;
        Time.timeScale = 0f;
    }

    public void Close() {
        if (blocker == null) return;
        Destroy(blocker);
        blocker = null;
        Time.timeScale = timeScaleBefore;
    }

    void Update() {
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    void OnGUI() {
        if (!Available) return;
        float scale = Scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUI.depth = -10; // over the other menus
        float w = Screen.width / scale;
        float h = Screen.height / scale;

        if (!IsOpen) {
            GUI.color = new Color(1f, 1f, 1f, 0.6f);
            if (GUI.Button(new Rect((w - 80f) / 2f, 6f, 80f, 30f), "Debug")) Open();
            GUI.color = Color.white;
            return;
        }

        const float height = 330f;
        float width = Mathf.Min(480f, w - 20f);
        GUILayout.BeginArea(new Rect((w - width) / 2f, Mathf.Max(5f, (h - height) / 2f), width, height), GUIScale.Box);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Debug");
        GUILayout.FlexibleSpace();
        bool close = GUILayout.Button("Close", GUILayout.Width(100f), GUILayout.Height(40f));
        GUILayout.EndHorizontal();

        ETouchStyle style = TouchSettings.Style;
        float strength = TouchSettings.Strength;

        GUILayout.Label("Touch controls");
        int chosen = GUILayout.SelectionGrid(System.Array.IndexOf(styles, style), styleNames, styles.Length, GUILayout.Height(50f));
        ETouchStyle newStyle = chosen >= 0 ? styles[chosen] : style;
        GUILayout.Label(Note(newStyle));

        GUILayout.Space(8f);
        GUILayout.Label("Input strength: " + strength.ToString("0.00") + "   (arrow keys: 0.50, with Shift: 1.00)");
        if (sliderTrack == null) {
            sliderTrack = new GUIStyle(GUI.skin.box) { fixedHeight = 40f, stretchWidth = true, padding = new RectOffset(2, 2, 2, 2) };
            sliderThumb = new GUIStyle(GUI.skin.button) { fixedHeight = 36f, fixedWidth = 50f, margin = new RectOffset() };
        }
        bool wasEnabled = GUI.enabled;
        GUI.enabled = newStyle != ETouchStyle.Tilt;
        float newStrength = GUILayout.HorizontalSlider(strength, 0f, 1f, sliderTrack, sliderThumb, GUILayout.Height(40f));
        newStrength = Mathf.Round(newStrength * 20f) / 20f;
        GUI.enabled = wasEnabled;

        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Reset to defaults", GUILayout.Height(40f))) {
            newStyle = TouchSettings.DefaultStyle;
            newStrength = TouchSettings.DefaultStrength;
        }
        GUILayout.EndArea();

        if (newStyle != style || !Mathf.Approximately(newStrength, strength)) {
            TouchSettings.Set(newStyle, newStrength);
        }
        if (close) Close();
    }

    static string Note(ETouchStyle style) {
        switch (style) {
        case ETouchStyle.Hold:
            return "Hold either half of the screen to push that way.";
        case ETouchStyle.Magnets:
            return "Hold either half of the screen to pull that way.";
        case ETouchStyle.Slider:
            return "Drag the slider at the bottom left; the strength is its maximum.";
        default:
            return "Tilt the device. The strength does not apply.";
        }
    }
}
