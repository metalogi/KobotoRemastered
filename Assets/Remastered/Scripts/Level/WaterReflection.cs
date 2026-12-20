using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// On a water plane: draws the listed scenery and every creature mirrored below the water's
// surface, to be seen through the translucent water. Ports the original's ReflectionManager,
// whose copies of the reflected objects (made by its AddReflection tool and, for creatures, by
// Juncore at start) had no material, so modern Unity drew them magenta. Here the reflection
// uses the object's own materials and a true mirror, so rotations reflect correctly. As in the
// original, an object at or under the water, less than hideBelow above it, has no reflection.
// Drawn for each camera as it renders, so every view, game or captured, has the reflections.
public class WaterReflection : MonoBehaviour
{
    public List<Renderer> reflected = new List<Renderer>();
    public bool creatures = true;
    public float hideBelow = 0.2f; // the original's 2 units at its 10x scale

    Level level;
    readonly List<Renderer> parts = new List<Renderer>();
    readonly Dictionary<SkinnedMeshRenderer, Mesh> baked = new Dictionary<SkinnedMeshRenderer, Mesh>();
    readonly Dictionary<SkinnedMeshRenderer, int> bakedFrame = new Dictionary<SkinnedMeshRenderer, int>();

    void OnEnable() { Camera.onPreCull += Draw; }
    void OnDisable() { Camera.onPreCull -= Draw; }

    void Draw(Camera cam)
    {
        if (!Application.isPlaying) return;
        float h = transform.position.y;
        Matrix4x4 mirror = Matrix4x4.Translate(new Vector3(0f, h, 0f)) * Matrix4x4.Scale(new Vector3(1f, -1f, 1f))
                           * Matrix4x4.Translate(new Vector3(0f, -h, 0f));
        foreach (var r in reflected) Draw(r, mirror, h, cam);
        if (!creatures) return;
        if (level == null) level = FindFirstObjectByType<Level>();
        if (level == null || level.kobotos == null) return;
        foreach (var koboto in level.kobotos)
        {
            if (koboto == null) continue;
            koboto.GetComponentsInChildren(false, parts);
            foreach (var r in parts) Draw(r, mirror, h, cam);
        }
    }

    void Draw(Renderer r, Matrix4x4 mirror, float h, Camera cam)
    {
        if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) return;
        if ((cam.cullingMask & (1 << r.gameObject.layer)) == 0) return;
        if (r.transform.position.y < h + hideBelow) return;
        Mesh mesh;
        Matrix4x4 m;
        if (r is SkinnedMeshRenderer skinned)
        {
            if (skinned.sharedMesh == null) return;
            if (!baked.TryGetValue(skinned, out mesh)) baked[skinned] = mesh = new Mesh { name = skinned.name + " reflection" };
            if (!bakedFrame.TryGetValue(skinned, out int frame) || frame != Time.frameCount)
            {
                skinned.BakeMesh(mesh, true);
                bakedFrame[skinned] = Time.frameCount;
            }
            m = mirror * Matrix4x4.TRS(skinned.transform.position, skinned.transform.rotation, Vector3.one);
        }
        else if (r is MeshRenderer)
        {
            var filter = r.GetComponent<MeshFilter>();
            mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null) return;
            m = mirror * r.localToWorldMatrix;
        }
        else return; // lines and particles are not reflected
        var mats = r.sharedMaterials;
        for (int i = 0; i < mesh.subMeshCount && i < mats.Length; i++)
            if (mats[i] != null)
                Graphics.DrawMesh(mesh, m, mats[i], r.gameObject.layer, cam, i, null, ShadowCastingMode.Off, false);
    }

    void OnDestroy()
    {
        foreach (var mesh in baked.Values) Destroy(mesh);
    }
}
