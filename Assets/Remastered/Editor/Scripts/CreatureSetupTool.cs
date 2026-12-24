using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Builds a remastered prefab for every original creature (Stage 4, "creature variants").
//
// Each variant is a copy of Resources/Prefabs/Kobotos/TreeGuy with the original creature's model:
// the mesh, materials and animation of the "anibox" child of Original/Prefabs/Base/<name>, placed
// the way TreeGuy's model is. The original creatures share TreeGuy's Juncore values except mass
// (Poyo and ShoeBox are twice as heavy) and ShoeBox's size (its collision box is about twice
// TreeGuy's), so only those are changed. The face blinks as the original's Anibox made it (FaceBlink).
//
// Menu: Koboto > Creatures > Build Creature Variants, or -executeMethod CreatureSetupTool.BuildAll.
public static class CreatureSetupTool
{
    const string KobotoFolder = "Assets/Remastered/Resources/Prefabs/Kobotos/";
    const string OriginalFolder = "Assets/Original/Prefabs/Base/";

    [MenuItem("Koboto/Creatures/Build Creature Variants")]
    public static void BuildAll()
    {
        string treeGuyPath = KobotoFolder + "TreeGuy.prefab";
        var originalTreeGuy = AssetDatabase.LoadAssetAtPath<GameObject>(OriginalFolder + "TreeGuy.prefab");
        foreach (var pair in KobotoFactory.OriginalNames)
        {
            if (pair.Value == EKobotoType.TreeGuy) continue;
            var original = AssetDatabase.LoadAssetAtPath<GameObject>(OriginalFolder + pair.Key + ".prefab");
            if (original == null)
            {
                Debug.LogError("CreatureSetup: no original prefab " + OriginalFolder + pair.Key);
                continue;
            }
            Build(treeGuyPath, originalTreeGuy, original, pair.Value);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("CreatureSetup: creature variants built");
    }

    static void Build(string treeGuyPath, GameObject originalTreeGuy, GameObject original, EKobotoType type)
    {
        string path = KobotoFolder + type + ".prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(treeGuyPath);
        try
        {
            root.name = type.ToString();
            Transform mainObj = FindDeep(root.transform, "MainObj");
            Transform anibox = original.transform.Find("anibox");
            Transform treeAnibox = originalTreeGuy.transform.Find("anibox");
            if (mainObj == null || anibox == null || treeAnibox == null)
            {
                Debug.LogError("CreatureSetup: " + type + ": model object not found");
                return;
            }

            // Model: the original's mesh, materials and clips.
            var srcFilter = anibox.GetComponent<MeshFilter>();
            var srcRenderer = anibox.GetComponent<MeshRenderer>();
            mainObj.GetComponent<MeshFilter>().sharedMesh = srcFilter.sharedMesh;
            mainObj.GetComponent<MeshRenderer>().sharedMaterials = srcRenderer.sharedMaterials;
            var anim = mainObj.GetComponent<Animation>();
            var srcAnim = anibox.GetComponent<Animation>();
            if (anim != null && srcAnim != null)
            {
                var clips = new List<AnimationClip>();
                foreach (AnimationState s in srcAnim) clips.Add(s.clip);
                var current = new List<string>();
                foreach (AnimationState s in anim) current.Add(s.name);
                foreach (string n in current) anim.RemoveClip(n);
                foreach (var c in clips) if (c != null) anim.AddClip(c, c.name);
                anim.clip = srcAnim.clip;
            }

            AddBlink(mainObj.gameObject, original);

            // Placement: TreeGuy's model transform, adjusted by how this creature's anibox differs
            // from the original TreeGuy's (Poyo is turned, tvBunny is smaller). The anibox position
            // is not copied: only Rushton-Blue's was offset (2.37 down, which sank its feet into the
            // ground), while Yellow and Pink share its mesh and box with no offset.
            Quaternion baseRot = mainObj.localRotation;
            mainObj.localRotation = baseRot * (Quaternion.Inverse(treeAnibox.localRotation) * anibox.localRotation);
            mainObj.localScale = Vector3.Scale(mainObj.localScale, Div(anibox.localScale, treeAnibox.localScale));

            // Body: mass and size from the original rigidbody and collision box.
            var rb = root.GetComponent<Rigidbody>();
            var srcRb = original.GetComponent<Rigidbody>();
            var treeRb = originalTreeGuy.GetComponent<Rigidbody>();
            if (rb != null && srcRb != null && treeRb != null)
                rb.mass *= srcRb.mass / treeRb.mass;

            var srcBox = original.GetComponent<BoxCollider>();
            var treeBox = originalTreeGuy.GetComponent<BoxCollider>();
            if (srcBox != null && treeBox != null && srcBox.size != treeBox.size)
            {
                float k = srcBox.size.y / treeBox.size.y;
                foreach (var box in root.GetComponents<BoxCollider>())
                {
                    box.size = Vector3.Scale(box.size, Div(srcBox.size, treeBox.size));
                    box.center *= k;
                }
                foreach (var cap in root.GetComponents<CapsuleCollider>())
                {
                    cap.radius *= k;
                    cap.height *= k;
                    cap.center *= k;
                }
                // Tools attach further out on a bigger body.
                foreach (var ap in root.GetComponentsInChildren<KobotoAttachPoint>(true))
                    ap.transform.localPosition *= k;
            }

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("CreatureSetup: built " + path + " from " + original.name);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void AddBlink(GameObject model, GameObject original)
    {
        foreach (var old in model.GetComponents<FaceBlink>()) Object.DestroyImmediate(old);
        var face = original.GetComponentInChildren<Kubrik.Legacy.Anibox>(true);
        if (face != null) FaceBlink.Add(model, face.faceimation);
    }

    // Gives the creature prefabs, TreeGuy's too, their blink and changes nothing else in them.
    [MenuItem("Koboto/Creatures/Add Blinking Faces")]
    public static void AddBlinks()
    {
        foreach (var pair in KobotoFactory.OriginalNames)
        {
            var original = AssetDatabase.LoadAssetAtPath<GameObject>(OriginalFolder + pair.Key + ".prefab");
            string path = KobotoFolder + pair.Value + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            Transform mainObj = FindDeep(root.transform, "MainObj");
            if (original == null || mainObj == null) Debug.LogError("CreatureSetup: no original or model for " + pair.Value);
            else
            {
                AddBlink(mainObj.gameObject, original);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("CreatureSetup: " + pair.Value + " blinks: " + (mainObj.GetComponent<FaceBlink>() != null));
            }
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static Vector3 Div(Vector3 a, Vector3 b)
    {
        return new Vector3(b.x != 0 ? a.x / b.x : 1, b.y != 0 ? a.y / b.y : 1, b.z != 0 ? a.z / b.z : 1);
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var r = FindDeep(c, name);
            if (r != null) return r;
        }
        return null;
    }
}
