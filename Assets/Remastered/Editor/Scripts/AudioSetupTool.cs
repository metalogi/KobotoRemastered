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
// - Level objects that repeat a sound all level (the stomper, the spike block) are heard from
//   where they are: full volume within MinDistance of the camera (about the distance it keeps from
//   the creatures, so on screen), fading to silence at MaxDistance.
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

    public const float CameraDistance = 15f;   // GameCam keeps 10-20 from the creatures
    public const float SilentDistance = 45f;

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

    static void Positional(AudioSource s, float volume, float silentDistance = SilentDistance)
    {
        s.volume = volume;
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Linear;
        // Max first: Unity keeps min within the current max.
        s.maxDistance = silentDistance;
        s.minDistance = CameraDistance;
        s.dopplerLevel = 0f;   // the camera moves; no pitch wobble
        s.spread = 0f;
    }

    // Volumes are for the source at the camera's distance. The stomper's are Ed's, by ear
    // (2026-12-20): the original's volumes and balance of its three sounds (1 : 1 : 0.45), heard
    // further off than the spike block.
    public const float StomperSilentDistance = 65f;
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
            Positional(root.GetComponent<AudioSource>(), 0.1f);   // moving platform loop
        });
        log.Add("Stomper and SpikeBlock sounds positional: full within " + CameraDistance + ", silent from " + StomperSilentDistance + " and " + SilentDistance);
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
