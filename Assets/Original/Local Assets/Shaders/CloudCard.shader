// The drifting clouds: flat cards that overlap one another as they pass.
// They used w3_2 and SplashScreenBG, fixed-function shaders that wrote depth over the whole card,
// so the clear corners of a cloud drawn first cut holes in the clouds behind it. Here the solid part
// draws with depth and the see-through edge without (see SceneryW3Common.cginc).
// CloudLayers gives each cloud its own place in the queue, farthest first.
Shader "CloudCard"
{
    Properties
    {
        _MainTex ("Base (RGBA)", 2D) = "white" {}
        _Tint ("TintColor", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue" = "Background+3" }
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
