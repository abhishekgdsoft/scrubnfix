Shader "CrazyRepair/URP_DirtMaskLit"
{
    Properties
    {
        _CleanColor ("Clean Color", Color) = (0.981, 0.769, 0.050, 1.0)
        _CleanMap ("Clean Texture (Optional)", 2D) = "white" {}
        _CleanSmoothness ("Clean Smoothness", Range(0.0, 1.0)) = 0.62

        _DirtyColor ("Dirty Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _DirtyMap ("Dirty Texture", 2D) = "white" {}
        _DirtySmoothness ("Dirty Smoothness", Range(0.0, 1.0)) = 0.28

        _DirtMask ("Dirt Mask (White=Dirty, Black=Clean)", 2D) = "white" {}
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
            };

            TEXTURE2D(_CleanMap);  SAMPLER(sampler_CleanMap);
            TEXTURE2D(_DirtyMap);  SAMPLER(sampler_DirtyMap);
            TEXTURE2D(_DirtMask);  SAMPLER(sampler_DirtMask);

            CBUFFER_START(UnityPerMaterial)
                half4 _CleanColor;
                float4 _CleanMap_ST;
                half _CleanSmoothness;
                half4 _DirtyColor;
                float4 _DirtyMap_ST;
                half _DirtySmoothness;
                float4 _DirtMask_ST;
                half _Metallic;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = IN.uv;
                OUT.shadowCoord = GetShadowCoord(posInputs);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 cleanAlbedo = SAMPLE_TEXTURE2D(_CleanMap, sampler_CleanMap, TRANSFORM_TEX(IN.uv, _CleanMap)).rgb * _CleanColor.rgb;
                half3 dirtyAlbedo = SAMPLE_TEXTURE2D(_DirtyMap, sampler_DirtyMap, TRANSFORM_TEX(IN.uv, _DirtyMap)).rgb * _DirtyColor.rgb;
                half mask = saturate(SAMPLE_TEXTURE2D(_DirtMask, sampler_DirtMask, TRANSFORM_TEX(IN.uv, _DirtMask)).r);

                half3 albedo = lerp(cleanAlbedo, dirtyAlbedo, mask);
                half smoothness = lerp(_CleanSmoothness, _DirtySmoothness, mask);

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = NormalizeNormalPerPixel(IN.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                inputData.shadowCoord = IN.shadowCoord;
                inputData.bakedGI = SampleSH(inputData.normalWS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = _Metallic;
                surfaceData.smoothness = smoothness;
                surfaceData.alpha = 1.0h;
                surfaceData.occlusion = 1.0h;

                return UniversalFragmentPBR(inputData, surfaceData);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
