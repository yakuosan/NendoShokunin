// 葉と草（T-104）。透けるところは切り抜く。両面を描く。風で先が揺れる。_Grey で色を抜く。
// 影のパスは URP の Lit から借りる（_BaseMap と _Cutoff を同じ名前で持つので、切り抜いた形の影になる）。
Shader "Nendo/Foliage"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _BaseMap ("Leaves (alpha)", 2D) = "white" {}
        _Cutoff ("Cutoff", Range(0, 1)) = 0.45
        _Wind ("Wind", Range(0, 0.3)) = 0.06
        _Grey ("Grey", Range(0, 1)) = 0
        _Translucency ("Back Light", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float _Cutoff;
            float _Wind;
            float _Grey;
            float _Translucency;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Art/Shaders/NendoColor.hlsl"

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };

            V vert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                float3 pw = TransformObjectToWorld(v.positionOS.xyz);
                // 風：高い所ほど、ゆっくり大きく揺れる
                float h = saturate(v.positionOS.y * 0.6 + v.uv.y * 0.5);
                float ph = pw.x * 0.35 + pw.z * 0.27;
                pw.xz += float2(sin(_Time.y * 1.7 + ph), cos(_Time.y * 1.3 + ph * 1.3)) * _Wind * h;
                o.positionWS = pw;
                o.positionCS = TransformWorldToHClip(pw);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(tex.a - _Cutoff);
                float3 n = normalize(i.normalWS);
                float3 albedo = _BaseColor.rgb * tex.rgb;
                albedo = NendoApplyGrey(albedo, i.positionWS, _Grey, 1);
                Light L = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = saturate(dot(n, L.direction)) * 0.8 + 0.2;          // やわらかい光
                float back = saturate(dot(-n, L.direction)) * _Translucency;    // 葉の裏から透ける光
                float3 c = albedo * (SampleSH(n) + L.color * (ndl + back) * L.shadowAttenuation);
                c = MixFog(c, i.fog);
                return float4(c, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
