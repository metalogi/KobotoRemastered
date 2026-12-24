// The far hills of World 1 and the far scenery of World 3, drawn before the clouds.
// See SceneryW3Common.cginc: solid part with depth, see-through part without, so the clear sky
// above the hills never hides a cloud behind them.
Shader "w3_2"
{
    Properties
    {
        _MainTex ("Base (RGBA)", 2D) = "white" {}
        _alphTest ("Alpha Test", Range (0, 1)) = 0.5
        _Tint ("TintColor", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue" = "Background+2" }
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
