Shader "Memories/Brightness"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _MemoriesBrightness;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
                float brightness = _MemoriesBrightness > 0 ? _MemoriesBrightness : 1;
                if (abs(brightness - 1) < 0.0001) return source;
                float3 color = max(source.rgb, 0);
                #ifndef UNITY_COLORSPACE_GAMMA
                color = LinearToSRGB(color);
                #endif
                color = pow(color, rcp(clamp(brightness, 0.6, 1.6)));
                #ifndef UNITY_COLORSPACE_GAMMA
                color = SRGBToLinear(color);
                #endif
                return half4(color, source.a);
            }
            ENDHLSL
        }
    }
}
