Shader "CrazyRepair/DirtMaskBrush"
{
    Properties
    {
        _MainTex ("Current Mask", 2D) = "white" {}
        _BrushUV ("Brush UV (xy)", Vector) = (0.5, 0.5, 0, 0)
        _BrushRadius ("Brush Radius", Range(0.005, 0.5)) = 0.08
        _BrushStrength ("Brush Strength", Range(0.0, 1.0)) = 0.65
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _BrushUV;
            float _BrushRadius;
            float _BrushStrength;

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half prev = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).r;
                float dist = distance(IN.uv, _BrushUV.xy);
                float falloff = smoothstep(_BrushRadius * 0.30, _BrushRadius, dist);
                half target = lerp(prev, (half)falloff, (half)_BrushStrength);
                half result = min(prev, target);
                return half4(result, result, result, 1.0h);
            }
            ENDHLSL
        }
    }
}
