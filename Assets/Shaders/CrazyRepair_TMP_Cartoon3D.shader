Shader "CrazyRepair/TMP Cartoon 3D"
{
	Properties
	{
		_FaceTex			("Face Texture", 2D) = "white" {}
		_FaceUVSpeedX		("Face UV Speed X", Range(-5, 5)) = 0.0
		_FaceUVSpeedY		("Face UV Speed Y", Range(-5, 5)) = 0.0
		_FaceColor		    ("Face Color", Color) = (1,1,1,1)
		_FaceDilate			("Face Dilate", Range(-1,1)) = 0.04

		_OutlineColor	    ("Outline Color", Color) = (0.09,0.04,0.02,1)
		_OutlineTex			("Outline Texture", 2D) = "white" {}
		_OutlineUVSpeedX	("Outline UV Speed X", Range(-5, 5)) = 0.0
		_OutlineUVSpeedY	("Outline UV Speed Y", Range(-5, 5)) = 0.0
		_OutlineWidth		("Outline Thickness", Range(0, 1)) = 0.34
		_OutlineSoftness	("Outline Softness", Range(0,1)) = 0.0

		_ExtrudeColor		("3D Extrude Color", Color) = (0.55,0.22,0.02,1)
		_ExtrudeOffsetX		("Extrude Offset X", Range(-2, 2)) = 0.0
		_ExtrudeOffsetY		("Extrude Offset Y", Range(-2, 2)) = -0.45
		_ExtrudeDilate		("Extrude Dilate", Range(-1, 1)) = 0.08
		_ExtrudeRimDark		("Extrude Outer Rim Darkening", Range(0, 1)) = 0.65

		_Bevel				("Bevel", Range(0,1)) = 0.45
		_BevelOffset		("Bevel Offset", Range(-0.5,0.5)) = -0.04
		_BevelWidth			("Bevel Width", Range(-0.5,0.5)) = 0.16
		_BevelClamp			("Bevel Clamp", Range(0,1)) = 0.0
		_BevelRoundness		("Bevel Roundness", Range(0,1)) = 0.85

		_LightAngle			("Light Angle", Range(0.0, 6.2831853)) = 2.85
		_SpecularColor	    ("Specular", Color) = (1,1,1,1)
		_SpecularPower		("Specular Power", Range(0,4)) = 1.6
		_Reflectivity		("Reflectivity", Range(1.0,20.0)) = 8.0
		_Diffuse			("Diffuse", Range(0,1)) = 0.22
		_Ambient			("Ambient", Range(0,1)) = 0.72
		_GlossStrength		("Top Gloss Highlight", Range(0,2)) = 0.55
		_GlossThreshold		("Top Gloss Normal Bias", Range(-0.5,0.8)) = 0.15

		_UnderlayColor	    ("Drop Shadow Color", Color) = (0,0,0,0.55)
		_UnderlayOffsetX	("Shadow Offset X", Range(-2,2)) = 0.0
		_UnderlayOffsetY	("Shadow Offset Y", Range(-2,2)) = -0.78
		_UnderlayDilate		("Shadow Dilate", Range(-1,1)) = 0.18
		_UnderlaySoftness	("Shadow Softness", Range(0,1)) = 0.28

		_GlowColor		    ("Glow Color", Color) = (0, 1, 0, 0.5)
		_GlowOffset			("Glow Offset", Range(-1,1)) = 0
		_GlowInner			("Glow Inner", Range(0,1)) = 0.05
		_GlowOuter			("Glow Outer", Range(0,1)) = 0.05
		_GlowPower			("Glow Falloff", Range(1, 0)) = 0.75

		_WeightNormal		("Weight Normal", float) = 0
		_WeightBold			("Weight Bold", float) = 0.5

		_ShaderFlags		("Flags", float) = 0
		_ScaleRatioA		("Scale RatioA", float) = 1
		_ScaleRatioB		("Scale RatioB", float) = 1
		_ScaleRatioC		("Scale RatioC", float) = 1

		_MainTex			("Font Atlas", 2D) = "white" {}
		_TextureWidth		("Texture Width", float) = 1024
		_TextureHeight		("Texture Height", float) = 1024
		_GradientScale		("Gradient Scale", float) = 25.0
		_ScaleX				("Scale X", float) = 1.0
		_ScaleY				("Scale Y", float) = 1.0
		_PerspectiveFilter	("Perspective Correction", Range(0, 1)) = 0.875
		_Sharpness			("Sharpness", Range(-1,1)) = 0.1

		_VertexOffsetX		("Vertex OffsetX", float) = 0
		_VertexOffsetY		("Vertex OffsetY", float) = 0

		_MaskCoord			("Mask Coordinates", vector) = (0, 0, 32767, 32767)
		_ClipRect			("Clip Rect", vector) = (-32767, -32767, 32767, 32767)
		_MaskSoftnessX		("Mask SoftnessX", float) = 0
		_MaskSoftnessY		("Mask SoftnessY", float) = 0

		_StencilComp		("Stencil Comparison", Float) = 8
		_Stencil			("Stencil ID", Float) = 0
		_StencilOp			("Stencil Operation", Float) = 0
		_StencilReadMask	("Stencil Read Mask", Float) = 255
		_StencilWriteMask	("Stencil Write Mask", Float) = 255

		_CullMode			("Cull Mode", Float) = 0
		_ColorMask			("Color Mask", Float) = 15

		_BumpMap 			("Normal map", 2D) = "bump" {}
		_BumpOutline		("Bump Outline", Range(0,1)) = 0
		_BumpFace			("Bump Face", Range(0,1)) = 0
		_ReflectFaceColor	("Reflection Color", Color) = (0,0,0,1)
		_ReflectOutlineColor("Reflection Color", Color) = (0,0,0,1)
		_Cube 				("Reflection Cubemap", Cube) = "black" {}
		_EnvMatrixRotation	("Texture Rotation", vector) = (0, 0, 0, 0)
	}

	SubShader
	{
		Tags
		{
			"Queue"="Transparent"
			"IgnoreProjector"="True"
			"RenderType"="Transparent"
		}

		Stencil
		{
			Ref [_Stencil]
			Comp [_StencilComp]
			Pass [_StencilOp]
			ReadMask [_StencilReadMask]
			WriteMask [_StencilWriteMask]
		}

		Cull [_CullMode]
		ZWrite Off
		Lighting Off
		Fog { Mode Off }
		ZTest [unity_GUIZTestMode]
		Blend One OneMinusSrcAlpha
		ColorMask [_ColorMask]

		Pass
		{
			CGPROGRAM
			#pragma target 3.0
			#pragma vertex VertShader
			#pragma fragment PixShader
			#pragma shader_feature __ BEVEL_ON
			#pragma shader_feature __ UNDERLAY_ON
			#pragma shader_feature __ EXTRUDE_ON

			#pragma multi_compile __ UNITY_UI_CLIP_RECT
			#pragma multi_compile __ UNITY_UI_ALPHACLIP

			#include "UnityCG.cginc"
			#include "UnityUI.cginc"
			#include "Assets/TextMesh Pro/Shaders/TMPro_Properties.cginc"
			#include "Assets/TextMesh Pro/Shaders/TMPro.cginc"

			uniform fixed4 _ExtrudeColor;
			uniform float _ExtrudeOffsetX;
			uniform float _ExtrudeOffsetY;
			uniform float _ExtrudeDilate;
			uniform float _ExtrudeRimDark;
			uniform float _GlossStrength;
			uniform float _GlossThreshold;

			struct vertex_t
			{
				UNITY_VERTEX_INPUT_INSTANCE_ID
				float4 position : POSITION;
				float3 normal : NORMAL;
				fixed4 color : COLOR;
				float4 texcoord0 : TEXCOORD0;
				float2 texcoord1 : TEXCOORD1;
			};

			struct pixel_t
			{
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
				float4 position : SV_POSITION;
				fixed4 color : COLOR;
				float2 atlas : TEXCOORD0;
				float4 param : TEXCOORD1;		// alphaClip, scale, bias, weight
				float4 mask : TEXCOORD2;
				float3 viewDir : TEXCOORD3;
				float4 shadowUV : TEXCOORD4;	// u, v, scale, bias
				float4 extrudeData : TEXCOORD5; // offsetStepX, offsetStepY, extrudeScale, extrudeBias
				float4 textures : TEXCOORD6;
			};

			float4 _FaceTex_ST;
			float4 _OutlineTex_ST;
			float _UIMaskSoftnessX;
			float _UIMaskSoftnessY;
			int _UIVertexColorAlwaysGammaSpace;

			pixel_t VertShader(vertex_t input)
			{
				pixel_t output;
				UNITY_INITIALIZE_OUTPUT(pixel_t, output);
				UNITY_SETUP_INSTANCE_ID(input);
				UNITY_TRANSFER_INSTANCE_ID(input, output);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

				float bold = step(input.texcoord0.w, 0);

				float4 vert = input.position;
				vert.x += _VertexOffsetX;
				vert.y += _VertexOffsetY;
				float4 vPosition = UnityObjectToClipPos(vert);

				float2 pixelSize = vPosition.w;
				pixelSize /= float2(_ScaleX, _ScaleY) * abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
				float scale = rsqrt(dot(pixelSize, pixelSize));
				scale *= abs(input.texcoord0.w) * _GradientScale * (_Sharpness + 1);
				if (UNITY_MATRIX_P[3][3] == 0)
					scale = lerp(abs(scale) * (1 - _PerspectiveFilter), scale, abs(dot(UnityObjectToWorldNormal(input.normal.xyz), normalize(WorldSpaceViewDir(vert)))));

				float weight = lerp(_WeightNormal, _WeightBold, bold) / 4.0;
				weight = (weight + _FaceDilate) * _ScaleRatioA * 0.5;

				float bias = (0.5 - weight) + (0.5 / scale);
				float alphaClip = (1.0 - _OutlineWidth * _ScaleRatioA - _OutlineSoftness * _ScaleRatioA);
				alphaClip = alphaClip / 2.0 - (0.5 / scale) - weight;

				// Soft Drop Shadow parameters
				float bScale = scale / (1.0 + (_UnderlaySoftness * _ScaleRatioC) * scale);
				float bBias = (0.5 - weight) * bScale - 0.5 - ((_UnderlayDilate * _ScaleRatioC) * 0.5 * bScale);
				float shX = -(_UnderlayOffsetX * _ScaleRatioC) * _GradientScale / _TextureWidth;
				float shY = -(_UnderlayOffsetY * _ScaleRatioC) * _GradientScale / _TextureHeight;

				// Solid 3D Extrude parameters
				float extScale = scale;
				float extBias = (0.5 - weight) * extScale - 0.5 - ((_OutlineWidth + _ExtrudeDilate) * _ScaleRatioA * extScale);
				float extX = -(_ExtrudeOffsetX * _ScaleRatioC) * _GradientScale / _TextureWidth;
				float extY = -(_ExtrudeOffsetY * _ScaleRatioC) * _GradientScale / _TextureHeight;

				float4 clampedRect = clamp(_ClipRect, -2e10, 2e10);
				float2 maskUV = (vert.xy - clampedRect.xy) / (clampedRect.zw - clampedRect.xy);

				float2 textureUV = input.texcoord1;
				float2 faceUV = TRANSFORM_TEX(textureUV, _FaceTex);
				float2 outlineUV = TRANSFORM_TEX(textureUV, _OutlineTex);

				if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace())
				{
					input.color.rgb = UIGammaToLinear(input.color.rgb);
				}

				output.position = vPosition;
				output.color = input.color;
				output.atlas = input.texcoord0.xy;
				output.param = float4(alphaClip, scale, bias, weight);
				const half2 maskSoftness = half2(max(_UIMaskSoftnessX, _MaskSoftnessX), max(_UIMaskSoftnessY, _MaskSoftnessY));
				output.mask = half4(vert.xy * 2 - clampedRect.xy - clampedRect.zw, 0.25 / (0.25 * maskSoftness + pixelSize.xy));
				output.viewDir = mul((float3x3)_EnvMatrix, _WorldSpaceCameraPos.xyz - mul(unity_ObjectToWorld, vert).xyz);
				output.shadowUV = float4(input.texcoord0.xy + float2(shX, shY), bScale, bBias);
				output.extrudeData = float4(extX, extY, extScale, extBias);
				output.textures = float4(faceUV, outlineUV);
				return output;
			}

			fixed4 PixShader(pixel_t input) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(input);

				float c = tex2D(_MainTex, input.atlas).a;
				float scale = input.param.y;
				float bias = input.param.z;
				float weight = input.param.w;
				float sd = (bias - c) * scale;

				float outline = (_OutlineWidth * _ScaleRatioA) * scale;
				float softness = (_OutlineSoftness * _ScaleRatioA) * scale;

				half4 faceColor = _FaceColor;
				half4 outlineColor = _OutlineColor;
				faceColor.rgb *= input.color.rgb;
				faceColor *= tex2D(_FaceTex, input.textures.xy + float2(_FaceUVSpeedX, _FaceUVSpeedY) * _Time.y);
				outlineColor *= tex2D(_OutlineTex, input.textures.zw + float2(_OutlineUVSpeedX, _OutlineUVSpeedY) * _Time.y);

				// Optional Bevel & Top Gloss Highlights computed cleanly BEFORE blending outline
				#if BEVEL_ON
				float3 dxy = float3(0.5 / _TextureWidth, 0.5 / _TextureHeight, 0);
				float3 n = GetSurfaceNormal(input.atlas, weight, dxy);
				float3 light = normalize(float3(sin(_LightAngle), cos(_LightAngle), -1.0));
				float3 specCol = GetSpecular(n, light);

				// Smooth inner top-rim gloss highlight inside face stroke
				float innerFaceMask = saturate(-sd * 0.45);
				float topNormalGloss = smoothstep(_GlossThreshold, 0.78, n.y) * _GlossStrength * innerFaceMask;
				float rimGlow = saturate(n.y * 0.5 + 0.5) * saturate(1.0 - abs(sd + 1.2) * 0.35) * (_GlossStrength * 0.35);

				faceColor.rgb *= 1.0 - (dot(n, light) * _Diffuse);
				faceColor.rgb *= lerp(_Ambient, 1.0, n.z * n.z);
				faceColor.rgb += (specCol * 0.55 + (topNormalGloss + rimGlow) * _SpecularColor.rgb) * faceColor.a;
				faceColor.rgb = saturate(faceColor.rgb);
				#endif

				// Crisp opaque outline outside glyph face (preserves plump letter width cleanly!)
				half faceMask = 1.0 - saturate(sd);
				half totalAlpha = 1.0 - saturate((sd - outline + softness * 0.5) / (1.0 + softness));

				half4 frontFace = half4(faceColor.rgb * faceColor.a, faceColor.a);
				half4 frontOutline = half4(outlineColor.rgb * outlineColor.a, outlineColor.a);
				half4 layer = lerp(frontOutline, frontFace, faceMask) * totalAlpha;

				// Solid 6-Step 3D Extruded Depth Block behind front face + outline
				#if EXTRUDE_ON
				float2 stepUV = input.extrudeData.xy;
				float maxExt = tex2D(_MainTex, input.atlas + stepUV * 0.1667).a;
				maxExt = max(maxExt, tex2D(_MainTex, input.atlas + stepUV * 0.3333).a);
				maxExt = max(maxExt, tex2D(_MainTex, input.atlas + stepUV * 0.5000).a);
				maxExt = max(maxExt, tex2D(_MainTex, input.atlas + stepUV * 0.6667).a);
				maxExt = max(maxExt, tex2D(_MainTex, input.atlas + stepUV * 0.8333).a);
				maxExt = max(maxExt, tex2D(_MainTex, input.atlas + stepUV).a);

				float extDist = maxExt * input.extrudeData.z - input.extrudeData.w;
				float extAlpha = saturate(extDist);
				// Darken bottom contour rim of 3D extrusion slightly so 3D wall pops cleanly
				float rimShade = lerp(1.0 - _ExtrudeRimDark, 1.0, saturate((extDist - 1.35) * 0.45));
				half3 extRgb = _ExtrudeColor.rgb * rimShade * _ExtrudeColor.a;
				half4 extrudeLayer = half4(extRgb, _ExtrudeColor.a) * extAlpha;
				layer += extrudeLayer * (1.0 - layer.a);
				#endif

				// Soft Ambient Drop Shadow behind extrusion & outline
				#if UNDERLAY_ON
				float sdShadow = tex2D(_MainTex, input.shadowUV.xy).a * input.shadowUV.z;
				float shAlpha = saturate(sdShadow - input.shadowUV.w);
				half4 shadowLayer = half4(_UnderlayColor.rgb * _UnderlayColor.a, _UnderlayColor.a) * shAlpha;
				layer += shadowLayer * (1.0 - layer.a);
				#endif

				#if UNITY_UI_CLIP_RECT
				half2 m = saturate((_ClipRect.zw - _ClipRect.xy - abs(input.mask.xy)) * input.mask.zw);
				layer *= m.x * m.y;
				#endif

				#if UNITY_UI_ALPHACLIP
				clip(layer.a - 0.001);
				#endif

				return layer * input.color.a;
			}
			ENDCG
		}
	}

	Fallback "TextMeshPro/Distance Field"
	CustomEditor "TMPro.EditorUtilities.TMP_SDFShaderGUI"
}
