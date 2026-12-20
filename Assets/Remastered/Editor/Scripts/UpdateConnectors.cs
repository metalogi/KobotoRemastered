using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using L = Kubrik.Legacy;

// Connectors are the curved pieces of ground joining two platforms. Their meshes are built from the
// platforms' ends, so after moving a platform its connectors need rebuilding.
//
// Update Selected Connectors: select connectors, or platforms they join (or objects above them),
// and their connectors are rebuilt in place: same object, place in the level, materials and collider,
// new shape. Works for both kinds of connector: the remaster's Connector and the original's data
// (Kubrik.Legacy.Connector), which converted levels keep.
public class UpdateConnectors : ScriptableObject
{
    const string W1BottomMat = "Assets/Original/Local Assets/Models/World/Materials/W1Dark.mat";

    [MenuItem("Connectors/UpdateSelectedConnectors")]
    static void UpdateSelected()
    {
        var targets = new List<GameObject>();
        foreach (Transform sel in Selection.transforms)
        {
            // A connector, or part of one (its side).
            for (Transform t = sel; t != null; t = t.parent)
                if (IsConnector(t.gameObject)) { AddOnce(targets, t.gameObject); break; }
            // Connectors with an end at or under the selection.
            foreach (GameObject c in AllConnectors())
            {
                Transform left, right; int n; float continuity;
                if (!Read(c, out left, out right, out n, out continuity)) continue;
                if ((left != null && left.IsChildOf(sel)) || (right != null && right.IsChildOf(sel)))
                    AddOnce(targets, c);
            }
        }
        if (targets.Count == 0)
        {
            Debug.LogWarning("Update Selected Connectors: select a connector, or a platform a connector joins.");
            return;
        }
        int done = 0;
        foreach (GameObject c in targets)
            if (Rebuild(c)) done++;
        Debug.Log("Update Selected Connectors: rebuilt " + done + " of " + targets.Count + " connector(s).");
    }

    [MenuItem("Connectors/UpdateAllConnectors")]
    static void UpdateAll()
    {
        int done = 0, all = 0;
        foreach (GameObject c in AllConnectors())
        {
            all++;
            if (Rebuild(c)) done++;
        }
        Debug.Log("Update All Connectors: rebuilt " + done + " of " + all + " connector(s).");
    }

    // The original's connectors mostly have 6 points along their curve; the remaster uses twice as
    // many for smoother slopes. The converter applies this; for a level edited by hand, Double Points
    // In Open Scenes does it once (running it again doubles again).
    public const int PointsMultiplier = 2;

    [MenuItem("Connectors/Double Points In Open Scenes")]
    static void DoublePointsInOpenScenes()
    {
        int done, all;
        MultiplyPoints(AllConnectors(), PointsMultiplier, out done, out all);
        Debug.Log("Double Points In Open Scenes: " + done + " of " + all + " connector(s) doubled and rebuilt.");
    }

    // One-off: doubles the points of every connector in the converted levels, rebuilds them and saves.
    //   Unity.exe -batchmode -nographics -quit -projectPath <project>
    //             -executeMethod UpdateConnectors.DoublePointsInConvertedLevelsFromCommandLine -logFile <log>
    public static void DoublePointsInConvertedLevelsFromCommandLine()
    {
        var log = new System.Text.StringBuilder("Double connector points in converted levels:\n");
        foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Remastered/Scenes" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!System.Text.RegularExpressions.Regex.IsMatch(path, @"/World\d/Level\d\d\.unity$")) continue;
            var scene = EditorSceneManager.OpenScene(path);
            int done, all;
            MultiplyPoints(AllConnectors(), PointsMultiplier, out done, out all);
            if (all == 0) continue;
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("  " + path + ": " + done + " of " + all);
        }
        Debug.Log(log);
    }

    // Rebuilds every connector in the converted levels (as they are; no change to their points) and saves.
    //   -executeMethod UpdateConnectors.RebuildConvertedLevelsFromCommandLine
    public static void RebuildConvertedLevelsFromCommandLine()
    {
        var log = new System.Text.StringBuilder("Rebuild connectors in converted levels:\n");
        foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Remastered/Scenes" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!System.Text.RegularExpressions.Regex.IsMatch(path, @"/World\d/Level\d\d\.unity$")) continue;
            var scene = EditorSceneManager.OpenScene(path);
            int done = 0, all = 0;
            foreach (GameObject c in AllConnectors().ToList()) { all++; if (Rebuild(c)) done++; }
            if (all == 0) continue;
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("  " + path + ": " + done + " of " + all);
        }
        Debug.Log(log);
    }

    // Multiplies each connector's point count and rebuilds it. Used by the converter too.
    public static void MultiplyPoints(IEnumerable<GameObject> connectors, int multiplier, out int done, out int all)
    {
        done = all = 0;
        foreach (GameObject c in connectors.ToList())
        {
            all++;
            Transform left, right; int n; float continuity;
            if (!Read(c, out left, out right, out n, out continuity)) continue;
            SetPoints(c, n * multiplier);
            if (Rebuild(c)) done++;
            else SetPoints(c, n); // left as it was
        }
    }

    static void SetPoints(GameObject go, int n)
    {
        var mine = go.GetComponent<Connector>();
        if (mine != null)
        {
            Undo.RecordObject(mine, "Connector Points");
            mine.numPoints = n;
        }
        var old = go.GetComponent<L.Connector>();
        if (old != null)
        {
            Undo.RecordObject(old, "Connector Points");
            if (old.splinePrefs == null) old.splinePrefs = new L.splinePreferences { continuity = 1f };
            old.splinePrefs.numPoints = n;
        }
    }

    [MenuItem("Connectors/AddConnector")]
    static void AddConnector()
    {
        Transform[] Sel = Selection.transforms;

        if (Sel.Length < 2)
        {
            Debug.LogError("Need 2 transforms selected");
            return;
        }
        //sort left/right
        Transform lefty;
        Transform righty;
        if (Sel[0].position.z > Sel[1].position.z)
        {
            lefty = Sel[1];
            righty = Sel[0];
        }
        else
        {
            lefty = Sel[0];
            righty = Sel[1];
        }
        NewConnecter(lefty, righty, 6);
    }

    static void NewConnecter(Transform lt, Transform rt, int n)
    {
        Material botMat = AssetDatabase.LoadAssetAtPath<Material>(W1BottomMat);

        GameObject connector = new GameObject("Connector");
        Undo.RegisterCreatedObjectUndo(connector, "Add Connector");
        Connector conScript = connector.AddComponent<Connector>();
        conScript.SetParentObjs(lt, rt);
        conScript.Init(botMat);
        conScript.UpdateMesh(n);
    }

    static bool IsConnector(GameObject go)
    {
        return go.GetComponent<Connector>() != null || go.GetComponent<L.Connector>() != null;
    }

    static void AddOnce(List<GameObject> list, GameObject go)
    {
        if (!list.Contains(go)) list.Add(go);
    }

    static IEnumerable<GameObject> AllConnectors()
    {
        var seen = new HashSet<GameObject>();
        foreach (var c in Object.FindObjectsByType<Connector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (seen.Add(c.gameObject)) yield return c.gameObject;
        foreach (var c in Object.FindObjectsByType<L.Connector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (seen.Add(c.gameObject)) yield return c.gameObject;
    }

    // The ends, point count and continuity a connector was built with.
    static bool Read(GameObject go, out Transform left, out Transform right, out int n, out float continuity)
    {
        var mine = go.GetComponent<Connector>();
        var old = go.GetComponent<L.Connector>();
        left = mine != null ? mine.parentLeft : old != null ? old.parentLeft : null;
        right = mine != null ? mine.parentRight : old != null ? old.parentRight : null;
        n = mine != null ? mine.numPoints : old != null && old.splinePrefs != null ? old.splinePrefs.numPoints : 0;
        continuity = mine != null ? mine.continuity : old != null && old.splinePrefs != null ? old.splinePrefs.continuity : 1f;
        if (n < 2)
        {
            // Never set: the mesh has four rows of n points.
            var mf = go.GetComponent<MeshFilter>();
            n = mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount >= 8 ? mf.sharedMesh.vertexCount / 4 : 6;
        }
        if (continuity <= 0f) continuity = 1f;
        return mine != null || old != null;
    }

    // Builds the shape in world space on a scratch connector and returns it in the space of this
    // connector and of its side, without changing anything. From the two platforms it joins; where
    // those are lost (or are not platforms), from the connector's own mesh: each row's end points
    // are the edges, and the curve's end tangents are recovered from its inner points.
    internal static bool Build(GameObject go, out Mesh top, out Mesh side, bool fromMeshOnly = false)
    {
        top = side = null;
        Transform left, right; int n; float continuity;
        if (!Read(go, out left, out right, out n, out continuity)) return false;
        bool fromEnds = !fromMeshOnly && left != null && right != null
                        && left.GetComponent<MeshFilter>() != null && right.GetComponent<MeshFilter>() != null;
        Vector3[] leftEdge = null, rightEdge = null;
        Vector3 m0 = Vector3.zero, m1 = Vector3.zero, upLeft = Vector3.up, upRight = Vector3.up;
        if (!fromEnds && !FitFromMesh(go, out leftEdge, out rightEdge, out m0, out m1, out upLeft, out upRight))
        {
            var mf = go.GetComponent<MeshFilter>();
            bool empty = mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0;
            Debug.LogWarning("Connector " + go.name + ": its ends are lost and its mesh " + (empty ? "is empty (it draws nothing)" : "cannot be read") + "; not rebuilt.", go);
            return false;
        }
        var scratch = new GameObject("ConnectorScratch");
        scratch.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            var builder = scratch.AddComponent<Connector>();
            builder.SetParentObjs(fromEnds ? left : null, fromEnds ? right : null);
            builder.continuity = Mathf.Max(1, Mathf.RoundToInt(continuity));
            builder.Init(null);
            if (fromEnds) builder.UpdateMesh(n);
            else builder.BuildFromEdges(n, leftEdge, rightEdge, m0, m1, upLeft, upRight);
            top = new Mesh { name = go.name };
            CopyInto(scratch.GetComponent<MeshFilter>().sharedMesh, top, go.transform);
            Transform scratchSide = scratch.transform.Find("side");
            Transform sideObj = SideOf(go);
            if (scratchSide != null && sideObj != null)
            {
                side = new Mesh { name = go.name + " side" };
                CopyInto(scratchSide.GetComponent<MeshFilter>().sharedMesh, side, sideObj);
            }
            return true;
        }
        finally
        {
            Object.DestroyImmediate(scratch);
        }
    }

    // A connector's mesh is four rows of points along a cubic Hermite curve, the same end tangents
    // for each row. Reads the edges (row ends) and end normals, and fits the tangents to row 0.
    static bool FitFromMesh(GameObject go, out Vector3[] leftEdge, out Vector3[] rightEdge,
                            out Vector3 m0, out Vector3 m1, out Vector3 upLeft, out Vector3 upRight)
    {
        leftEdge = rightEdge = null;
        m0 = m1 = Vector3.zero;
        upLeft = upRight = Vector3.up;
        var mf = go.GetComponent<MeshFilter>();
        Mesh mesh = mf != null ? mf.sharedMesh : null;
        if (mesh == null || mesh.vertexCount < 12 || mesh.vertexCount % 4 != 0) return false;
        int n0 = mesh.vertexCount / 4;
        Vector3[] v = mesh.vertices;
        Vector3[] nrm = mesh.normals;
        for (int i = 0; i < v.Length; i++) v[i] = go.transform.TransformPoint(v[i]);
        leftEdge = new Vector3[4];
        rightEdge = new Vector3[4];
        for (int s = 0; s < 4; s++)
        {
            leftEdge[s] = v[s * n0];
            rightEdge[s] = v[s * n0 + n0 - 1];
        }
        if (nrm.Length == v.Length)
        {
            upLeft = go.transform.TransformDirection(nrm[0]).normalized;
            upRight = go.transform.TransformDirection(nrm[n0 - 1]).normalized;
        }
        // Least squares for m0, m1 in p(t) = h00 p0 + h10 m0 + h01 p1 + h11 m1 over the inner points.
        double a = 0, b = 0, c = 0;
        Vector3 r0 = Vector3.zero, r1 = Vector3.zero;
        Vector3 p0 = leftEdge[0], p1 = rightEdge[0];
        for (int k = 1; k < n0 - 1; k++)
        {
            float t = k / (float)(n0 - 1), t2 = t * t, t3 = t2 * t;
            float h00 = 2 * t3 - 3 * t2 + 1, h10 = t3 - 2 * t2 + t, h01 = -2 * t3 + 3 * t2, h11 = t3 - t2;
            Vector3 r = v[k] - h00 * p0 - h01 * p1;
            a += h10 * h10; b += h10 * h11; c += h11 * h11;
            r0 += h10 * r; r1 += h11 * r;
        }
        double det = a * c - b * b;
        if (System.Math.Abs(det) < 1e-12) return false;
        m0 = (float)(c / det) * r0 - (float)(b / det) * r1;
        m1 = (float)(a / det) * r1 - (float)(b / det) * r0;
        return true;
    }

    static Transform SideOf(GameObject go)
    {
        var legacy = go.GetComponent<L.Connector>();
        Transform s = legacy != null && legacy.side != null ? legacy.side.transform : go.transform.Find("side");
        return s != null && s.GetComponent<MeshFilter>() != null ? s : null;
    }

    // Writes the new shape into this connector's own meshes, so it keeps its place in the level,
    // materials and collider.
    static bool Rebuild(GameObject go)
    {
        Mesh top, side;
        if (!Build(go, out top, out side)) return false;
        var filter = go.GetComponent<MeshFilter>();
        if (filter == null) filter = Undo.AddComponent<MeshFilter>(go);
        Mesh topTarget = Writable(filter, go.name);
        CopyInto(top, topTarget, null);
        var col = go.GetComponent<MeshCollider>();
        if (col != null)
        {
            Undo.RecordObject(col, "Update Connector");
            col.sharedMesh = null;
            col.sharedMesh = topTarget;
        }
        var legacy = go.GetComponent<L.Connector>();
        if (legacy != null)
        {
            Undo.RecordObject(legacy, "Update Connector");
            legacy.CMesh = topTarget;
        }
        Transform sideObj = SideOf(go);
        if (side != null && sideObj != null)
        {
            Mesh sideTarget = Writable(sideObj.GetComponent<MeshFilter>(), go.name + " side");
            CopyInto(side, sideTarget, null);
            if (legacy != null) legacy.sideMesh = sideTarget;
        }
        Object.DestroyImmediate(top);
        if (side != null) Object.DestroyImmediate(side);
        if (go.scene.IsValid()) EditorSceneManager.MarkSceneDirty(go.scene);
        return true;
    }

    // The filter's mesh if it belongs to the scene (it is rewritten in place, so whatever else refers
    // to it follows); otherwise a new mesh, so an asset is never changed.
    static Mesh Writable(MeshFilter filter, string name)
    {
        Mesh m = filter.sharedMesh;
        if (m == null || AssetDatabase.Contains(m))
        {
            m = new Mesh { name = name };
            Undo.RecordObject(filter, "Update Connector");
            filter.sharedMesh = m;
        }
        else
        {
            Undo.RecordObject(m, "Update Connector");
        }
        return m;
    }

    // Copies a mesh, moving it from world space into the given transform's space (none: as it is).
    static void CopyInto(Mesh src, Mesh dst, Transform space)
    {
        Vector3[] v = src.vertices;
        Vector3[] nrm = src.normals;
        if (space != null)
        {
            for (int i = 0; i < v.Length; i++) v[i] = space.InverseTransformPoint(v[i]);
            for (int i = 0; i < nrm.Length; i++) nrm[i] = space.InverseTransformDirection(nrm[i]).normalized;
        }
        dst.Clear();
        dst.vertices = v;
        if (nrm.Length == v.Length) dst.normals = nrm;
        dst.uv = src.uv;
        dst.subMeshCount = src.subMeshCount;
        for (int s = 0; s < src.subMeshCount; s++) dst.SetTriangles(src.GetTriangles(s), s);
        dst.RecalculateBounds();
        if (EditorUtility.IsPersistent(dst) || dst.hideFlags == HideFlags.None) EditorUtility.SetDirty(dst);
    }
}
