// Edge and solid pieces of the hand-built land (W1edge, W1Solid, W2edge,
// W2solid). Colour = base texture * detail texture * tint, opaque and unlit.
//
// The original was a fixed-function shader that blended with the base
// texture's alpha. W2Edge.png is imported with "Alpha from Grayscale", so
// that alpha is its grey gradient (65%-96%) and the land came out
// see-through. Its "Queue" tag sat inside the Pass, where Unity ignores it,
// so the blended land was also drawn among the opaque objects. The intent
// was the detail texture, tinted, over the base texture: alpha is ignored.
//
// The detail texture used TexGen ObjectLinear, which Unity no longer
// supports: its coordinates are the object-space x and y, scaled and offset
// by the material's _Detail tiling (0.001 or 0.002).
Shader "ForegroundThing"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _Tint ("TintColor", Color) = (1,1,1,1)
        _Detail ("Detail (object-space XY)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _Detail;
            float4 _Detail_ST;
            fixed4 _Tint;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 detailUV : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.detailUV = v.vertex.xy * _Detail_ST.xy + _Detail_ST.zw;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed3 c = tex2D(_MainTex, i.uv).rgb * tex2D(_Detail, i.detailUV).rgb * _Tint.rgb;
                fixed4 col = fixed4(c, 1);
                UNITY_APPLY_FOG(unity_FogColor, col);
                return col;
            }
            ENDCG
        }
    }
}
