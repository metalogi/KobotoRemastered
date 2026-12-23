using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// World1-3 are the original's in-game tracks 1-3; its levels picked one of those, the snow
// theme or the panic track each (LevelConverter sets Level.musicTrack from the original's choice).
// New values go at the end: levels store the number.
public enum MusicTrack {
    Theme,
    Map,
    Pause,
    World1,
    World2,
    World3,
    WinLevel,
    Snow,
    Panic,
}

public class MusicPlayer : MonoBehaviour {

    static Dictionary<MusicTrack, string> trackResoucePaths = new Dictionary<MusicTrack, string>() {
        {MusicTrack.Theme, "Music/kubrik_theme"},
        {MusicTrack.Map, "Music/kubrik_map"},
        {MusicTrack.Pause, "Music/kubrik_pause"},
        {MusicTrack.World1, "Music/kubrik_world1"},
        {MusicTrack.World2, "Music/kubrik_world2"},
        {MusicTrack.World3, "Music/kubrik_world3"},
        {MusicTrack.WinLevel, "Music/kubrik_levelWin"},
        {MusicTrack.Snow, "Music/kubrik_snow"},
        {MusicTrack.Panic, "Music/kubrik_panic"},
    };

    static MusicPlayer instance;

    public static MusicPlayer Instance {
        get {
            if (instance == null) {
                instance = MusicPlayer.Instantiate (Resources.Load<MusicPlayer> ("Music/MusicPlayer"));
            }
            return instance;
        }
    }

    public AudioMixerGroup mixerGroup;

    MusicTrack currentTrack;
    AudioSource currentSource;
    Coroutine fade;

    Dictionary<MusicTrack, AudioSource> loadedTracks = new Dictionary<MusicTrack, AudioSource>();
    // Tracks faded out and paused, which carry on from where they were when faded back in.
    HashSet<AudioSource> paused = new HashSet<AudioSource>();


    public void PlayTrack(MusicTrack track, bool unloadOtherTracks, float fadeTime = 0.05f) {
        Debug.Log ("Play track " + track);

        if (fade == null && currentSource != null && currentTrack == track) {
            if (!currentSource.isPlaying) {
                Resume(currentSource);
            }
            return;
        }

        // A new request takes over from a fade still running: every other track fades out from
        // wherever it got to, so two tracks never keep playing together.
        if (fade != null) {
            StopCoroutine(fade);
        }
        fade = StartCoroutine (FadeInTrack (track, unloadOtherTracks, fadeTime));
    }

    IEnumerator FadeInTrack(MusicTrack track, bool unloadOtherTracks, float fadeTime) {
        AudioSource fadeToSource = GetSource (track);
        currentSource = fadeToSource;
        currentTrack = track;

        if (!fadeToSource.isPlaying) {
            Resume(fadeToSource);
        }

        // Advance on real time each frame, so a fade still completes if game time is paused
        // or the first frame after a scene load reports zero delta time.
        bool done = false;
        while (!done) {
            float step = Time.unscaledDeltaTime / Mathf.Max(fadeTime, 0.0001f);
            done = true;
            foreach (AudioSource source in loadedTracks.Values) {
                float target = source == fadeToSource ? 1f : 0f;
                source.volume = Mathf.MoveTowards(source.volume, target, step);
                if (source.volume != target) {
                    done = false;
                }
            }
            if (!done) {
                yield return null;
            }
        }

        foreach (AudioSource source in loadedTracks.Values) {
            if (source != fadeToSource && source.isPlaying) {
                source.Pause();
                paused.Add(source);
            }
        }

        if (unloadOtherTracks) {
            foreach (KeyValuePair<MusicTrack, AudioSource> loaded in loadedTracks) {
                if (loaded.Value != fadeToSource) {
                    paused.Remove(loaded.Value);
                    GameObject.Destroy(loaded.Value.gameObject);
                }
            }
            loadedTracks.Clear ();
            loadedTracks [currentTrack] = currentSource;
        }

        fade = null;
    }

    void Resume(AudioSource source) {
        if (paused.Remove(source)) {
            source.UnPause();
        } else {
            source.Play();
        }
    }

    // For the menus' music, which plays from their own scenes, before leaving one.
    public static IEnumerator FadeOut(AudioSource source, float seconds) {
        float start = source.volume;
        for (float t = 0f; t < seconds; t += Time.deltaTime) {
            source.volume = Mathf.Lerp(start, 0f, t / seconds);
            yield return null;
        }
        source.volume = 0f;
    }

    AudioSource GetSource(MusicTrack track) {
        AudioSource source = null;

        if (!loadedTracks.TryGetValue (track, out source)) {
            source = AudioSource.Instantiate (Resources.Load<AudioSource> (trackResoucePaths [track]));
            source.transform.parent = transform;
            source.outputAudioMixerGroup = mixerGroup;
            // Fades in from silence.
            source.volume = 0f;
            loadedTracks [track] = source;
        }

        return source;
    }
}
