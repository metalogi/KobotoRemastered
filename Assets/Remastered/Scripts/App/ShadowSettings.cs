using UnityEngine;

// Whether the game draws shadows, set on the settings screen and remembered. Off, no light casts any,
// whatever the scene says, which also saves drawing the level again for them on slow devices.
public static class ShadowSettings {

    const string key = "Shadows";

    public static bool On {
        get { return PlayerPrefs.GetInt(key, 1) != 0; }
        set {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            Apply();
        }
    }

    public static void Apply() {
        QualitySettings.shadows = On ? ShadowQuality.All : ShadowQuality.Disable;
#if UNITY_EDITOR
        // The editor keeps changes to the quality settings after play mode, in the project's own.
        Application.quitting -= PutBack;
        Application.quitting += PutBack;
#endif
    }

#if UNITY_EDITOR
    static void PutBack() {
        QualitySettings.shadows = ShadowQuality.All;
    }
#endif
}
