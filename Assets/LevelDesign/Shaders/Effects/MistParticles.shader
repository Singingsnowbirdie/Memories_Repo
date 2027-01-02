Shader "Memories/MistParticles"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+45" "RenderType"="Transparent" "DisableBatching"="True" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _MemoriesMistReduction, _MemoriesSkyBlackout;
            CBUFFER_START(UnityPerMaterial)
                float4 _LocationWind, _LocationGusts;
                float4 _MistTint, _SizeLife, _Drift, _Appearance;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 local : TEXCOORD0;
                float4 uvPhase : TEXCOORD1;
                float2 depthAlpha : TEXCOORD2;
            };

            float Hash(float x)
            {
                x = frac(x*0.1031);
                x *= x+33.33;
                return frac(x*(x+x));
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float index = cell.x + 57*cell.y;
                float2 f = smoothstep(0,1,frac(p));
                return lerp(lerp(Hash(index),Hash(index+1),f.x),
                            lerp(Hash(index+57),Hash(index+58),f.x),f.y);
            }

            Varyings Vert(float3 anchor : POSITION, float2 corner : TEXCOORD0, float2 data : TEXCOORD1)
            {
                Varyings o = (Varyings)0;
                float visible = 1-_Appearance.y*_MemoriesSkyBlackout;
                float fraction = _MemoriesMistReduction < 0.5 ? 1 : (_MemoriesMistReduction < 1.5 ? 0.75 : 0.5);
                if (_MemoriesMistReduction > 2.5 || data.y >= fraction || visible <= 0 || _Appearance.x <= 0)
                {
                    o.positionCS = float4(0,0,0,1);
                    return o;
                }

                float seed = data.x;
                float lifetime = _SizeLife.z*lerp(0.78,1.22,Hash(seed+4));
                float clock = _Time.y/lifetime + Hash(seed+9);
                float phase = frac(clock);
                float cycle = floor(clock)+seed;
                float envelope = smoothstep(0,0.28,phase)*(1-smoothstep(0.62,1,phase));
                float3 center = TransformObjectToWorld(anchor);
                float2 velocity = _Drift.xy;
                if (_Drift.z > 0 && dot(_LocationWind.xy,_LocationWind.xy)>0.5)
                {
                    float speed = _LocationWind.w;
                    float travel = dot(center.xz,_LocationWind.xy)/max(speed,0.01);
                    float frequency = lerp(_LocationGusts.z,_LocationGusts.w,0.5);
                    float wave = sin(6.2831853*frequency*(_Time.y-travel));
                    float gust = frequency > 0 ? lerp(_LocationGusts.x,_LocationGusts.y,0.5+0.5*wave) : 0;
                    velocity = _LocationWind.xy*speed*_LocationWind.z*_Drift.w;
                    center.xz += velocity*gust*0.35;
                }
                center.xz += velocity*(phase-0.5)*lifetime;
                float size = lerp(0.68,1.18,Hash(cycle+3))*(0.78+0.36*phase);
                float2 offset = corner*_SizeLife.xy*size*0.5;
                float3 world = center + UNITY_MATRIX_V[0].xyz*offset.x + UNITY_MATRIX_V[1].xyz*offset.y;
                o.local = TransformWorldToObject(world);
                o.positionCS = TransformWorldToHClip(world);
                o.uvPhase = float4(corner,phase,Hash(cycle)*71);
                float eye = -TransformWorldToView(world).z;
                o.depthAlpha = float2(eye,visible*envelope*_Appearance.x*smoothstep(1,4,eye));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uvPhase.xy;
                float3 fade = smoothstep(0,0.19,0.5-abs(input.local));
                float edge = fade.x*fade.y*fade.z;
                float depth = SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS));
                float eye = unity_OrthoParams.w > 0.5 ? LinearDepthToEyeDepth(depth) : LinearEyeDepth(depth,_ZBufferParams);
                float soft = saturate((eye-input.depthAlpha.x)/_SizeLife.w);
                float2 q = uv*float2(3.2,1.7)+input.uvPhase.w+input.uvPhase.z*float2(0.8,0.45);
                float n = Noise(q);
                if (_MemoriesMistReduction < 1.5) n = lerp(n,Noise(q*2.35-input.uvPhase.z*1.6),0.35);
                if (_MemoriesMistReduction < 0.5) n = lerp(n,Noise(q*5.7+input.uvPhase.z),0.15);
                float shape = saturate(1-dot(uv,uv));
                float wisps = smoothstep(0.13,0.85,n)*shape*shape;
                return half4(_MistTint.rgb,wisps*edge*soft*input.depthAlpha.y);
            }
            ENDHLSL
        }
    }
}
