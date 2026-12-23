using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Plays the effects in the SoundBank through the mixer's SFX group, gives the buttons in scenes their
// click, and stops the level's sounds while the game is paused, on the map view or in the settings
// (as the original's MuteSound did). Made before the first scene; stays for the whole game.
public class Sfx : KobotoMono {

    // Sounds in the level are at full volume up to MinDistance from the camera, which keeps about 30
    // from the creatures and more when they are fast or spread out, and silent from MaxDistance.
    public const float MinDistance = 35f;
    public const float MaxDistance = 75f;

    const int voices = 12;

    static Sfx instance;
    static SoundBank bank;
    static AudioMixerGroup group;

    readonly List<AudioSource> pool = new List<AudioSource>();
    readonly List<AudioSource> stopped = new List<AudioSource>();
    int next;
    bool gamePaused;
    bool settingsOpen;

    // Every effect as it plays (used by tests).
    public static event Action<ESound> Played;

    // Nothing in the level should make a sound.
    public static bool WorldPaused {
        get { return instance != null && (instance.gamePaused || instance.settingsOpen); }
    }

    public static AudioMixerGroup Group {
        get {
            if (group == null) group = SoundSettings.SfxGroup;
            return group;
        }
    }

    static SoundBank Bank {
        get {
            if (bank == null) bank = Resources.Load<SoundBank>("Settings/SoundBank");
            return bank;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Create() {
        Played = null;
        var obj = new GameObject("Sfx");
        DontDestroyOnLoad(obj);
        instance = obj.AddComponent<Sfx>();
        SceneManager.sceneLoaded -= AddClicks;
        SceneManager.sceneLoaded += AddClicks;
    }

    #region Playing

    // The same in both ears unless panned (-1 left, 1 right).
    public static void Play(ESound sound, float volume = 1f, float pan = 0f) {
        AudioSource source = Prepare(sound, volume);
        if (source == null) return;
        source.spatialBlend = 0f;
        source.panStereo = pan;
        source.Play();
    }

    // From a place in the level.
    public static void PlayAt(ESound sound, Vector3 position, float volume = 1f) {
        AudioSource source = Prepare(sound, volume);
        if (source == null) return;
        source.transform.position = position;
        source.spatialBlend = 1f;
        source.panStereo = 0f;
        source.Play();
    }

    public static void Click() {
        Play(ESound.Click);
    }

    // A source of its own for a sound that is stopped early or held. Not playing yet.
    public static AudioSource AddSource(GameObject owner, ESound sound) {
        var source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = Group;
        Choose(source, sound, 1f);
        return source;
    }

    // Gives the source one of the sound's takes. False if there are none.
    public static bool Choose(AudioSource source, ESound sound, float volume) {
        SoundBank.Entry entry = Bank != null ? Bank.Get(sound) : null;
        if (entry == null || entry.takes == null || entry.takes.Length == 0) {
            Debug.LogWarning("No clips for the sound " + sound + " in Resources/Settings/SoundBank");
            return false;
        }
        SoundBank.Take take = entry.takes[UnityEngine.Random.Range(0, entry.takes.Length)];
        source.clip = take.clip;
        source.volume = take.volume * volume;
        source.pitch = 1f + UnityEngine.Random.Range(-entry.pitchVariation, entry.pitchVariation);
        return true;
    }

    static AudioSource Prepare(ESound sound, float volume) {
        if (instance == null) return null;
        AudioSource source = instance.FreeSource();
        if (!Choose(source, sound, volume)) return null;
        if (Played != null) Played(sound);
        return source;
    }

    // One that is not playing, or once there are enough of them, the one after the last used.
    AudioSource FreeSource() {
        for (int i = 0; i < pool.Count; i++) {
            next = (next + 1) % pool.Count;
            if (!pool[next].isPlaying) return pool[next];
        }
        if (pool.Count >= voices) {
            next = (next + 1) % pool.Count;
            return pool[next];
        }
        var obj = new GameObject("Voice");
        obj.transform.SetParent(transform, false);
        var source = obj.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = Group;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.maxDistance = MaxDistance;
        source.minDistance = MinDistance;
        source.dopplerLevel = 0f;
        pool.Add(source);
        next = pool.Count - 1;
        return source;
    }

    #endregion

    #region Buttons

    public static void AddClicks(GameObject root) {
        foreach (Button button in root.GetComponentsInChildren<Button>(true)) {
            if (!HasOwnSound(button)) AddClick(button);
        }
    }

    // The tool buttons (Level, AttachmentJetpack), the world maps' houses and cards (WorldMap), and the
    // buttons that open and close the map view in a level (Level).
    static bool HasOwnSound(Button button) {
        if (button.GetComponent<UIAttachmentButton>() != null || button.GetComponentInParent<LevelSelector>(true) != null) return true;
        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++) {
            string pressed = button.onClick.GetPersistentMethodName(i);
            if (pressed == nameof(UIGame.MapButtonPressed) || pressed == nameof(UIGame.MapBackButtonPressed)) return true;
        }
        return false;
    }

    public static void AddClick(Button button) {
        button.onClick.RemoveListener(Click);
        button.onClick.AddListener(Click);
    }

    static void AddClicks(Scene scene, LoadSceneMode mode) {
        foreach (GameObject root in scene.GetRootGameObjects()) AddClicks(root);
    }

    #endregion

    #region Pausing

    public static void SetSettingsOpen(bool open) {
        if (instance == null) return;
        instance.settingsOpen = open;
        instance.Refresh(true);
    }

    protected override void DidEnterGameState(EGameState gameState, EGameState fromState) {
        base.DidEnterGameState(gameState, fromState);
        gamePaused = gameState == EGameState.Paused || gameState == EGameState.Map;
        // Restarting from the pause menu goes the same way as resuming.
        Refresh(gameState != EGameState.Play || GameManager.IsResumeFrom(fromState));
    }

    void Refresh(bool resume) {
        if (gamePaused || settingsOpen) {
            foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) {
                if (!source.isPlaying || source.outputAudioMixerGroup != Group || source.transform.IsChildOf(transform)) continue;
                source.Pause();
                stopped.Add(source);
            }
            return;
        }
        foreach (AudioSource source in stopped) {
            if (source == null) continue; // went with its creature or level
            if (resume || source.loop) source.UnPause();
            else source.Stop();
        }
        stopped.Clear();
    }

    #endregion
}
