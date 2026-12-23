using System;
using UnityEngine;

public enum ETouchStyle {
    // The numbers are saved, so keep them.
    Hold = 0,   // hold the left or right half of the screen to push (HoldControls)
    Slider = 1, // thumb slider (TouchSlider)
    Tilt = 2,   // tilt the device (InputModuleTilt)
    Magnets = 3 // hold the left or right half of the screen to pull (MagnetControls)
}

// How touch steering works, set on the settings screen (SettingsScreen) and remembered between sessions.
// The strength and ramp time are also the arrow keys' (InputModuleKeys). Tilt is only offered in phone apps, because turning the
// sensor on crashes the web build.
public static class TouchSettings {

    public const float DefaultStrength = 0.8f;
    public const float DefaultRampTime = 0.15f;
    public const float LongestRampTime = 0.5f;

    const string styleKey = "TouchStyle";
    const string strengthKey = "MoveStrength"; // "TouchStrength" was for touch only, with another default
    const string rampKey = "MoveRampTime";

    static bool loaded;
    static ETouchStyle style;
    static float strength;
    static float rampTime;

    public static event Action Changed;

    public const ETouchStyle DefaultStyle = ETouchStyle.Magnets;

    // Phone apps, not web pages opened on a phone.
    static bool TiltWorks {
        get { return Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer; }
    }

    // The styles to choose from, in the order shown.
    public static ETouchStyle[] Choices {
        get {
            return TiltWorks ? new[] { ETouchStyle.Magnets, ETouchStyle.Hold, ETouchStyle.Slider, ETouchStyle.Tilt }
                : new[] { ETouchStyle.Magnets, ETouchStyle.Hold, ETouchStyle.Slider };
        }
    }

    public static ETouchStyle Style {
        get { Load(); return style; }
    }

    // The input while holding a side or an arrow key, and at the end of the slider (1 is full tilt).
    public static float Strength {
        get { Load(); return strength; }
    }

    // Seconds for a held side or arrow key to reach the full strength (InputRamp). Setting it saves it.
    public static float RampTime {
        get { Load(); return rampTime; }
        set {
            Load();
            rampTime = Mathf.Clamp(value, 0f, LongestRampTime);
            PlayerPrefs.SetFloat(rampKey, rampTime);
        }
    }

    // save: false changes them for this session only (used by tests).
    public static void Set(ETouchStyle newStyle, float newStrength, bool save = true) {
        Load();
        style = newStyle;
        strength = Mathf.Clamp01(newStrength);
        if (save) {
            if (style == ETouchStyle.Tilt && !TiltWorks) {
                PlayerPrefs.DeleteKey(styleKey);
            } else {
                PlayerPrefs.SetInt(styleKey, (int)style);
            }
            PlayerPrefs.SetFloat(strengthKey, strength);
            PlayerPrefs.Save();
        }
        if (Changed != null) Changed();
    }

    static void Load() {
        if (loaded) return;
        loaded = true;
        var saved = (ETouchStyle)PlayerPrefs.GetInt(styleKey, (int)DefaultStyle);
        // An earlier version could save Tilt.
        style = Array.IndexOf(Choices, saved) >= 0 ? saved : DefaultStyle;
        // Only used where it can be changed; earlier web builds could save one too.
        strength = SettingsScreen.DevelopmentOptions
            ? Mathf.Clamp01(PlayerPrefs.GetFloat(strengthKey, DefaultStrength)) : DefaultStrength;
        rampTime = SettingsScreen.DevelopmentOptions
            ? Mathf.Clamp(PlayerPrefs.GetFloat(rampKey, DefaultRampTime), 0f, LongestRampTime) : DefaultRampTime;
    }
}
