Shader "Memories/Indirect Lighting"
{
    Properties
    {
        [ToggleUI] _GIEnabled ("Включить GI", Float) = 1
        _Intensity ("Интенсивность", Range(0, 3)) = 0.65
        _Radius ("Радиус (м)", Range(0.25, 6)) = 2.5
        _Saturation ("Насыщенность", Range(0, 2)) = 0.85
        [IntRange] _Rays ("Качество (лучей)", Range(1, 16)) = 8
        _Smoothing ("Сглаживание", Range(0, 1)) = 0.85
        [ToggleUI] _GIOnly ("Только GI", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _GIEnabled, _Intensity, _Radius, _Saturation, _Rays, _Smoothing, _GIOnly;
        CBUFFER_END

        float EyeDepth(float2 uv)
        {
            float raw = SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r;
            #if UNITY_REVERSED_Z
                if (raw <= 0) return 0;
            #else
                if (raw >= 1) return 0;
            #endif
            return LinearEyeDepth(raw, _ZBufferParams);
        }

        // March in view space. A depth crossing is valid only near the visible surface.
        float3 Trace(float3 origin, float3 direction, float jitter)
        {
            [loop] for (int stepIndex = 1; stepIndex <= 7; ++stepIndex)
            {
                float t = (stepIndex - 0.65 * jitter) / 7.0;
                float distanceAlongRay = 0.035 + t * t * _Radius;
                float3 p = origin + direction * distanceAlongRay;
                if (-p.z <= _ProjectionParams.y) break;
                float4 clipPos = TransformWViewToHClip(p);
                float2 uv = ComputeScreenPos(clipPos).xy / clipPos.w;
                float edge = min(min(uv.x, uv.y), min(1 - uv.x, 1 - uv.y));
                if (edge <= 0) break;
                float depth = EyeDepth(uv);
                if (depth <= 0) continue;
                float behind = -p.z - depth;
                if (behind < 0) continue;
                if (behind > 0.06 + 0.22 * t * _Radius) break;
                float3 hitNormal = TransformWorldToViewDir(LoadSceneNormals(uint2(uv * _ScaledScreenParams.xy)));
                float facing = saturate(-dot(direction, hitNormal) * 3);
                float3 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0).rgb;
                return clamp(color, 0, 3) * facing * saturate(20 * edge) * (1 - t * t);
            }
            return 0;
        }

        float4 Gather(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            float depth = EyeDepth(uv);
            if (depth <= 0) return 0;
            float3 n = TransformWorldToViewDir(SampleSceneNormals(uv));
            if (dot(n,n) < 0.5) return 0;
            n = normalize(n);
            float3 tangent = normalize(cross(abs(n.z) < 0.99 ? float3(0,0,1) : float3(0,1,0), n));
            float3 bitangent = cross(n, tangent);
            float2 ndc = uv * 2 - 1;
            ndc.y *= _ProjectionParams.x;
            float3 origin = float3(ndc / float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11), -1) * depth;
            origin += n * max(0.025, depth * 0.002);
            // Fixed screen-space rotation avoids frame-to-frame flicker without history.
            float noise = frac(52.982 * frac(dot(floor(input.positionCS.xy), float2(0.06711056, 0.00583715))));
            float3 sum = 0;
            int count = clamp((int)_Rays, 1, 16);
            [loop] for (int i = 0; i < count; ++i)
            {
                float r2 = (i + 0.5) / count;
                float s, c;
                sincos(2.39996323 * i + TWO_PI * noise, s, c);
                float3 dir = (c * tangent + s * bitangent) * sqrt(r2) + n * sqrt(1 - r2);
                sum += Trace(origin, dir, frac(noise + i * 0.618034));
            }
            return float4(sum / count, depth);
        }

        float4 Denoise(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            float4 center = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0);
            if (center.a <= 0) return 0;
            float3 n = SampleSceneNormals(uv);
            float3 sum = 0;
            float total = 0;
            [loop] for (int y = -2; y <= 2; ++y)
            [loop] for (int x = -2; x <= 2; ++x)
            {
                float2 offset = float2(x,y);
                float2 tap = uv + offset * _BlitTexture_TexelSize.xy;
                float4 gi = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, tap, 0);
                float3 normal = SAMPLE_TEXTURE2D_X_LOD(_CameraNormalsTexture, sampler_PointClamp, tap, 0).xyz;
                float delta = abs(gi.a - center.a) / max(0.055, center.a * 0.035);
                float weight = exp2(-0.2 * dot(offset,offset) - delta) * pow(saturate(dot(n,normal)), 8);
                // Limit isolated bright hits without clipping a uniformly lit surface.
                weight /= 1 + 4 * Luminance(gi.rgb);
                sum += gi.rgb * weight;
                total += weight;
            }
            return float4(lerp(center.rgb, sum / max(total, 0.001), _Smoothing), center.a);
        }

        float4 Resolve(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            float depth = EyeDepth(uv);
            if (depth <= 0) return float4(0,0,0,_GIOnly);
            float3 n = SampleSceneNormals(uv);
            float3 sum = 0;
            float total = 0;
            float2 pixel = uv * _BlitTexture_TexelSize.zw;
            [unroll] for (int y = -1; y <= 1; ++y)
            [unroll] for (int x = -1; x <= 1; ++x)
            {
                float2 offset = float2(x,y);
                float2 center = floor(pixel) + 0.5 + offset;
                float2 tap = center * _BlitTexture_TexelSize.xy;
                float4 gi = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, tap, 0);
                float normalWeight = saturate(dot(n, SampleSceneNormals(tap)));
                float delta = abs(gi.a - depth) / max(0.025, depth * 0.018);
                float2 d = center - pixel;
                float weight = exp2(-dot(d,d) - delta) * pow(normalWeight, 8);
                weight *= (x == 0 && y == 0) ? 1 : _Smoothing;
                sum += gi.rgb * weight;
                total += weight;
            }
            float3 bounce = sum / max(total, 0.001);
            bounce = max(0, lerp(Luminance(bounce).xxx, bounce, _Saturation));
            return float4(bounce * _Intensity, _GIOnly);
        }
        ENDHLSL
        Pass
        {
            Name "Trace"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Gather
            ENDHLSL
        }
        Pass
        {
            Name "Resolve"
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Resolve
            ENDHLSL
        }
        Pass
        {
            Name "Denoise"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Denoise
            ENDHLSL
        }
    }
}
