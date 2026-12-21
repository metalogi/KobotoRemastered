// World 3's blended scenery: bamboo, leaves, background trees.
// See SceneryW3Common.cginc: solid part with depth, see-through part without, so the clear areas
// of one plant never hide another behind it.
Shader "SceneryW3"
{
    Properties
    {
        _MainTex ("Base (RGBA)", 2D) = "white" {}
        _Tint ("TintColor", Color) = (1,1,1,1)
        // The original's own fog, unused (see SceneryW3Common.cginc); kept so the materials keep their values.
        _Fog ("FogColor", Color) = (1,1,1,1)
        _FogStart ("FogStart", Float) = 1
        _FogEnd ("FogEnd", Float) = 1000
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragSolid
            #pragma multi_compile_fog
            #include "SceneryW3Common.cginc"
            ENDCG
        }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragClear
            #pragma multi_compile_fog
            #include "SceneryW3Common.cginc"
            ENDCG
        }
    }
}
