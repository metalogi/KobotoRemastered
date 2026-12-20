using UnityEngine;

// The original game's DiffuseAmb shader (World 2 and 3 ground and dirt, Poyos, tokens and more) was
// fixed-function: lit per vertex by every light, and so never shadowed. The remastered version lights
// the same way in Unity's forward pass, where the main light's shadows fall on it; that pass is given
// only the main light, so this hands it the rest before each camera renders.
public static class VertexLightGlobals
{
    const int Max = 8;
    static readonly Vector4[] positions = new Vector4[Max];
    static readonly Vector4[] colors = new Vector4[Max];
    static readonly Vector4[] attens = new Vector4[Max];
    static readonly int PosId = Shader.PropertyToID("_VLPos");
    static readonly int ColorId = Shader.PropertyToID("_VLColor");
    static readonly int AttenId = Shader.PropertyToID("_VLAtten");
    static readonly int CountId = Shader.PropertyToID("_VLCount");
    static bool hooked;
    static int frame = -1;

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        if (hooked) return;
        hooked = true;
        Camera.onPreRender += cam => Upload();
    }

    static void Upload()
    {
        if (frame == Time.frameCount && Application.isPlaying) return;
        frame = Time.frameCount;
        int n = 0;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (n == Max) break;
            if (!l.isActiveAndEnabled || l.intensity <= 0f) continue;
            Color c = QualitySettings.activeColorSpace == ColorSpace.Linear ? l.color.linear * l.intensity : l.color * l.intensity;
            if (l.type == LightType.Directional)
            {
                positions[n] = -l.transform.forward;
                attens[n] = Vector4.zero;
            }
            else if (l.type == LightType.Point)
            {
                Vector3 p = l.transform.position;
                positions[n] = new Vector4(p.x, p.y, p.z, 1f);
                attens[n] = new Vector4(0f, 0f, 25f / (l.range * l.range), l.range * l.range);
            }
            else continue;
            colors[n] = c;
            n++;
        }
        Shader.SetGlobalVectorArray(PosId, positions);
        Shader.SetGlobalVectorArray(ColorId, colors);
        Shader.SetGlobalVectorArray(AttenId, attens);
        Shader.SetGlobalInt(CountId, n);
    }
}
