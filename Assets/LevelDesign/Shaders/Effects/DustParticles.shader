Shader "Memories/DustParticles"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DustTint, _Appearance, _Motion;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 uvAlpha : TEXCOORD1;
                float3 local : TEXCOORD2;
            };

            float NearestFace(float3 local, float3 dimensions)
            {
                float3 gap = (0.5 - abs(local)) * dimensions;
                return min(gap.x, min(gap.y, gap.z));
            }

            Varyings Vert(float3 anchor : POSITION, float2 corner : TEXCOORD0, float2 data : TEXCOORD1)
            {
                Varyings o = (Varyings)0;
                o.positionCS = float4(0,0,0,1);
                float3 dimensions = max(0.001, float3(length(TransformObjectToWorldDir(float3(1,0,0), false)),
                    length(TransformObjectToWorldDir(float3(0,1,0), false)),
                    length(TransformObjectToWorldDir(float3(0,0,1), false))));
                float3 eye = GetCameraPositionWS();
                float edge = NearestFace(TransformWorldToObject(eye), dimensions);
                float visibility = _Motion.z > 0.5 ? smoothstep(0,0.35,edge) : 1;
                if (visibility <= 0 || _Appearance.x <= 0) return o;

                // Independent bounded paths, in metres even for a non-uniformly scaled box.
                float t = _Time.y * _Motion.x / max(0.01, _Motion.y) * (0.65 + data.y * 0.7);
                float3 wave = sin(t * float3(0.87,1.13,0.61) + data.x * float3(1,2.1,3.7));
                float3 amplitude = min(_Motion.y / dimensions, 0.5 - abs(anchor));
                float3 local = anchor + wave * amplitude;
                float3 center = TransformObjectToWorld(local);
                float d = distance(center, eye);
                if (d >= _Appearance.z || d < 0.12) return o;
                visibility *= smoothstep(0.12,0.48,d) * (1-smoothstep(_Appearance.z*0.65,_Appearance.z,d));
                visibility *= smoothstep(0,0.09,NearestFace(local,dimensions));
                float radius = _Appearance.y * lerp(0.52,1.28,data.y);
                float3 world = center + radius * (UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y);
                o.positionCS = TransformWorldToHClip(world);
                o.positionWS = world;
                o.local = TransformWorldToObject(world);
                o.uvAlpha = float3(corner, visibility * _Appearance.x * (0.76 + 0.24*sin(t*1.6+data.x)));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                clip(0.5 - abs(i.local));
                float r2 = dot(i.uvAlpha.xy,i.uvAlpha.xy);
                clip(1-r2);
                Light sun = GetMainLight();
                float3 illumination = sun.color * sun.distanceAttenuation;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX) || USE_CLUSTER_LIGHT_LOOP
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp = GetAdditionalLight(lightIndex, i.positionWS);
                        illumination += lamp.color * lamp.distanceAttenuation;
                    LIGHT_LOOP_END
                #endif
                float3 brightness = _Appearance.w + illumination / (1 + illumination);
                float alpha = (1-r2)*(1-r2) * i.uvAlpha.z;
                return half4(_DustTint.rgb * brightness, alpha * saturate(max(brightness.r,max(brightness.g,brightness.b))*3));
            }
            ENDHLSL
        }
    }
}
