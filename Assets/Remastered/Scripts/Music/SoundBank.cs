using System;
using UnityEngine;

// The one-shot effects that do not belong to one object in a prefab: the interface, the creatures'
// voices, pickups and fireworks. Asset: Resources/Settings/SoundBank. New values go at the end: the
// asset stores the number.
// (Tools and level objects have AudioSources of their own in their prefabs.)
public enum ESound {
    Click,
    ToolOn,
    ToolOff,
    Error,
    MagnetHum,
    Pickup,
    Impact,
    Whoop,
    Fall,
    Celebrate,
    Splat,
    Splash,
    Firework,
    MapOpen,
    MapClose,
    StartLevel,
}

public class SoundBank : ScriptableObject {

    [Serializable]
    public class Take {
        public AudioClip clip;
        [Range(0f, 1f)]
        public float volume = 1f;
    }

    [Serializable]
    public class Entry {
        public ESound sound;
        [Tooltip("One is picked at random each time.")]
        public Take[] takes;
        [Tooltip("The pitch varies at random by up to this much each way.")]
        [Range(0f, 0.5f)]
        public float pitchVariation;
    }

    public Entry[] entries;

    public Entry Get(ESound sound) {
        return Array.Find(entries, e => e.sound == sound);
    }
}
