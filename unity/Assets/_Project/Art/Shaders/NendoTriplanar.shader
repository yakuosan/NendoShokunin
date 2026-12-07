// ねんど職人の質感（T-101、設計 8.1）。
// 3方向から、つなぎ目のない模様（濃淡＋凹凸）を貼る。モデルごとのテクスチャがいらない。
// 粘土の住人・敵・道具は「物の向き」で貼る（動いても模様がずれない）。地面や家は「世界の向き」で貼る。
// _Grey で色を抜く（色を奪われた地方、R-ART-02）。
Shader "Nendo/Triplanar"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _DetailTex ("Detail (gray)", 2D) = "white" {}
        _NormalTex ("Normal", 2D) = "bump" {}
        _Scale ("Tiling per meter", Float) = 1
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1
        _DetailStrength ("Detail Strength", Range(0, 1)) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _ObjectSpace ("Object Space (0/1)", Float) = 0
        _Grey ("Grey (0=color, 1=grey)", Range(0, 1)) = 0
        _EmissionColor ("Emission", Color) = (0,0,0,0)
        _WorldGrey ("Affected by grey world (0/1)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);
        TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _DetailTex_ST;
            float4 _NormalTex_ST;
            float _Scale;
            float _NormalStrength;
            float _DetailStrength;
            float _Smoothness;
            float _ObjectSpace;
            float _Grey;
            float4 _EmissionColor;
        float _WorldGrey;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Art/Shaders/NendoColor.hlsl"



            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.normalOS = v.normalOS;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 nW = normalize(i.normalWS);
                // 模様を貼る座標と向き（物の向き か 世界の向き）
                float3 pos = lerp(i.positionWS, i.positionOS, _ObjectSpace);
                float3 n = normalize(lerp(nW, normalize(i.normalOS), _ObjectSpace));
                float3 w = pow(abs(n), 4);
                w /= (w.x + w.y + w.z);
                float2 uvX = pos.zy * _Scale, uvY = pos.xz * _Scale, uvZ = pos.xy * _Scale;

                float dX = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, uvX).r;
                float dY = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, uvY).r;
                float dZ = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, uvZ).r;
                float detail = lerp(1, dX * w.x + dY * w.y + dZ * w.z, _DetailStrength);

                // 凹凸（whiteout でまぜる）
                float3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uvX), _NormalStrength);
                float3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uvY), _NormalStrength);
                float3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uvZ), _NormalStrength);
                tX = float3(tX.xy + n.zy, abs(tX.z) * n.x);
                tY = float3(tY.xy + n.xz, abs(tY.z) * n.y);
                tZ = float3(tZ.xy + n.xy, abs(tZ.z) * n.z);
                float3 nB = normalize(tX.zyx * w.x + tY.xzy * w.y + tZ.xyz * w.z);
                float3 normalWS = _ObjectSpace > 0.5 ? normalize(TransformObjectToWorldNormal(nB)) : nB;

                float3 albedo = NendoApplyGrey(_BaseColor.rgb * detail, i.positionWS, _Grey, _WorldGrey);

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.normalWS = normalWS;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.fogCoord = i.fog;
                input.bakedGI = SampleSH(normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = 0;
                s.specular = 0;
                s.smoothness = _Smoothness;
                s.occlusion = 1;
                s.emission = _EmissionColor.rgb;
                s.alpha = 1;
                s.normalTS = float3(0, 0, 1);

                float4 c = UniversalFragmentPBR(input, s);
                c.rgb = MixFog(c.rgb, i.fog);
                return c;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex dv
            #pragma fragment df
            struct A { float4 p : POSITION; };
            float4 dv(A v) : SV_POSITION { return TransformObjectToHClip(v.p.xyz); }
            half df() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
