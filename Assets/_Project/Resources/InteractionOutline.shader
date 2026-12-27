Shader "Hidden/Memories/InteractionOutline"
{
    Properties { _Opacity ("Opacity", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off
        Pass
        {
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex MaskVertex
            #pragma fragment MaskFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Opacity;
            CBUFFER_END

            float4 MaskVertex(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }

            half4 MaskFragment() : SV_Target { return _Opacity.xxxx; }
            ENDHLSL
        }
        Pass
        {
            Cull Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Edge
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half Mask(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).r;
            }

            half4 Edge(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half center = Mask(uv);
                if (center == 0) return 0;
                // Keep the entire stroke inside the depth-tested silhouette.
                float2 d = 1.5 / _ScaledScreenParams.xy;
                half low = min(min(Mask(uv + float2(d.x, 0)), Mask(uv - float2(d.x, 0))),
                               min(Mask(uv + float2(0, d.y)), Mask(uv - float2(0, d.y))));
                d *= 0.7071;
                low = min(low, min(min(Mask(uv + d), Mask(uv - d)),
                                   min(Mask(uv + float2(d.x, -d.y)), Mask(uv - float2(d.x, -d.y)))));
                return half4(1, .90, .74, .6 * saturate(center - low));
            }
            ENDHLSL
        }
    }
}
