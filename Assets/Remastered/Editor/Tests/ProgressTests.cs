using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// Checks the debug "Clear progress" action: after unlocking everything and collecting a token,
// ClearProgress leaves a new player's save (only 1-1 unlocked, nothing passed, no tokens), on disk too.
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

    string backup;

    [SetUp]
    public void BackUpSave()
    {
        backup = File.Exists(SavePath) ? File.ReadAllText(SavePath) : null;
    }

    [TearDown]
    public void RestoreSave()
    {
        if (backup != null) {
            File.WriteAllText(SavePath, backup);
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
