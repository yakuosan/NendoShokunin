// 地面（T-104）。平らな所は草と土、坂は岩。3方向から貼る。大きなまだらで色を少し変える。_Grey で色を抜く。
Shader "Nendo/Terrain"
{
    Properties
    {
        _GrassColor ("Grass", Color) = (0.49, 0.65, 0.3, 1)
        _DirtColor ("Dirt", Color) = (0.55, 0.47, 0.35, 1)
        _RockColor ("Rock", Color) = (0.55, 0.52, 0.48, 1)
        _GroundTex ("Ground Detail", 2D) = "white" {}
        _GroundNormal ("Ground Normal", 2D) = "bump" {}
        _RockTex ("Rock Detail", 2D) = "white" {}
        _RockNormal ("Rock Normal", 2D) = "bump" {}
        _GroundScale ("Ground Tiling", Float) = 0.35
        _RockScale ("Rock Tiling", Float) = 0.9
        _SlopeStart ("Slope Start (normal.y)", Range(0, 1)) = 0.82
        _SlopeEnd ("Slope End", Range(0, 1)) = 0.66
        _Grey ("Grey", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_GroundTex); SAMPLER(sampler_GroundTex);
        TEXTURE2D(_GroundNormal); SAMPLER(sampler_GroundNormal);
        TEXTURE2D(_RockTex); SAMPLER(sampler_RockTex);
        TEXTURE2D(_RockNormal); SAMPLER(sampler_RockNormal);
        CBUFFER_START(UnityPerMaterial)
            float4 _GrassColor, _DirtColor, _RockColor;
            float4 _GroundTex_ST, _GroundNormal_ST, _RockTex_ST, _RockNormal_ST;
            float _GroundScale, _RockScale, _SlopeStart, _SlopeEnd, _Grey;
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

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float fog : TEXCOORD2; };

            V vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float3 TriNormal(TEXTURE2D_PARAM(tex, samp), float3 pos, float3 n, float3 w, float scale)
            {
                float3 tX = UnpackNormal(SAMPLE_TEXTURE2D(tex, samp, pos.zy * scale));
                float3 tY = UnpackNormal(SAMPLE_TEXTURE2D(tex, samp, pos.xz * scale));
                float3 tZ = UnpackNormal(SAMPLE_TEXTURE2D(tex, samp, pos.xy * scale));
                tX = float3(tX.xy + n.zy, abs(tX.z) * n.x);
                tY = float3(tY.xy + n.xz, abs(tY.z) * n.y);
                tZ = float3(tZ.xy + n.xy, abs(tZ.z) * n.z);
                return normalize(tX.zyx * w.x + tY.xzy * w.y + tZ.xyz * w.z);
            }

            float Tri(TEXTURE2D_PARAM(tex, samp), float3 pos, float3 w, float scale)
            {
                return SAMPLE_TEXTURE2D(tex, samp, pos.zy * scale).r * w.x
                     + SAMPLE_TEXTURE2D(tex, samp, pos.xz * scale).r * w.y
                     + SAMPLE_TEXTURE2D(tex, samp, pos.xy * scale).r * w.z;
            }

            float4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 w = pow(abs(n), 4); w /= (w.x + w.y + w.z);
                float rockK = smoothstep(_SlopeStart, _SlopeEnd, n.y);
                // 大きなまだら（草と土）
                float patch = SAMPLE_TEXTURE2D(_GroundTex, sampler_GroundTex, i.positionWS.xz * 0.03).r;
                float3 groundCol = lerp(_DirtColor.rgb, _GrassColor.rgb, smoothstep(0.62, 0.72, patch));
                float gd = Tri(TEXTURE2D_ARGS(_GroundTex, sampler_GroundTex), i.positionWS, w, _GroundScale);
                float rd = Tri(TEXTURE2D_ARGS(_RockTex, sampler_RockTex), i.positionWS, w, _RockScale);
                float3 albedo = lerp(groundCol * gd, _RockColor.rgb * rd, rockK);
                float3 nG = TriNormal(TEXTURE2D_ARGS(_GroundNormal, sampler_GroundNormal), i.positionWS, n, w, _GroundScale);
                float3 nR = TriNormal(TEXTURE2D_ARGS(_RockNormal, sampler_RockNormal), i.positionWS, n, w, _RockScale);
                float3 nW = normalize(lerp(nG, nR, rockK));
                albedo = NendoApplyGrey(albedo, i.positionWS, _Grey, 1);

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.normalWS = nW;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.fogCoord = i.fog;
                input.bakedGI = SampleSH(nW);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.smoothness = lerp(0.08, 0.2, rockK);
                s.occlusion = 1;
                s.alpha = 1;
                s.normalTS = float3(0, 0, 1);
                float4 c = UniversalFragmentPBR(input, s);
                c.rgb = MixFog(c.rgb, i.fog);
                return c;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
