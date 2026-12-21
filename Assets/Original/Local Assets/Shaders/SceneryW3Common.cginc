// Shared by World 3's blended scenery shaders (SceneryW3, SceneryW3+1, w3_4): colour and alpha
// = texture * tint, blended.
//
// The originals were one fixed-function pass that blended and also wrote depth over the whole
// quad, so a plant drawn first hid the parts of a plant behind it that showed through its clear
// areas (the overlapping bamboos). The order transparent objects draw in decides when that shows,
// and it differs from Unity 4's. Now each draws twice: its solid part (alpha 0.5 and over) writing
// depth, as before, then its see-through part without, so a clear area never hides anything.
// Fog is the scene's, as Unity applied it to the fixed-function originals (their own fog colours
// and ranges were already ignored; World 3's levels have fog off).
#ifndef SCENERY_W3_COMMON
#define SCENERY_W3_COMMON

#include "UnityCG.cginc"

sampler2D _MainTex;
float4 _MainTex_ST;
fixed4 _Tint;

struct v2f
{
    float4 pos : SV_POSITION;
    float2 uv : TEXCOORD0;
    UNITY_FOG_COORDS(1)
};

v2f vert (appdata_base v)
{
    v2f o;
    o.pos = UnityObjectToClipPos(v.vertex);
    o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
    UNITY_TRANSFER_FOG(o, o.pos);
    return o;
}

fixed4 shade (v2f i)
{
    fixed4 col = tex2D(_MainTex, i.uv) * _Tint;
    UNITY_APPLY_FOG(i.fogCoord, col);
    return col;
}

// The solid part: drawn with depth.
fixed4 fragSolid (v2f i) : SV_Target
{
    fixed4 col = shade(i);
    clip(col.a - 0.5);
    return col;
}

// The see-through part: drawn without depth.
fixed4 fragClear (v2f i) : SV_Target
{
    fixed4 col = shade(i);
    clip(0.5 - col.a);
    return col;
}

#endif
