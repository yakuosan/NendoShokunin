// 水（T-104）。半透明。さざなみ（凹凸を2枚ずらして流す）と、浅い角度で空を映す。_Grey で色を抜く。
Shader "Nendo/Water"
{
    Properties
    {
        _ShallowColor ("Color", Color) = (0.25, 0.5, 0.6, 0.75)
        _SkyColor ("Sky Reflection", Color) = (0.75, 0.86, 0.95, 1)
        _NormalTex ("Ripples", 2D) = "bump" {}
        _Scale ("Tiling", Float) = 0.5
        _Flow ("Flow (xy, zw)", Vector) = (0.05, 0.02, -0.03, 0.04)
        _Grey ("Grey", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Art/Shaders/NendoColor.hlsl"
            TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor, _SkyColor, _NormalTex_ST, _Flow;
                float _Scale, _Grey;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float fog : TEXCOORD1; };
            V vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                float2 uv = i.positionWS.xz * _Scale;
                float3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv + _Time.y * _Flow.xy));
                float3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv * 1.7 + _Time.y * _Flow.zw));
                float3 n = normalize(float3(n1.xy + n2.xy, 1).xzy);
                float3 vd = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float fres = pow(1 - saturate(dot(n, vd)), 4);
                Light L = GetMainLight();
                float spec = pow(saturate(dot(reflect(-L.direction, n), vd)), 120) * 2;
                float3 c = lerp(_ShallowColor.rgb * (SampleSH(n) + L.color * 0.6), _SkyColor.rgb, fres) + L.color * spec;
                c = NendoApplyGrey(c, i.positionWS, _Grey, 1);
                c = MixFog(c, i.fog);
                return float4(c, lerp(_ShallowColor.a, 1, fres));
            }
            ENDHLSL
        }
    }
}
