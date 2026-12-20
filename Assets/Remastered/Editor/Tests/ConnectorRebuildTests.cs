using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using L = Kubrik.Legacy;

// Connectors in the converted levels: each saved mesh must be sound (four rows of its point count,
// no point out of line) and match a rebuild (Connectors > Update Selected Connectors), so nothing they
// join has moved since; and rebuilding from the mesh alone (used where a connector's ends are lost)
// must give what rebuilding from its ends does. Opens every converted level; nothing is saved.
// Before the remaster doubled the points, a rebuild from the ends matched the original's saved
// shapes to within 0.0004 of ~200 units.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter ConnectorRebuildTests -testResults <results.xml> -logFile <log>
public class ConnectorRebuildTests
{
    // Of the connector's size; the original's shapes were saved as floats in its units.
    const float Tolerance = 0.002f;

    static string[] Levels()
    {
        return AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Remastered/Scenes" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.Text.RegularExpressions.Regex.IsMatch(p, @"/World\d/Level\d\d\.unity$"))
            .Where(p => System.IO.File.ReadAllText(p).Contains("17ff2182436a741039fe7c6925cf5350"))
            .OrderBy(p => p).ToArray();
    }

    [Test]
    public void ConnectorsAreSoundAndMatchARebuild([ValueSource(nameof(Levels))] string scene)
    {
        EditorSceneManager.OpenScene(scene);
        var report = new System.Text.StringBuilder();
        var failures = new System.Collections.Generic.List<string>();
        int compared = 0;
        foreach (var c in Object.FindObjectsByType<L.Connector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string name = Path(c.transform);
            Mesh saved = c.GetComponent<MeshFilter>() != null ? c.GetComponent<MeshFilter>().sharedMesh : null;
            if (saved == null) { failures.Add(name + ": no mesh"); continue; }
            if (saved.vertexCount == 0 && !UsableEnds(c))
            {
                // Empty in the original too, with no platforms to build from: draws nothing, as before.
                report.AppendLine("  " + name + ": empty, ends lost (as in the original)");
                continue;
            }
            int n = c.splinePrefs != null ? c.splinePrefs.numPoints : 0;
            string sound = Sound(saved, n);
            if (sound != null) failures.Add(name + ": saved mesh " + sound);

            Mesh top, side;
            if (!UpdateConnectors.Build(c.gameObject, out top, out side)) { failures.Add(name + ": not rebuilt"); continue; }
            compared++;
            float size = saved.bounds.size.magnitude;
            string vsSaved = Compare(saved, top, size);
            bool hasEnds = UsableEnds(c);
            string fallback = "-";
            if (hasEnds)
            {
                Mesh fromMesh, fromMeshSide;
                if (!UpdateConnectors.Build(c.gameObject, out fromMesh, out fromMeshSide, true)) fallback = "failed";
                else
                {
                    fallback = Compare(top, fromMesh, size) ?? "same";
                    Object.DestroyImmediate(fromMesh);
                    if (fromMeshSide != null) Object.DestroyImmediate(fromMeshSide);
                }
                if (fallback != "same") failures.Add(name + ": rebuilt from its mesh, not as from its ends: " + fallback);
            }
            if (vsSaved != null) failures.Add(name + ": rebuild differs from the saved mesh: " + vsSaved);
            report.AppendLine(string.Format("  {0} ({1}, {2} points): saved {3}; rebuild {4}; from mesh {5}", name,
                hasEnds ? c.parentLeft.name + " to " + c.parentRight.name : "ends lost", n, sound ?? "sound", vsSaved ?? "same", fallback));
            Object.DestroyImmediate(top);
            if (side != null) Object.DestroyImmediate(side);
        }
        Debug.Log("ConnectorRebuildTests " + scene + ": " + compared + " rebuilt, " + failures.Count + " problems\n" + report);
        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    // Four rows of n points, each row without a step far longer than its others (a point left behind
    // at the origin, as a short row leaves, makes one).
    static string Sound(Mesh m, int n)
    {
        Vector3[] v = m.vertices;
        if (n < 2 || v.Length != 4 * n) return v.Length + " vertices for " + n + " points";
        for (int row = 0; row < 4; row++)
        {
            float total = 0f, longest = 0f;
            for (int k = 1; k < n; k++)
            {
                float step = Vector3.Distance(v[row * n + k - 1], v[row * n + k]);
                total += step;
                longest = Mathf.Max(longest, step);
            }
            if (longest > 3f * total / (n - 1) + 1e-4f) return "row " + row + " has a step of " + longest.ToString("0.0") + " (mean " + (total / (n - 1)).ToString("0.0") + ")";
        }
        return null;
    }

    static string Compare(Mesh a, Mesh b, float size)
    {
        Vector3[] va = a.vertices, vb = b.vertices;
        if (va.Length != vb.Length) return va.Length + " vertices against " + vb.Length;
        float worst = 0f;
        for (int i = 0; i < va.Length; i++) worst = Mathf.Max(worst, Vector3.Distance(va[i], vb[i]));
        return worst > Tolerance * size ? "worst vertex " + worst.ToString("0.000") + " of size " + size.ToString("0.0") : null;
    }

    static bool UsableEnds(L.Connector c)
    {
        return c.parentLeft != null && c.parentRight != null
               && c.parentLeft.GetComponent<MeshFilter>() != null && c.parentRight.GetComponent<MeshFilter>() != null;
    }

    static string Path(Transform t)
    {
        string p = t.name;
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }
}
