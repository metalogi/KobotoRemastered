// A sky card far behind the level (W2background_2A 1, level 33's sea backdrop). Colour and alpha
// = texture * tint, blended, drawn first.
//
// The original was a fixed-function shader with its own linear fog: colour _sceneFog (set by the
// original CameraManager to the camera's background colour) from _FogStart to _FogEnd (300000 to
// 400000 on its material, so no fog at all). Unity now ignores a shader's own fog range and uses
// the scene's (0 to 300, grey), which turned the whole sky fog grey. This applies the material's
// range as the original did.
Shader "SceneryBG"
{
    Properties
    {
        _MainTex ("Base (RGBA)", 2D) = "white" {}
        _alphTest ("Alpha Test", Range (0, 1)) = 0.5
        _Tint ("TintColor", Color) = (1,1,1,1)
        _FogStart ("FogStart", Float) = 1
        _FogEnd ("FogEnd", Float) = 1000
    }
    SubShader
    {
        Tags { "Queue" = "Background" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Tint;
            float _FogStart, _FogEnd;
            fixed4 _sceneFog;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fog : TEXCOORD1;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                float dist = length(UnityObjectToViewPos(v.vertex));
                o.fog = saturate((_FogEnd - dist) / max(_FogEnd - _FogStart, 0.0001));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 col = tex2D(_MainTex, i.uv) * _Tint;
                col.rgb = lerp(_sceneFog.rgb, col.rgb, i.fog);
                return col;
            }
            ENDCG
        }
    }
}
