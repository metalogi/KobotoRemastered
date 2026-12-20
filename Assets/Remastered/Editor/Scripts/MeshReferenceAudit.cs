using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Finds prefab parts that draw the wrong mesh of their model: a part named after a node of the model
// that draws a different mesh of that model (in the original project the parts were connected to
// the model and took their meshes from it; the values stored in the prefabs were stale). Where the
// model has several nodes of that name, the one whose parents' names match the part's is used.
// Writes one line per part to fix: prefab path, MeshFilter local id, mesh local id, part, mesh names.
//
//   Unity.exe -batchmode -nographics -quit -projectPath <project>
//             -executeMethod MeshReferenceAudit.RunFromCommandLine -out <file> -logFile <log>
public static class MeshReferenceAudit
{
    static readonly string[] Roots = { "Assets/Original/Prefabs", "Assets/Remastered" };

    [MenuItem("Koboto/Tools/Audit Prefab Mesh References")]
    public static void RunFromMenu()
    {
        string report = Audit();
        Debug.Log(report);
    }

    public static void RunFromCommandLine()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-out");
        string report = Audit();
        if (i >= 0 && i + 1 < args.Length)
            File.WriteAllText(args[i + 1], report);
        Debug.Log(report);
    }

    static string Audit()
    {
        var sb = new StringBuilder();
        var modelNodes = new Dictionary<string, List<Transform>>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", Roots))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".prefab")) continue;
            foreach (var mf in AssetDatabase.LoadAllAssetsAtPath(path).OfType<MeshFilter>())
            {
                Mesh mesh = mf.sharedMesh;
                if (mesh == null) continue;
                string modelPath = AssetDatabase.GetAssetPath(mesh);
                if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter)) continue;
                var r = mf.GetComponent<Renderer>();
                if (r != null && !r.enabled) continue; // collision stand-ins keep whatever they had

                List<Transform> nodes;
                if (!modelNodes.TryGetValue(modelPath, out nodes))
                {
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                    nodes = model != null ? model.GetComponentsInChildren<Transform>(true)
                        .Where(t => t.GetComponent<MeshFilter>() != null && t.GetComponent<MeshFilter>().sharedMesh != null).ToList()
                        : new List<Transform>();
                    modelNodes[modelPath] = nodes;
                }
                string name = BaseName(mf.name);
                var named = nodes.Where(t => BaseName(t.name) == name).ToList();
                if (named.Count == 0) continue;
                if (named.Any(t => t.GetComponent<MeshFilter>().sharedMesh == mesh)) continue;
                Transform best = named[0];
                if (named.Count > 1)
                {
                    var ranked = named.Select(t => new { t, score = ParentScore(mf.transform, t) })
                        .OrderByDescending(x => x.score).ToList();
                    if (ranked[0].score == ranked[1].score)
                    {
                        // Duplicate names under same-named parents: take them in order of appearance.
                        var siblings = mf.transform.root.GetComponentsInChildren<MeshFilter>(true)
                            .Where(m => BaseName(m.name) == name).ToList();
                        int index = siblings.IndexOf(mf);
                        var top = ranked.Where(x => x.score == ranked[0].score).Select(x => x.t).ToList();
                        if (index < 0 || index >= top.Count)
                        {
                            sb.AppendLine("AMBIGUOUS\t" + path + "\t" + Path(mf.transform));
                            continue;
                        }
                        best = top[index];
                    }
                    else best = ranked[0].t;
                }
                Mesh target = best.GetComponent<MeshFilter>().sharedMesh;
                string g; long filterId, meshId;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mf, out g, out filterId);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out g, out meshId);
                // Where the part sits as its model node does, the model's mesh fits it as authored.
                Transform pt = mf.transform;
                bool placed = Vector3.Distance(pt.localPosition, best.localPosition) < 0.01f
                              && Quaternion.Angle(pt.localRotation, best.localRotation) < 0.5f
                              && Vector3.Distance(pt.localScale, best.localScale) < 0.001f;
                string where = placed ? "placed as model" : string.Format("moved: pos {0} vs {1}, rot {2} vs {3}, scale {4} vs {5}",
                    pt.localPosition.ToString("0.###"), best.localPosition.ToString("0.###"), pt.localEulerAngles.ToString("0.#"),
                    best.localEulerAngles.ToString("0.#"), pt.localScale.ToString("0.###"), best.localScale.ToString("0.###"));
                sb.AppendLine(string.Join("\t", new[] { "FIX", path, filterId.ToString(), meshId.ToString(), Path(mf.transform),
                    mesh.name + " -> " + target.name, System.IO.Path.GetFileName(modelPath), Path(best), where }));
            }
        }
        return sb.ToString();
    }

    static string BaseName(string n)
    {
        return System.Text.RegularExpressions.Regex.Replace(n.Trim(), @"( \d+|\(Clone\)|\(\d+\))$", "");
    }

    static int ParentScore(Transform part, Transform node)
    {
        int score = 0;
        Transform a = part.parent, b = node.parent;
        while (a != null && b != null && BaseName(a.name) == BaseName(b.name)) { score++; a = a.parent; b = b.parent; }
        return score;
    }

    static string Path(Transform t)
    {
        string p = t.name;
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }
}
