using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// A wheeled creature driven into the corner between the floor and a wall must stay on the floor:
// it used to tip towards the wall and then back, over and over, and could not drive away.
// Plays the tool test level (built by ToolSetupTool), whose back wall is about 10 m left of the
// spawn, gives the first creature the tool, holds left into the corner, lets go, and checks the
// creature is upright on the floor and drives away when right is held.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter CornerTests -testResults <results.xml> -logFile <log>
public class CornerTests
{
    const string TestScene = "Assets/Remastered/Scenes/Test/ToolTest.unity";
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;
    const float IntoCornerSeconds = 4f;
    const float SettleSeconds = 1f;
    const float AwaySeconds = 1.5f;
    const float MaxTilt = 20f;
    const float MinMove = 1f;

    [UnityTest]
    public IEnumerator WheelsLeaveTheCorner([Values(EAttachmentType.Wheels, EAttachmentType.DoubleWheels)] EAttachmentType tool)
    {
        Assert.IsTrue(System.IO.File.Exists(TestScene), "Run Koboto > Tools > Build Tool Test Level first");
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();

        double start = EditorApplication.timeSinceStartup;
        while (AppController.Instance == null || ProgressManager.instance == null)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "AppController did not start");
            yield return null;
        }
        yield return Wait(2f);
        AppController.Instance.PlayToolTestLevel();
        start = EditorApplication.timeSinceStartup;
        while (GameManager.Instance == null || GameManager.Instance.currentLevel == null
               || GameManager.Instance.currentState != EGameState.Play
               || GameManager.Instance.currentLevel.kobotos == null
               || GameManager.Instance.currentLevel.kobotos.Count < 1)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "Tool test level did not reach Play");
            yield return null;
        }
        Koboto k = GameManager.Instance.currentLevel.kobotos[0];
        yield return Wait(1f);
        k.AddAttachment(tool);
        Assert.IsTrue(k.HasTool(tool), tool + " attached");
        yield return Wait(0.5f);

        var path = new System.Text.StringBuilder();
        InputManager.Instance.simulatedMove = -1f;
        yield return Hold(k, IntoCornerSeconds, "into corner", path);
        InputManager.Instance.simulatedMove = 0f;
        yield return Hold(k, SettleSeconds, "let go", path);
        float tilt = Tilt(k);
        float before = k.transform.position.z;
        InputManager.Instance.simulatedMove = 1f;
        yield return Hold(k, AwaySeconds, "away", path);
        InputManager.Instance.simulatedMove = 0f;
        float moved = k.transform.position.z - before;

        Debug.Log("CornerTests " + tool + ": tilt after letting go " + tilt.ToString("0") + " deg, moved away "
                  + moved.ToString("0.00") + " m\n" + path);
        Assert.AreEqual(KobotoState.Alive, k.currentState, "creature died");
        Assert.Less(tilt, MaxTilt, "not upright on the floor after letting go in the corner");
        Assert.Greater(moved, MinMove, "did not drive away from the corner");
        yield return new ExitPlayMode();
    }

    // Level 22's snow tree: the branches meet a sloping trunk (with invisible tilted boxes at it),
    // where a creature on double wheels got stuck tipping between branch and trunk. For each branch
    // the creature can reach, it is put on the branch a few metres from the trunk, drives into the
    // trunk, lets go, and must end up on the branch and drive back out.
    [UnityTest]
    public IEnumerator DoubleWheelsLeaveTheSnowTreeTrunk()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        var spec = LevelConverter.Get(22);
        double start = EditorApplication.timeSinceStartup;
        while (AppController.Instance == null || ProgressManager.instance == null)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "AppController did not start");
            yield return null;
        }
        yield return Wait(2f);
        AppController.Instance.PlayTestScene(spec.GameScenePath);
        start = EditorApplication.timeSinceStartup;
        while (GameManager.Instance == null || GameManager.Instance.currentState != EGameState.Play
               || GameManager.Instance.currentLevel == null || GameManager.Instance.currentLevel.kobotos == null
               || GameManager.Instance.currentLevel.kobotos.Count < 1)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, 60f, "Level 22 did not reach Play");
            yield return null;
        }
        Koboto k = GameManager.Instance.currentLevel.kobotos[0];
        yield return Wait(1f);
        k.AddAttachment(EAttachmentType.DoubleWheels);
        Assert.IsTrue(k.HasTool(EAttachmentType.DoubleWheels), "double wheels attached");

        GameObject tree = GameObject.Find("SnowTree");
        Assert.IsNotNull(tree, "no SnowTree in level 22");
        Collider trunk = tree.GetComponent<MeshCollider>();
        float x = k.transform.position.x;
        var report = new System.Text.StringBuilder();
        var failures = new System.Collections.Generic.List<string>();
        int tried = 0;
        foreach (MeshCollider branch in tree.GetComponentsInChildren<MeshCollider>())
        {
            if (branch == trunk) continue;
            Bounds b = branch.bounds;
            float side = Mathf.Sign(b.center.z - trunk.bounds.center.z);
            // The outer end of the branch, then along it towards the trunk until it meets the trunk.
            RaycastHit onBranch;
            Vector3 outer = new Vector3(x, b.max.y + 5f, b.center.z + side * 0.4f * b.extents.z);
            if (!branch.Raycast(new Ray(outer, Vector3.down), out onBranch, 50f)) { report.AppendLine("  " + branch.name + ": not in the creature's plane"); continue; }
            RaycastHit atTrunk;
            Vector3 across = onBranch.point + 1f * Vector3.up;
            if (!Physics.Raycast(across, -side * Vector3.forward, out atTrunk, 50f)) { report.AppendLine("  " + branch.name + ": no trunk found"); continue; }
            string[] approaches = { "drive from 4 m", "drive from the far end", "drop tilted at the trunk" };
            for (int a = 0; a < approaches.Length; a++)
            {
                float fromTrunk = a == 0 ? 4f : a == 1 ? Mathf.Abs(onBranch.point.z - atTrunk.point.z) : 1.2f;
                RaycastHit ground;
                Vector3 above = new Vector3(x, b.max.y + 5f, atTrunk.point.z + side * fromTrunk);
                if (!branch.Raycast(new Ray(above, Vector3.down), out ground, 50f)) { report.AppendLine("  " + branch.name + ", " + approaches[a] + ": no branch there"); continue; }
                tried++;
                Quaternion lean = a == 2 ? Quaternion.AngleAxis(-side * 40f, Vector3.right) : Quaternion.identity;
                k.Body.linearVelocity = Vector3.zero;
                k.Body.angularVelocity = Vector3.zero;
                k.Body.position = ground.point + (a == 2 ? 3f : 1.2f) * Vector3.up;
                k.Body.rotation = lean;
                k.transform.SetPositionAndRotation(k.Body.position, lean);
                if (a != 2) yield return Wait(0.7f);

                var path = new System.Text.StringBuilder();
                InputManager.Instance.simulatedMove = -side;
                yield return Hold(k, a == 1 ? 5f : 3f, "into trunk", path);
                InputManager.Instance.simulatedMove = 0f;
                yield return Hold(k, SettleSeconds, "let go", path);
                RaycastHit under;
                Vector3 floorNormal = branch.Raycast(new Ray(k.transform.position + 3f * Vector3.up, Vector3.down), out under, 10f) ? under.normal : ground.normal;
                float offBranch = Vector3.Angle(k.transform.up, floorNormal);
                float before = k.transform.position.z;
                InputManager.Instance.simulatedMove = side;
                yield return Hold(k, 0.6f, "away", path);
                InputManager.Instance.simulatedMove = 0f;
                float moved = side * (k.transform.position.z - before);
                string line = string.Format("  {0}, {1} (trunk at z={2:0.0}, hit {3}): {4:0} deg off the branch after letting go, moved away {5:0.00} m",
                    branch.name, approaches[a], atTrunk.point.z, atTrunk.collider.name, offBranch, moved);
                report.AppendLine(line);
                Debug.Log("CornerTests snow tree" + line + "\n" + path);
                if (k.currentState != KobotoState.Alive) { failures.Add(line + ", died"); break; }
                if (offBranch >= MaxTilt || moved <= MinMove) failures.Add(line);
            }
            if (k.currentState != KobotoState.Alive) break;
        }
        Debug.Log("CornerTests snow tree, " + tried + " branches:\n" + report);
        Assert.Greater(tried, 0, "no branch reachable:\n" + report);
        Assert.IsEmpty(failures, "stuck at the trunk:\n" + string.Join("\n", failures));
        yield return new ExitPlayMode();
    }

    static float Tilt(Koboto k)
    {
        return Vector3.Angle(k.transform.up, Vector3.up);
    }

    static IEnumerator Hold(Koboto k, float seconds, string phase, System.Text.StringBuilder path)
    {
        FieldInfo sensorsField = typeof(Koboto).GetField("sensors", BindingFlags.NonPublic | BindingFlags.Instance);
        double holdStart = EditorApplication.timeSinceStartup, nextLog = holdStart;
        while (EditorApplication.timeSinceStartup < holdStart + seconds)
        {
            if (EditorApplication.timeSinceStartup >= nextLog)
            {
                nextLog += 0.1;
                KobotoSensor s = sensorsField != null ? sensorsField.GetValue(k) as KobotoSensor : null;
                path.AppendFormat("  {0} t={1:0.0} z={2:0.00} y={3:0.00} tilt={4:0} ground={5} ceiling={6} wheel={7}\n", phase,
                    EditorApplication.timeSinceStartup - holdStart, k.transform.position.z, k.transform.position.y,
                    Vector3.SignedAngle(Vector3.up, k.transform.up, Vector3.right),
                    s != null && s.onGround, s != null && s.onCeiling,
                    s != null ? s.forwardWheelNormal.ToString("0.00") : "?");
            }
            yield return null;
        }
    }

    static IEnumerator Wait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end)
            yield return null;
    }
}
