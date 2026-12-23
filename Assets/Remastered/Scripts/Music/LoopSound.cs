using UnityEngine;

// A looping sound that lasts for as long as something calls Hold every frame, and fades out by itself
// when that stops, for whatever reason (paused, died, the magnet has nothing to pull on).
// The AudioSource's own volume and pitch, as set in the prefab, are its loudest and its normal pitch.
[RequireComponent(typeof(AudioSource))]
public class LoopSound : MonoBehaviour {

    [Tooltip("Seconds from silence to full volume.")]
    public float fadeIn = 0.12f;
    [Tooltip("Seconds from full volume to silence.")]
    public float fadeOut = 0.25f;

    AudioSource source;
    float fullVolume;
    float normalPitch;
    float level;
    float pitch;
    float wantedLevel;
    float wantedPitch;
    int heldFrame = -10;

    public static LoopSound On(AudioSource source) {
        var loop = source.GetComponent<LoopSound>();
        return loop != null ? loop : source.gameObject.AddComponent<LoopSound>();
    }

    void Awake() {
        source = GetComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        fullVolume = source.volume;
        normalPitch = source.pitch;
    }

    // Level is 0 to 1, a part of the source's volume; pitch multiplies the source's.
    public void Hold(float holdLevel = 1f, float holdPitch = 1f) {
        if (Sfx.WorldPaused) return;
        wantedLevel = Mathf.Clamp01(holdLevel);
        wantedPitch = holdPitch;
        heldFrame = Time.frameCount;
    }

    void LateUpdate() {
        // The frame before counts too: this may run before what holds it.
        float target = heldFrame >= Time.frameCount - 1 ? wantedLevel : 0f;
        float step = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        level = Mathf.MoveTowards(level, target, step / Mathf.Max(0.001f, target > level ? fadeIn : fadeOut));
        if (level <= 0f) {
            source.Stop(); // also when Sfx has paused it, so that it does not carry on by itself
            return;
        }
        if (!source.isPlaying && !Sfx.WorldPaused) {
            pitch = wantedPitch;
            source.Play();
        }
        pitch = Mathf.Lerp(pitch, wantedPitch, 1f - Mathf.Exp(-8f * step));
        source.volume = fullVolume * level;
        source.pitch = normalPitch * pitch;
    }
}
