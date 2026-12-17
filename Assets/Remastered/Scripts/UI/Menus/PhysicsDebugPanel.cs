using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Development-only panel for tuning gravity live (decision D9).
// F2 shows or hides it. While playing, [ and ] change gravity by 0.25 without opening it.
// Changes last for the play session; in the editor, "Save as default" writes the value to
// Resources/Settings/PhysicsSettings.asset.
public class PhysicsDebugPanel : MonoBehaviour {

    const float step = 0.25f;
    const float minGravity = -25f;
    const float maxGravity = -2f;

    bool visible;
    float flashUntil;

    bool Available {
        get { return Application.isEditor || Debug.isDebugBuild; }
    }

    void Update() {
        if (!Available) {
            return;
        }
        if (Input.GetKeyDown(KeyCode.F2)) {
            visible = !visible;
        }
        if (Input.GetKeyDown(KeyCode.LeftBracket)) {
            Nudge(-step);
        }
        if (Input.GetKeyDown(KeyCode.RightBracket)) {
            Nudge(step);
        }
    }

    // Negative nudges make gravity stronger (more negative).
    void Nudge(float amount) {
        float g = Mathf.Clamp(PhysicsSettings.CurrentGravity + amount, minGravity, maxGravity);
        PhysicsSettings.SetGravity(Mathf.Round(g * 100f) / 100f);
        flashUntil = Time.unscaledTime + 1.5f;
    }

    void OnGUI() {
        if (!Available) {
            return;
        }
        GUIScale.Apply();
        float g = PhysicsSettings.CurrentGravity;

        if (!visible) {
            if (Time.unscaledTime < flashUntil) {
                GUI.Label(new Rect(10, 10, 300, 24), "Gravity " + g.ToString("0.00"), GUIScale.Box);
            }
            return;
        }

        GUILayout.BeginArea(new Rect(10, 10, 330, 220), GUIScale.Box);
        GUILayout.Label("Physics (F2 to hide)");
        GUILayout.Label("Gravity: " + g.ToString("0.00") + "   (default " + PhysicsSettings.ConfiguredGravity.ToString("0.00") + ")");

        float slid = GUILayout.HorizontalSlider(g, minGravity, maxGravity);
        if (!Mathf.Approximately(slid, g)) {
            PhysicsSettings.SetGravity(Mathf.Round(slid * 4f) / 4f);
        }

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Original " + PhysicsSettings.OriginalGravity.ToString("0.00"))) {
            PhysicsSettings.SetGravity(PhysicsSettings.OriginalGravity);
        }
        if (GUILayout.Button("Old remaster " + PhysicsSettings.RemasterGravity.ToString("0"))) {
            PhysicsSettings.SetGravity(PhysicsSettings.RemasterGravity);
        }
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Reset to default")) {
            PhysicsSettings.SetGravity(PhysicsSettings.ConfiguredGravity);
        }
#if UNITY_EDITOR
        if (PhysicsSettings.Instance != null && GUILayout.Button("Save as default")) {
            PhysicsSettings.Instance.gravity = PhysicsSettings.CurrentGravity;
            EditorUtility.SetDirty(PhysicsSettings.Instance);
            AssetDatabase.SaveAssets();
            Debug.Log("Saved gravity " + PhysicsSettings.CurrentGravity + " to PhysicsSettings.asset");
        }
#endif
        GUILayout.EndHorizontal();
        GUILayout.Label("[ and ] change gravity by " + step + " while playing.");
        GUILayout.EndArea();
    }
}

// Scales IMGUI so menus are the same size on any screen (designed at 720 pixels high).
public static class GUIScale {

    static GUIStyle box;

    public static float Scale {
        get { return Mathf.Max(1f, Screen.height / 720f); }
    }

    public static float Width {
        get { return Screen.width / Scale; }
    }

    public static float Height {
        get { return Screen.height / Scale; }
    }

    public static void Apply() {
        float s = Scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
    }

    public static GUIStyle Box {
        get {
            if (box == null) {
                box = new GUIStyle(GUI.skin.box);
                box.alignment = TextAnchor.UpperLeft;
                box.padding = new RectOffset(10, 10, 8, 8);
                box.normal.textColor = Color.white;
            }
            return box;
        }
    }
}
