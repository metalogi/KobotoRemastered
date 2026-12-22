using System;
using UnityEngine;

public enum ETouchStyle {
    // The numbers are saved, so keep them.
    Hold = 0,   // hold the left or right half of the screen to push (HoldControls)
    Slider = 1, // thumb slider (TouchSlider)
    Tilt = 2,   // tilt the device (InputModuleTilt)
    Magnets = 3 // hold the left or right half of the screen to pull (MagnetControls)
}

// How touch steering works, set on the debug screen (DebugScreen) and remembered between sessions.
// The keyboard and gamepad are not affected. Tilt is only the default in phone apps: it is not offered
// on the debug screen or remembered, because turning the sensor on crashes the web build.
public static class TouchSettings {

    // The same as an arrow key without Shift, which is what the levels are tuned for.
    public const float DefaultStrength = 0.5f;

    const string styleKey = "TouchStyle";
    const string strengthKey = "TouchStrength";

    static bool loaded;
    static ETouchStyle style;
    static float strength;

    public static event Action Changed;

    // Phone apps (not web pages opened on a phone) tilt, as in the original game.
    public static ETouchStyle DefaultStyle {
        get {
            bool phoneApp = Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer;
            return phoneApp ? ETouchStyle.Tilt : ETouchStyle.Hold;
        }
    }

    public static ETouchStyle Style {
        get { Load(); return style; }
    }

    // The input while holding a side, and at the end of the slider (1 is full tilt).
    public static float Strength {
        get { Load(); return strength; }
    }

    // save: false changes them for this session only (used by tests).
    public static void Set(ETouchStyle newStyle, float newStrength, bool save = true) {
        loaded = true;
        style = newStyle;
        strength = Mathf.Clamp01(newStrength);
        if (save) {
            if (style == ETouchStyle.Tilt) {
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
        style = saved != ETouchStyle.Tilt && Enum.IsDefined(typeof(ETouchStyle), saved) ? saved : DefaultStyle;
        strength = Mathf.Clamp01(PlayerPrefs.GetFloat(strengthKey, DefaultStrength));
    }
}
