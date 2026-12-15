Shader "Memories/ORM Matte"
{
    Properties
    {
        _ColorTexture ("Color", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Normal] _NormalMapTexture ("Normal Map", 2D) = "bump" {}
        _NormalStr ("Normal Strength", Float) = 1
        _ORM ("ORM", 2D) = "white" {}
        _AlphaTexture ("Alpha", 2D) = "white" {}
        _AlphaClipping ("Alpha Cutoff", Range(0,1)) = 0.5
        _UV_Tiling ("UV Tiling", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        HLSLINCLUDE
        #define _SPECULARHIGHLIGHTS_OFF 1
        #define _ENVIRONMENTREFLECTIONS_OFF 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_ColorTexture); SAMPLER(sampler_ColorTexture);
        TEXTURE2D(_NormalMapTexture); SAMPLER(sampler_NormalMapTexture);
        TEXTURE2D(_ORM); SAMPLER(sampler_ORM);
        TEXTURE2D(_AlphaTexture); SAMPLER(sampler_AlphaTexture);
        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float4 _UV_Tiling;
            half _NormalStr;
            half _AlphaClipping;
        CBUFFER_END
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half4 tangentWS : TEXCOORD2;
            float2 uv : TEXCOORD3;
            half fog : TEXCOORD4;
        };
        Varyings MatteVertex(Attributes input)
        {
            Varyings output;
            VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
            VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
            output.positionCS = position.positionCS;
            output.positionWS = position.positionWS;
            output.normalWS = normal.normalWS;
            output.tangentWS = half4(normal.tangentWS, input.tangentOS.w * GetOddNegativeScale());
            output.uv = input.uv * _UV_Tiling.xy;
            output.fog = ComputeFogFactor(position.positionCS.z);
            return output;
        }
        void AlphaClip(float2 uv)
        {
            clip(SAMPLE_TEXTURE2D(_AlphaTexture, sampler_AlphaTexture, uv).r - _AlphaClipping);
        }
        half3 MatteNormal(Varyings input)
        {
            half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMapTexture, sampler_NormalMapTexture, input.uv));
            // Match Shader Graph's Normal Strength node.
            normalTS = half3(normalTS.xy * _NormalStr, lerp(1, normalTS.z, saturate(_NormalStr)));
            half3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
            return NormalizeNormalPerPixel(TransformTangentToWorld(normalTS,
                half3x3(input.tangentWS.xyz, bitangent, input.normalWS)));
        }
        half4 MatteFragment(Varyings input) : SV_Target
        {
            AlphaClip(input.uv);
            InputData lighting = (InputData)0;
            lighting.positionWS = input.positionWS;
            lighting.normalWS = MatteNormal(input);
            lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                lighting.shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
            #else
                lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #endif
            lighting.bakedGI = SampleSH(lighting.normalWS);
            lighting.vertexLighting = VertexLighting(input.positionWS, lighting.normalWS);
            lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            lighting.shadowMask = half4(1,1,1,1);
            SurfaceData surface = (SurfaceData)0;
            surface.albedo = SAMPLE_TEXTURE2D(_ColorTexture, sampler_ColorTexture, input.uv).rgb * _Color.rgb;
            surface.alpha = 1;
            surface.normalTS = half3(0,0,1);
            surface.occlusion = SAMPLE_TEXTURE2D(_ORM, sampler_ORM, input.uv).r;
            half3 color = UniversalFragmentPBR(lighting, surface).rgb;
            return half4(MixFog(color, input.fog), 1);
        }
        float3 _LightDirection;
        float3 _LightPosition;
        Varyings ShadowVertex(Attributes input)
        {
            Varyings output = MatteVertex(input);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 direction = normalize(_LightPosition - output.positionWS);
            #else
                float3 direction = _LightDirection;
            #endif
            output.positionCS = TransformWorldToHClip(ApplyShadowBias(output.positionWS, output.normalWS, direction));
            #if UNITY_REVERSED_Z
                output.positionCS.z = min(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                output.positionCS.z = max(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
            return output;
        }
        half4 DepthFragment(Varyings input) : SV_Target { AlphaClip(input.uv); return 0; }
        half4 NormalsFragment(Varyings input) : SV_Target
        {
            AlphaClip(input.uv);
            float3 normalWS = MatteNormal(input);
            #if defined(_GBUFFER_NORMALS_OCT)
                return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(normalWS) * 0.5 + 0.5)), 0);
            #else
                return half4(normalWS, 0);
            #endif
        }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MatteVertex
            #pragma fragment MatteFragment
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MatteVertex
            #pragma fragment DepthFragment
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MatteVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    Fallback Off
}
