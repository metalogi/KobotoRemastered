using UnityEngine;
using UnityEngine.Audio;

// The player's music and effects volumes (0 to 1), set on the settings screen, remembered, and applied
// to the mixer's Music and SFX groups, which every sound plays through (AudioSetupTool).
public static class SoundSettings {

    // Not "MusicVolume", which a much older version saved.
    const string musicKey = "VolumeMusic";
    const string sfxKey = "VolumeSfx";

    static AudioMixer mixer;

    public static float Music {
        get { return Mathf.Clamp01(PlayerPrefs.GetFloat(musicKey, 1f)); }
        set { Set(musicKey, value); }
    }

    public static float Sfx {
        get { return Mathf.Clamp01(PlayerPrefs.GetFloat(sfxKey, 1f)); }
        set { Set(sfxKey, value); }
    }

    // The mixer ignores changes made before the first Start.
    public static void Apply() {
        if (mixer == null) mixer = Resources.Load<MusicPlayer>("Music/MusicPlayer").mixerGroup.audioMixer;
        // The mixer's exposed parameters.
        mixer.SetFloat("MusicVolume", Decibels(Music));
        mixer.SetFloat("SfxVolume", Decibels(Sfx));
    }

    public static AudioMixerGroup SfxGroup {
        get { Apply(); return mixer.FindMatchingGroups("SFX")[0]; }
    }

    // Saved to disk when the settings screen closes, not at every step of a drag.
    static void Set(string key, float value) {
        PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
        Apply();
    }

    static float Decibels(float volume) {
        return volume <= 0.0001f ? -80f : 20f * Mathf.Log10(volume);
    }
}
