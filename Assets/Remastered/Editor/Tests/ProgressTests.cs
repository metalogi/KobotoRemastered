using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// Checks the debug "Clear progress" action: after unlocking everything and collecting a token,
// ClearProgress leaves a new player's save (only 1-1 unlocked, nothing passed, no tokens), on disk too.
// Also checks that a save made before more levels went live unlocks the next one.
// The real save file is copied aside first and put back afterwards.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter ProgressTests -testResults <results.xml> -logFile <log>
public class ProgressTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;

    static string SavePath {
        get { return Path.Combine(Path.Combine(Application.persistentDataPath, "Koboto"), "kSave_v1_0.json"); }
    }

    // The backup is a file, written only if it is not there yet: entering play mode reloads the
    // scripts, which loses fields and runs SetUp again, after a test may have written its own save.
    static string BackupPath { get { return SavePath + ".testbackup"; } }
    const string AllLevelsKey = "AllLevelsPlayable";
    static string NoSaveMarker { get { return SavePath + ".testnosave"; } }

    [SetUp]
    public void BackUpSave()
    {
        if (File.Exists(BackupPath) || File.Exists(NoSaveMarker)) return;
        // The settings screen's "All levels open" would keep these tests from saving anything.
        SessionState.SetBool(AllLevelsKey, PlayerPrefs.GetInt(AllLevelsKey) != 0);
        PlayerPrefs.DeleteKey(AllLevelsKey);
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
        if (File.Exists(SavePath)) {
            File.Copy(SavePath, BackupPath);
        } else {
            File.WriteAllText(NoSaveMarker, "");
        }
    }

    [TearDown]
    public void RestoreSave()
    {
        if (SessionState.GetBool(AllLevelsKey, false)) PlayerPrefs.SetInt(AllLevelsKey, 1);
        if (File.Exists(BackupPath)) {
            File.Copy(BackupPath, SavePath, true);
            File.Delete(BackupPath);
        } else if (File.Exists(NoSaveMarker)) {
            if (File.Exists(SavePath)) File.Delete(SavePath);
            File.Delete(NoSaveMarker);
        }
    }

    [UnityTest]
    public IEnumerator ClearProgressResetsLevelsAndTokens()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();

        double start = EditorApplication.timeSinceStartup;
        while (AppController.Instance == null || ProgressManager.instance == null)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "AppController did not start");
            yield return null;
        }

        var progress = ProgressManager.instance;
        progress.UnlockAll();
        progress.SetCurrentLevel(1, 2);
        progress.MarkCurrentLevelComplete();
        progress.CollectBonusToken(1, 3, 0);
        Assert.IsTrue(progress.IsLevelUnlocked(1, 5), "UnlockAll did not unlock 1-5");
        Assert.IsTrue(progress.GetBonusTokenCollected(1, 3, 0), "Token not collected");

        progress.ClearProgress();

        AssertNewPlayer(progress, "in memory");
        Assert.AreEqual(1, ProgressManager.CurrentWorldNumber);
        Assert.AreEqual(1, ProgressManager.CurrentLevelNumber);

        string json = File.ReadAllText(SavePath);
        StringAssert.DoesNotContain("\"passed\":true", json, "Save file still has a passed level");
        // Only world 1 and 1-1's "unlocked" may be true; any other true is a token, a passed level,
        // a later world or gameBeaten.
        Assert.AreEqual(1, CountOf(json, "\"unlocked\":true"), "Save file should unlock only 1-1: " + json);
        string rest = System.Text.RegularExpressions.Regex.Replace(json.Replace("\"unlocked\":true", ""),
            "\"worldsUnlocked\":\\[true(,false)*\\]", "");
        StringAssert.DoesNotContain("true", rest, "Save file still has progress: " + json);

        yield return new ExitPlayMode();
    }

    // A save from when World 1 ended at level 10: 1-10 passed and the game beaten. Once more levels
    // are live, the one after 1-10 must be unlocked, the one after that still locked, and the game
    // no longer beaten.
    [UnityTest]
    public IEnumerator OldSaveUnlocksLevelsAddedAfterIt()
    {
        var sb = new System.Text.StringBuilder("{\"worldsUnlocked\":[true],\"savedLevelsData\":{\"keys\":[");
        for (int l = 1; l <= 10; l++) sb.Append(l > 1 ? "," : "").Append("\"w1l" + l + "\"");
        sb.Append("],\"values\":[");
        for (int l = 1; l <= 10; l++) sb.Append(l > 1 ? "," : "").Append("{\"unlocked\":true,\"passed\":true,\"bonusTokens\":[false,false,false]}");
        sb.Append("]},\"playerStats\":{\"keys\":[],\"values\":[]},\"gameBeaten\":true}");
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
        File.WriteAllText(SavePath, sb.ToString());

        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();

        double start = EditorApplication.timeSinceStartup;
        while (AppController.Instance == null || ProgressManager.instance == null)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "AppController did not start");
            yield return null;
        }

        var progress = ProgressManager.instance;
        Assert.Greater(ProgressManager.levelCounts[0], 11, "World 1 should have more than 11 live levels");
        Assert.IsTrue(progress.GetLevelProgress(1, 10).passed, "1-10 not loaded as passed");
        Assert.IsTrue(progress.IsLevelUnlocked(1, 11), "1-11 not unlocked after a passed 1-10");
        Assert.IsFalse(progress.IsLevelUnlocked(1, 12), "1-12 unlocked too");
        Assert.IsFalse(progress.GameBeaten, "Game still beaten with unplayed levels");

        yield return new ExitPlayMode();
    }

    static int CountOf(string text, string part)
    {
        int n = 0;
        for (int i = text.IndexOf(part); i >= 0; i = text.IndexOf(part, i + part.Length)) n++;
        return n;
    }

    static void AssertNewPlayer(ProgressManager progress, string where)
    {
        Assert.IsFalse(progress.GameBeaten, "Game still beaten " + where);
        for (int w = 1; w <= ProgressManager.worldCount; w++)
        {
            for (int l = 1; l <= ProgressManager.levelCounts[w - 1]; l++)
            {
                var level = progress.GetLevelProgress(w, l);
                bool first = w == 1 && l == 1;
                Assert.AreEqual(first, level.unlocked, w + "-" + l + " unlocked " + where);
                Assert.IsFalse(level.passed, w + "-" + l + " still passed " + where);
                foreach (bool token in level.bonusTokens)
                {
                    Assert.IsFalse(token, w + "-" + l + " still has a token " + where);
                }
            }
        }
    }
}
