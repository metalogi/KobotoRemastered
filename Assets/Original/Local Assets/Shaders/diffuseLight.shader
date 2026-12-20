// The original game's DiffuseAmb: lit per vertex by every light as the fixed-function pipeline lit it
// (Unity's own conversion of the original pass, kept to the letter), plus the main light's shadows.
// The original fixed-function pass could not be shadowed. This one runs in the forward base pass,
// where shadows are available; VertexLightGlobals hands it the lights other than the main one.
// Where nothing is in shadow it draws exactly what the original did.
Shader "DiffuseAmb" {
    Properties {
    	_Color ("Main Color", Color) = (1,1,1,1)
    	_Ambient ("Ambient Color", Color) = (1,1,1,1)
    	_MainTex ("Base (RGBA)", 2D) = "white" { }
    }
    SubShader {
        Pass {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #define USING_FOG (defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2))

            half4 _Ambient;
            half4 _Color;
            float4 _MainTex_ST;
            sampler2D _MainTex;
            fixed4 _LightColor0;
            float4 _VLPos[8];
            float4 _VLColor[8];
            float4 _VLAtten[8];
            int _VLCount;

            // One light, as the fixed-function pipeline lit a vertex (Unity's own conversion of it).
            half3 OneLight(half3 dirToLight, half att, half3 n, half3 lightColor)
            {
                half NdotL = max(dot(n, dirToLight), 0.0);
                return min(NdotL * _Color.rgb * lightColor * att * 0.5, 1.0);
            }

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 lit : COLOR0;      // with the main light
                fixed4 shaded : COLOR1;   // without it, for where its shadow falls
                #if USING_FOG
                    fixed fog : TEXCOORD1;
                #endif
                SHADOW_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                half3 n = UnityObjectToWorldNormal(v.normal);
                half3 rest = _Ambient.rgb * glstate_lightmodel_ambient.rgb;
                for (int i = 0; i < _VLCount; i++)
                {
                    float3 toLight = _VLPos[i].xyz - worldPos * _VLPos[i].w;
                    half att = 1.0;
                    if (_VLPos[i].w != 0)
                    {
                        float distSqr = dot(toLight, toLight);
                        att /= (1.0 + _VLAtten[i].z * distSqr);
                        if (distSqr > _VLAtten[i].w) att = 0.0;
                        toLight *= rsqrt(max(distSqr, 0.000001));
                    }
                    else if (dot(toLight, _WorldSpaceLightPos0.xyz) > 0.9999 && distance(_VLColor[i].rgb, _LightColor0.rgb) < 0.002)
                        continue; // the main light, added below
                    rest += OneLight(toLight, att, n, _VLColor[i].rgb);
                }
                half3 main = OneLight(_WorldSpaceLightPos0.xyz, 1.0, n, _LightColor0.rgb);
                o.lit = saturate(half4(rest + main, 1));
                o.shaded = saturate(half4(rest, 1));
                o.uv = v.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                #if USING_FOG
                    float fogCoord = length(UnityObjectToViewPos(v.vertex));
                    UNITY_CALC_FOG_FACTOR_RAW(fogCoord);
                    o.fog = saturate(unityFogFactor);
                #endif
                o.pos = UnityObjectToClipPos(v.vertex);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                fixed3 light = lerp(i.shaded.rgb, i.lit.rgb, SHADOW_ATTENUATION(i));
                fixed4 col;
                col.rgb = tex.rgb * light * 4;
                col.a = tex.a;
                #if USING_FOG
                    col.rgb = lerp(unity_FogColor.rgb, col.rgb, i.fog);
                #endif
                return col;
            }
            ENDCG
        }
    }
    Fallback "Legacy Shaders/VertexLit"
}
