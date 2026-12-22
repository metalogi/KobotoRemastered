using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Draws the wavy lines between the creatures and a magnet (MagnetControls). The waves run towards the
// magnet, fading in from nothing at the creature, and are taller for a stronger pull.
[RequireComponent(typeof(CanvasRenderer))]
public class MagnetWaves : MaskableGraphic {

    // HUD units (the canvas is 2208 wide).
    const float height = 16f;
    const float length = 94f;
    const float width = 9f;
    const float softEdge = 2f;
    const float step = 9f;
    const float wavesPerSecond = 3f;

    struct Line {
        public Vector2 from, to;
    }

    readonly List<Line> lines = new List<Line>();

    public static MagnetWaves Create(Transform parent) {
        var obj = new GameObject("Waves", typeof(RectTransform));
        obj.layer = parent.gameObject.layer;
        obj.transform.SetParent(parent, false);
        var waves = obj.AddComponent<MagnetWaves>();
        waves.raycastTarget = false;
        waves.color = new Color(1f, 0.89f, 0.48f, 0.95f);
        return waves;
    }

    public void Clear() {
        if (lines.Count == 0) return;
        lines.Clear();
        SetVerticesDirty();
    }

    // From a creature to the magnet, measured from the middle of the screen.
    public void Add(Vector2 from, Vector2 to) {
        lines.Add(new Line { from = from, to = to });
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh) {
        mesh.Clear();
        foreach (Line line in lines) Draw(mesh, line);
    }

    void Draw(VertexHelper mesh, Line line) {
        Vector2 along = line.to - line.from;
        float distance = along.magnitude;
        if (distance < step) return;
        along /= distance;
        Vector2 across = new Vector2(-along.y, along.x);
        // The levels' usual strength (0.5) gives the normal height.
        float tall = height * Mathf.Lerp(0.6f, 1.4f, TouchSettings.Strength);
        float phase = Mathf.Repeat(Time.time * wavesPerSecond, 1f);

        int count = Mathf.CeilToInt(distance / step);
        Color32 clear = new Color(color.r, color.g, color.b, 0f);
        int first = mesh.currentVertCount;
        for (int i = 0; i <= count; i++) {
            float s = distance * i / count;
            float a = 2f * Mathf.PI * (s / length - phase);
            float flat = Mathf.Clamp01(Mathf.Min(s, distance - s) / length); // straight at both ends
            Vector2 p = line.from + along * s + across * (tall * flat * Mathf.Sin(a));
            float slope = tall * flat * Mathf.Cos(a) * 2f * Mathf.PI / length;
            Color32 solid = new Color(color.r, color.g, color.b, color.a * s / distance);
            Vector2 normal = (across - along * slope).normalized;
            mesh.AddVert(p + normal * (width * 0.5f + softEdge), clear, Vector2.zero);
            mesh.AddVert(p + normal * (width * 0.5f), solid, Vector2.zero);
            mesh.AddVert(p - normal * (width * 0.5f), solid, Vector2.zero);
            mesh.AddVert(p - normal * (width * 0.5f + softEdge), clear, Vector2.zero);
            if (i == 0) continue;
            int v = first + (i - 1) * 4;
            for (int k = v; k < v + 3; k++) {
                mesh.AddTriangle(k, k + 1, k + 5);
                mesh.AddTriangle(k, k + 5, k + 4);
            }
        }
    }
}
