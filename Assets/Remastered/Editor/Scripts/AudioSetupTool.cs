using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

// Sound routing and level music.
// - Every AudioSource goes to the mixer's Music group if it plays a music file, else to SFX, so the
//   two can be balanced (and later given volume settings) separately.
// - The original chose each level's music by placing one of its music prefabs in the level, which
//   played on load. The remaster plays level music through MusicPlayer, so the level takes the
//   original's choice as Level.musicTrack and the prefab is removed; left in, it played over
//   MusicPlayer's track.
// - Level objects are heard from where they are: full volume within Sfx.MinDistance of the camera
//   (about the distance it keeps from the creatures, so on screen), fading to silence further off.
// - Tools and creatures are 2D, as loud as wheels at full speed (about -18 LUFS). The volumes here
//   come from the clips' measured loudness, as the clips differ by up to 25 dB.
// Volumes are only set on sounds not set up yet (the original's have custom rolloff curves, these end
// up linear), so tuning them by hand in a prefab, scene or the SoundBank lasts.
public static class AudioSetupTool
{
    const string MixerPath = "Assets/Remastered/Audio/AudioMix.mixer";
    static readonly string[] MusicFolders = { "Assets/Original/AUDIO/mp3_64/", "Assets/Remastered/Music/" };
    static readonly string[] PrefabFolders = { "Assets/Original/Prefabs", "Assets/Original/Resources", "Assets/Remastered" };

    public static readonly Dictionary<string, MusicTrack> OriginalMusic = new Dictionary<string, MusicTrack>
    {
        { "Assets/Original/Prefabs/Audio/W1Music.prefab", MusicTrack.World1 },
        { "Assets/Original/Prefabs/Audio/W2Music.prefab", MusicTrack.World2 },
        { "Assets/Original/Prefabs/Audio/W3Music.prefab", MusicTrack.World3 },
        { "Assets/Original/Prefabs/Audio/SnowMusic.prefab", MusicTrack.Snow },
        { "Assets/Original/Prefabs/Audio/PanicMusic.prefab", MusicTrack.Panic },
    };

    // MusicPlayer tracks added after the first ones, made from kubrik_world1's prefab.
    static readonly (string prefab, string clip)[] NewTracks =
    {
        ("Assets/Remastered/Resources/Music/kubrik_snow.prefab", "Assets/Remastered/Music/kubrik_snow_theme.mp3"),
        ("Assets/Remastered/Resources/Music/kubrik_panic.prefab", "Assets/Remastered/Music/kubrik_panic.mp3"),
    };

    const string BankPath = "Assets/Remastered/Resources/Settings/SoundBank.asset";
    const string Fx = "Assets/Original/FX/";
    const string NewFx = "Assets/Remastered/Audio/";
    const string ToolFolder = "Assets/Remastered/Resources/Prefabs/Attachments/";
    const string LevelObjects = "Assets/Original/Prefabs/LevelObject/";

    static AudioMixerGroup sfx, music;

    static void LoadGroups()
    {
        if (sfx != null && music != null) return;
        var groups = AssetDatabase.LoadAllAssetsAtPath(MixerPath).OfType<AudioMixerGroup>().ToArray();
        sfx = groups.First(g => g.name == "SFX");
        music = groups.First(g => g.name == "Music");
    }

    public static bool IsMusic(AudioSource s)
    {
        string path = s.resource != null ? AssetDatabase.GetAssetPath(s.resource) : "";
        return MusicFolders.Any(f => path.StartsWith(f));
    }

    static AudioMixerGroup Want(AudioSource s)
    {
        LoadGroups();
        return IsMusic(s) || s.GetComponent<MusicPlayer>() != null ? music : sfx;
    }

    // Routes the sources; returns how many changed.
    public static int Route(IEnumerable<AudioSource> sources)
    {
        int n = 0;
        foreach (var s in sources)
        {
            var want = Want(s);
            if (s.outputAudioMixerGroup == want) continue;
            s.outputAudioMixerGroup = want;
            if (PrefabUtility.IsPartOfPrefabInstance(s)) PrefabUtility.RecordPrefabInstancePropertyModifications(s);
            n++;
        }
        return n;
    }

    static void EditPrefab(string path, System.Action<GameObject> edit)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void Positional(AudioSource s, float volume, float silentDistance = Sfx.MaxDistance)
    {
        s.volume = volume;
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Linear;
        // Max first: Unity keeps min within the current max.
        s.maxDistance = silentDistance;
        s.minDistance = Sfx.MinDistance;
        s.dopplerLevel = 0f;   // the camera moves; no pitch wobble
        s.spread = 0f;
    }

    // Volumes are for the source at the camera's distance. The stomper's are Ed's, by ear
    // (2026-12-20): the original's volumes and balance of its three sounds (1 : 1 : 0.45), heard
    // further off than the spike block. Both distances moved out by 20 with the camera (2026-12-22).
    public const float StomperSilentDistance = 85f;
    public const float SpikeBlockSilentDistance = 65f;
    public static void TuneLevelObjectSounds(List<string> log)
    {
        EditPrefab("Assets/Original/Prefabs/LevelObject/Stomper.prefab", root =>
        {
            // The original's names; the converter's stomper takes these as stomp, down and up.
            var sounds = root.GetComponentsInChildren<AudioSource>(true).ToDictionary(s => s.name);
            Positional(sounds["hStomp"], 1f, StomperSilentDistance);    // hydraulics down, as the head drops
            Positional(sounds["hDown"], 1f, StomperSilentDistance);     // the thud when it lands
            Positional(sounds["hUp"], 0.45f, StomperSilentDistance);    // hydraulics up
        });
        EditPrefab("Assets/Original/Prefabs/LevelObject/SpikeBlock.prefab", root =>
        {
            Positional(root.GetComponent<AudioSource>(), 0.1f, SpikeBlockSilentDistance);   // moving platform loop
        });
        log.Add("Stomper and SpikeBlock sounds positional: full within " + Sfx.MinDistance + ", silent from " + StomperSilentDistance + " and " + SpikeBlockSilentDistance);

        foreach (var (prefab, volume, awake) in LevelPrefabs)
        {
            EditPrefab(LevelObjects + prefab + ".prefab", root =>
            {
                foreach (var s in root.GetComponentsInChildren<AudioSource>(true))
                {
                    if (s.resource == null || IsSetUp(s)) continue;
                    Positional(s, volume);
                    s.playOnAwake = awake;
                    log.Add(prefab + " " + s.name + ": positional, " + volume);
                }
            });
        }
    }

    static bool IsSetUp(AudioSource s) => s.rolloffMode == AudioRolloffMode.Linear;

    // The original's prefabs: volume at the camera's distance, and whether it plays all level.
    static readonly (string prefab, float volume, bool awake)[] LevelPrefabs =
    {
        ("BonusToken", 1f, false),
        ("BreakableWall", 0.5f, false),
        ("SmokePuff", 0.2f, true),
        ("PhysicsObject", 0.5f, false),
        ("SideButton", 0.6f, false),   // the original also clicked once as the level loaded
        ("Switch", 0.6f, false),
        ("JetStream", 0.5f, true),
        ("Windmill", 0.5f, true),
        ("SpikeyRoller", 0.4f, false),
        ("BadCloudFree", 0.8f, false),
    };

    // The same for sounds on objects that are not prefabs, by clip.
    static readonly Dictionary<string, float> LevelClips = new Dictionary<string, float>
    {
        { "moving_platform_loop", 0.3f }, { "badcloud", 0.8f }, { "button_01", 0.6f }, { "thud", 0.5f },
        { "rock_wall_collapse_01", 0.5f }, { "scalesMove", 1f }, { "windmill_spinning_03", 0.5f },
        { "roll44", 0.4f }, { "equipment_switch_11", 0.6f }, { "voice_07", 1f },
    };

    // The level objects' sounds in a level. Platforms sound while they move.
    // Returns how many changed.
    public static int TuneLevelSounds(IEnumerable<Transform> roots)
    {
        int n = 0;
        foreach (var s in roots.SelectMany(r => r.GetComponentsInChildren<AudioSource>(true)))
        {
            if (s.resource == null || IsMusic(s) || !LevelClips.TryGetValue(s.resource.name, out float volume)) continue;
            bool changed = false;
            if (PrefabUtility.IsPartOfPrefabInstance(s))
            {
                // The prefab has the settings.
                if (s.spatialBlend < 1f) { s.spatialBlend = 1f; changed = true; }
            }
            else if (!IsSetUp(s))
            {
                Positional(s, volume);
                if (s.resource.name == "button_01") s.playOnAwake = false;
                changed = true;
            }
            bool rides = s.GetComponent<LevelObjectLineAttach>() != null || s.GetComponent<LevelObjectBob>() != null
                         || s.GetComponent<LevelObjectChaser>() != null;
            if (rides && s.resource.name == "moving_platform_loop" && s.GetComponent<MovingSound>() == null)
            {
                s.gameObject.AddComponent<MovingSound>();
                s.playOnAwake = false;
                s.loop = true;
                changed = true;
            }
            else if (rides && s.resource.name == "badcloud" && !s.playOnAwake)
            {
                s.playOnAwake = true;
                changed = true;
            }
            if (!changed) continue;
            if (PrefabUtility.IsPartOfPrefabInstance(s)) PrefabUtility.RecordPrefabInstancePropertyModifications(s);
            EditorUtility.SetDirty(s);
            n++;
        }
        return n;
    }

    static AudioClip Clip(string path)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null) throw new System.Exception("No clip at " + path);
        return clip;
    }

    static void Flat(AudioSource s, float volume)
    {
        LoadGroups();
        s.volume = volume;
        s.spatialBlend = 0f;
        s.rolloffMode = AudioRolloffMode.Linear;   // unused in 2D; marks it as set up
        s.playOnAwake = false;
        s.outputAudioMixerGroup = sfx;
    }

    static AudioSource AddFlat(GameObject go, string clip, float volume)
    {
        var s = go.AddComponent<AudioSource>();
        s.clip = Clip(Fx + clip + ".wav");
        Flat(s, volume);
        return s;
    }

    public static void TuneToolSounds(List<string> log)
    {
        void Tune(string tool, System.Action<GameObject> edit)
        {
            EditPrefab(ToolFolder + tool + ".prefab", edit);
            log.Add(tool + " sounds");
        }
        void Once(AudioSource s, float volume, float pitch = 1f)
        {
            if (IsSetUp(s)) return;
            Flat(s, volume);
            s.pitch = pitch;
        }
        Tune("JetPack", root => Once(root.GetComponent<AudioSource>(), 0.27f));
        Tune("Catapult", root => Once(root.GetComponent<AudioSource>(), 0.75f));
        Tune("Magnet", root => Once(root.GetComponent<AudioSource>(), 0.28f));
        Tune("Propellor", root =>
        {
            var engine = root.GetComponentsInChildren<AudioSource>(true).First(s => s.name == "engine");
            Once(engine, 0.7f);
            root.GetComponent<AttachmentPropeller>().engine = engine;
        });
        Tune("Spring", root =>
        {
            var spring = root.GetComponent<AttachmentSpring>();
            if (spring.bounceVolume == 1f) spring.bounceVolume = 0.5f;
        });
        Tune("Hammer", root =>
        {
            var hammer = root.GetComponentInChildren<AttachmentHammer>(true).gameObject;
            if (hammer.GetComponent<AudioSource>() == null) AddFlat(hammer, "hammerThwack", 0.9f);
        });
        Tune("Parachute", root =>
        {
            var chute = root.GetComponent<AttachmentParachute>();
            if (chute.openSound == null) chute.openSound = AddFlat(root, "parachute_open_01", 0.6f);
            chute.closeSound = root.GetComponentsInChildren<AudioSource>(true).First(s => s.resource != null && s.resource.name == "parachute_close_01");
            Once(chute.closeSound, 0.65f);
        });
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Remastered/Resources/Prefabs/Kobotos" }))
        {
            EditPrefab(AssetDatabase.GUIDToAssetPath(guid), root =>
            {
                var player = root.GetComponent<KobotoSoundPlayer>();
                if (player != null && player.rollSound != null) player.rollSound.spatialBlend = 0f;
            });
        }
        log.Add("wheel roll 2D on every creature");
    }

    // Clips by loudness: whoop2 is 12 dB louder than whoop1, and so on.
    public static void MakeSoundBank(List<string> log)
    {
        if (AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath) != null) return;
        SoundBank.Entry Entry(ESound sound, float pitchVariation, params (string clip, float volume)[] takes) => new SoundBank.Entry
        {
            sound = sound,
            pitchVariation = pitchVariation,
            takes = takes.Select(t => new SoundBank.Take { clip = Clip(t.clip + ".wav"), volume = t.volume }).ToArray(),
        };
        var bank = ScriptableObject.CreateInstance<SoundBank>();
        bank.entries = new[]
        {
            Entry(ESound.Click, 0f, (Fx + "equipment_switch_27", 0.4f)),
            Entry(ESound.ToolOn, 0f, (Fx + "equipment_switch_25", 1f)),
            Entry(ESound.ToolOff, 0f, (Fx + "equipment_switch_05", 0.45f)),
            Entry(ESound.Error, 0f, (NewFx + "error", 0.22f)),
            Entry(ESound.MagnetHum, 0f, (NewFx + "magnet_hum_loop", 0.2f)),
            Entry(ESound.Pickup, 0f, (Fx + "equipment_switch_01", 1f)),
            Entry(ESound.Impact, 0.08f, (Fx + "thud", 0.4f)),
            Entry(ESound.Whoop, 0.05f, (Fx + "whoop1", 0.6f), (Fx + "whoop2", 0.15f), (Fx + "whoop3", 0.45f)),
            Entry(ESound.Fall, 0.03f, (Fx + "arrrgh1", 0.13f)),
            Entry(ESound.Celebrate, 0f, (Fx + "homeCheer", 0.26f)),
            Entry(ESound.Splat, 0f, (Fx + "splat_01", 0.9f)),
            Entry(ESound.Splash, 0f, (Fx + "splash", 0.5f)),
            Entry(ESound.Firework, 0.1f, (Fx + "fireworks_rocket_explosion_02", 0.6f), (Fx + "fireworks_rocket_explosion_03", 0.8f),
                (Fx + "fireworks_rocket_explosion_05", 1f), (Fx + "fireworks_rocket_explosion_06", 0.9f)),
            Entry(ESound.MapOpen, 0f, (Fx + "zoom_out_01", 0.25f)),
            Entry(ESound.MapClose, 0f, (Fx + "zoom_in_01", 0.25f)),
            Entry(ESound.StartLevel, 0f, (Fx + "equipment_switch_15", 0.5f)),
        };
        AssetDatabase.CreateAsset(bank, BankPath);
        log.Add("made " + BankPath);
    }

    public static void MakeNewTracks(List<string> log)
    {
        foreach (var (prefab, clip) in NewTracks)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefab) == null)
                AssetDatabase.CopyAsset("Assets/Remastered/Resources/Music/kubrik_world1.prefab", prefab);
            EditPrefab(prefab, root =>
            {
                root.name = System.IO.Path.GetFileNameWithoutExtension(prefab);
                root.GetComponent<AudioSource>().clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clip);
            });
            log.Add("music track " + prefab);
        }
    }

    public static void RoutePrefabs(List<string> log)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", PrefabFolders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) continue;
            bool springNeedsOutput = asset.GetComponentsInChildren<AttachmentSpring>(true).Any(s => s.bounceOutput == null);
            if (!springNeedsOutput && asset.GetComponentsInChildren<AudioSource>(true).All(s => s.outputAudioMixerGroup == Want(s))) continue;
            // Unity won't save a prefab holding a script that no longer exists. Their copies in
            // scenes are routed with the scene (and the converter routes what it builds).
            if (asset.GetComponentsInChildren<Transform>(true).Any(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0))
            {
                log.Add(path + ": skipped, has a missing script");
                continue;
            }
            int n = 0;
            EditPrefab(path, root =>
            {
                n = Route(root.GetComponentsInChildren<AudioSource>(true));
                foreach (var spring in root.GetComponentsInChildren<AttachmentSpring>(true))
                {
                    LoadGroups();
                    spring.bounceOutput = sfx;
                    n++;
                }
            });
            log.Add(path + ": " + n);
        }
    }

    // Takes the level's music from the original's music prefab and removes the prefab.
    public static string ApplyOriginalMusic(Transform root, Level level)
    {
        var found = root.GetComponentsInChildren<Transform>(true)
            .Select(t => t.gameObject)
            .Where(go => PrefabUtility.IsOutermostPrefabInstanceRoot(go)
                && OriginalMusic.ContainsKey(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go)))
            .ToList();
        if (found.Count == 0) return null;
        var track = OriginalMusic[PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(found[0])];
        string note = "music " + track + " (from the original's " + found[0].name + ")";
        if (level != null)
        {
            level.musicTrack = track;
            EditorUtility.SetDirty(level);
        }
        foreach (var go in found) Object.DestroyImmediate(go);
        return note;
    }

    static IEnumerable<Transform> Roots(Scene scene) => scene.GetRootGameObjects().Select(g => g.transform);

    public static void RouteBuildScenes(List<string> log)
    {
        foreach (var entry in EditorBuildSettings.scenes)
        {
            if (!entry.enabled || !System.IO.File.Exists(entry.path)) continue;
            var scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
            var notes = new List<string>();
            foreach (var root in Roots(scene).ToList())
            {
                if (root == null) continue;
                var level = root.GetComponentInChildren<Level>(true);
                string m = ApplyOriginalMusic(root, level);
                if (m != null) notes.Add(m);
            }
            if (entry.path.Contains("/World1/") || entry.path.Contains("/World2/") || entry.path.Contains("/World3/") || entry.path.Contains("/Test/"))
            {
                int tuned = TuneLevelSounds(Roots(scene));
                if (tuned > 0) notes.Add(tuned + " level sounds set up");
            }
            int routed = Route(Roots(scene).SelectMany(r => r.GetComponentsInChildren<AudioSource>(true)));
            if (routed > 0) notes.Add(routed + " sources routed");
            if (notes.Count == 0) continue;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add(entry.path + ": " + string.Join("; ", notes));
        }
    }

    // Lists sources not on the group they belong to, and original music prefabs still in scenes.
    public static List<string> Check()
    {
        var problems = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", PrefabFolders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) continue;
            if (asset.GetComponentsInChildren<Transform>(true).Any(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0)) continue;
            foreach (var s in asset.GetComponentsInChildren<AudioSource>(true))
                if (s.outputAudioMixerGroup != Want(s))
                    problems.Add(path + " " + s.name + " -> " + (s.outputAudioMixerGroup ? s.outputAudioMixerGroup.name : "none"));
        }
        foreach (var entry in EditorBuildSettings.scenes)
        {
            if (!entry.enabled || !System.IO.File.Exists(entry.path)) continue;
            var scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
            foreach (var root in Roots(scene))
            {
                foreach (var s in root.GetComponentsInChildren<AudioSource>(true))
                    if (s.outputAudioMixerGroup != Want(s))
                        problems.Add(entry.path + " " + s.name + " -> " + (s.outputAudioMixerGroup ? s.outputAudioMixerGroup.name : "none"));
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)
                        && OriginalMusic.ContainsKey(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject)))
                        problems.Add(entry.path + " still has " + t.name);
            }
        }
        return problems;
    }

    public static void CheckFromCommandLine()
    {
        var problems = Check();
        foreach (var p in problems) Debug.Log("AUDIOCHECK " + p);
        Debug.Log("AUDIOCHECK done, " + problems.Count + " problems");
        EditorApplication.Exit(0);
    }

    [MenuItem("Koboto/Audio/Set Up Sound Routing And Level Music")]
    public static void SetupAll()
    {
        var log = new List<string>();
        MakeNewTracks(log);
        MakeSoundBank(log);
        TuneToolSounds(log);
        TuneLevelObjectSounds(log);
        RoutePrefabs(log);
        AssetDatabase.SaveAssets();
        RouteBuildScenes(log);
        foreach (var l in log) Debug.Log("AUDIO " + l);
    }

    public static void SetupFromCommandLine()
    {
        try
        {
            SetupAll();
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }
}
