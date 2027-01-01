Shader "Memories/LocalMist"
{
    Properties
    {
        _Tint ("Mist colour", Color) = (0.34,0.43,0.55,1)
        _Density ("Density per metre", Range(0,0.05)) = 0.011
        _ClearMargin ("Clear side margin (fraction of width)", Range(0,0.35)) = 0.16
        _MaxOpacity ("Maximum opacity", Range(0.01,1)) = 0.12
        _DistantStart ("Start distance", Float) = 0
        _FadeDistance ("Fade distance", Float) = 0
        _Softness ("Edge softness", Vector) = (1,0.44,0.24,0)
        _Variation ("Variation", Range(0,1)) = 1
        _ViewCone ("View limits", Vector) = (0,1,0.91,0.99)
        _FollowSky ("Follow sky", Float) = 0
        _Wind ("Wind (XZ metres per second)", Vector) = (0.13,0.055,0,0)
        _Lighting ("Light scattering", Range(0,1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Wind;
                float _Density, _Lighting, _ClearMargin, _MaxOpacity;
                float _DistantStart, _FadeDistance, _Variation, _FollowSky;
                float4 _Softness, _ViewCone;
            CBUFFER_END
            // Zero is the editor default. 1 = medium, 2 = low, 3 = disabled.
            float _MemoriesMistReduction;
            float _MemoriesSkyBlackout;
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float viewFade : TEXCOORD1;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(positionOS);
                float3 axis = TransformObjectToWorldDir(float3(0,0,1));
                float alignment = dot(axis, -UNITY_MATRIX_V[2].xyz);
                if (_ViewCone.y > 0) alignment = abs(alignment);
                o.viewFade = _ViewCone.x > 0 ? smoothstep(_ViewCone.z,_ViewCone.w,alignment) : 1;
                o.viewFade *= 1.0-_FollowSky*_MemoriesSkyBlackout;
                bool hidden = _MemoriesMistReduction > 2.5 || _MaxOpacity <= 0 || _Density <= 0 || o.viewFade <= 0;
                o.positionCS = hidden ? float4(0,0,0,1) : TransformWorldToHClip(o.world);
                return o;
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                float4 x = cell.x + float4(0,1,0,1);
                float4 y = cell.y + float4(0,0,1,1);
                float4 h = frac(x*0.1031 + y*0.11369);
                h *= h+33.33;
                h = frac(h*(h+h));
                return lerp(lerp(h.x,h.y,f.x), lerp(h.z,h.w,f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 eye = GetCameraPositionWS();
                float3 ray = normalize(input.world-eye);
                // The rasterized back face is the exit. Find the entry in unit cube space.
                float3 start = TransformWorldToObject(eye);
                float3 dir = mul((float3x3)unity_WorldToObject, ray);
                float3 inv = (step(0,dir)*2-1)/max(abs(dir),1e-7);
                float3 nearT = min((-0.5-start)*inv,(0.5-start)*inv);
                float entry = max(_DistantStart,max(nearT.x,max(nearT.y,nearT.z)));
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float depth = LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
                float endT = min(distance(input.world,eye),depth/max(0.001,-TransformWorldToViewDir(ray).z));
                if (endT <= entry) return 0;

                bool high = _MemoriesMistReduction < 0.5;
                bool low = _MemoriesMistReduction > 1.5;
                int count = low ? 3 : (high ? 12 : 6);
                float stride = (endT-entry)/count;
                float sum = 0;
                float2 wind = _Time.y*_Wind.xy;
                [loop] for (int i=0; i<count; ++i)
                {
                    float t = entry+(i+0.5)*stride;
                    float3 p = start+dir*t;
                    float3 w = eye+ray*t;
                    float2 q = w.xz-wind;
                    float n = Noise(q*0.115);
                    if (!low) n = lerp(n, Noise(q*0.27+wind*0.19+w.y*0.27),0.32);
                    if (high) n = lerp(n, Noise(q*0.52-wind*0.1+w.y*0.58),0.14);
                    n = lerp(0.5,n,_Variation);
                    float margin = _ClearMargin + (n-0.5)*0.08;
                    float edge = smoothstep(margin,lerp(margin,0.5,_Softness.x),0.5-abs(p.x));
                    edge *= smoothstep(0,0.5*_Softness.z,0.5-abs(p.z));
                    float height = p.y + 0.11 - (n-0.5)*0.18;
                    float layer = exp2(-12.0*height*height)*smoothstep(0,0.5*_Softness.y,0.5-abs(p.y));
                    if (_FadeDistance > 0)
                        layer *= smoothstep(_DistantStart,_DistantStart+_FadeDistance,t);
                    sum += edge*layer*(0.32+1.25*n);
                }

                float3 colour = _Tint.rgb;
                if (!low)
                {
                    float3 light = GetMainLight().color*0.15;
                    #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    if (high)
                    {
                        float3 sampleWS = eye+ray*lerp(entry,endT,0.35);
                        uint lights = GetAdditionalLightsCount();
                        for (uint j=0; j<lights; ++j)
                        {
                            Light l = GetAdditionalLight(j,sampleWS);
                            light += l.color*l.distanceAttenuation;
                        }
                    }
                    #endif
                    colour += _Lighting*light/(1+light);
                }
                // Cap long grazing paths to keep the horizon visible.
                float opacity = _MaxOpacity*(1-exp(-sum*stride*_Density/_MaxOpacity));
                return half4(colour,opacity*_Tint.a*input.viewFade);
            }
            ENDHLSL
        }
    }
}
