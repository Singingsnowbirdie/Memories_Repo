Shader "Memories/Park Lake"
{
    Properties
    {
        [Toggle(_RECTANGULAR_POOL)] _Pool ("Rectangular pool", Float) = 0
        _Deep ("Deep water", Color) = (0.055,0.20,0.245,1)
        _Shallow ("Shallows", Color) = (0.17,0.42,0.39,1)
        _Foam ("Waterline", Color) = (0.53,0.74,0.67,1)
        _ShoreWidth ("Shallow band (m)", Range(0.2,6)) = 2.4
        _Ripple ("Ripple strength", Range(0,0.25)) = 0.075
        _Speed ("Ripple speed", Range(0,3)) = 0.65
        _Scale ("Wave frequency", Range(0.25,4)) = 1
        _FoamAmount ("Waterline strength", Range(0,1)) = 0.38
        _Glints ("Light glints", Range(0,1)) = 0.32
        [ToggleOff] _Screen ("Screen reflections and refraction (desktop)", Float) = 1
        _Reflection ("Reflection strength", Range(0,1)) = 0.48
        _Refraction ("Refraction", Range(0,0.04)) = 0.009
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma shader_feature_local_fragment _SCREEN_OFF
            #pragma shader_feature_local _RECTANGULAR_POOL
            #pragma multi_compile_fragment _ MEMORIES_WATER_MEDIUM MEMORIES_WATER_LOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #if !defined(MEMORIES_WATER_LOW) && !defined(SHADER_API_MOBILE) && !defined(SHADER_API_GLES3) && !defined(_SCREEN_OFF)
                #define LAKE_SCREEN
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #endif

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Shallow, _Foam;
                float _ShoreWidth, _Ripple, _Speed, _Scale, _FoamAmount, _Glints;
                float _Screen, _Reflection, _Refraction, _Pool;
            CBUFFER_END

            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 lake : TEXCOORD1;
                half fog : TEXCOORD2;
                #if defined(_RECTANGULAR_POOL)
                    float2 halfSize : TEXCOORD3;
                #endif
            };

            Varyings Vert(float3 pos : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(pos);
                o.clipPos = TransformWorldToHClip(o.world);
                #if defined(_RECTANGULAR_POOL)
                    // The pool is a scaled unit cube. Keep ripple spacing in metres.
                    float2 size = float2(length(TransformObjectToWorldDir(float3(1,0,0),false)),
                                         length(TransformObjectToWorldDir(float3(0,0,1),false)));
                    o.halfSize = size * 0.5;
                    o.lake = float3(pos.xz * size, 0);
                #else
                    // ParkLakeSurface is a triangle fan with a shared centre.
                    float centre = 1.0 - step(0.01, length(pos.xz - float2(-1,-4)));
                    o.lake = float3(pos.xz, centre * 11.0);
                #endif
                o.fog = ComputeFogFactor(o.clipPos.z);
                return o;
            }

            float2 Slope(float2 p, float t)
            {
                float3 a = float3(dot(p,float2(2.4,4.1)),dot(p,float2(-5.3,1.8)),dot(p,float2(3.1,-8.7)));
                float3 w = sin(a + t * float3(1.34,-1.7,2.1));
                return float2(w.x - 0.55*w.y, w.y + 0.46*w.z + 0.33*w.x);
            }

            #ifdef LAKE_SCREEN
            float EyeDepth(float2 uv)
            {
                float d = SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r;
                if (unity_OrthoParams.w > 0.5) return LinearDepthToEyeDepth(d);
                return LinearEyeDepth(d, _ZBufferParams);
            }

            // Trace against opaque geometry only. Fade to the water colour off screen.
            half3 ReflectScene(float3 origin, float3 direction, half3 water, half amount)
            {
                float distanceAlongRay = 0.16;
                #if defined(MEMORIES_WATER_MEDIUM)
                    const int steps = 7;
                    float stride = 0.48;
                    const float growth = 1.65;
                #else
                    const int steps = 14;
                    float stride = 0.22;
                    const float growth = 1.32;
                #endif
                [loop] for (int i=0; i<steps; ++i)
                {
                    float3 rayPosition = origin + direction * distanceAlongRay;
                    float4 projected = ComputeScreenPos(TransformWorldToHClip(rayPosition));
                    float2 uv = projected.xy / projected.w;
                    float edge = min(min(uv.x,uv.y),min(1-uv.x,1-uv.y));
                    if (edge <= 0 || projected.w <= 0) break;
                    float delta = -TransformWorldToView(rayPosition).z - EyeDepth(uv);
                    if (delta > 0 && delta < stride + 0.12)
                    {
                        half3 reflected = SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv, 0).rgb;
                        return lerp(water, min(reflected, half3(1.2,1.2,1.2)), amount * saturate(edge*14));
                    }
                    distanceAlongRay += stride;
                    stride *= growth;
                }
                return water;
            }
            #endif

            half3 Illuminate(Light light, half3 normal, half3 view, half3 tint)
            {
                half facing = saturate(dot(normal, light.direction));
                half highlight = pow(saturate(dot(reflect(-view,normal),light.direction)), 52.0);
                return light.color * min(light.distanceAttenuation, 1.0) * facing *
                    (tint * 0.27 + highlight * _Glints);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.lake.xy * _Scale;
                float t = _Time.y * _Speed;
                p += 0.32 * sin(p.yx * float2(1.13,0.82) + p.xy * 0.47 + t * float2(0.31,-0.23));
                p += 0.11 * sin(p.yx * 2.4 - t * 0.53);
                // Sample the same moving field on a triangular lattice for soft facets.
                float2 grid = input.lake.xy * _Scale * 4.5;
                float2 cell = floor(grid);
                float2 f = frac(grid);
                float2 tri = cell + lerp(float2(0.333,0.333),float2(0.667,0.667),step(1,f.x+f.y));
                float2 slope = lerp(Slope(p,t),Slope(p+(tri-grid)/4.5,t),0.65);
                #if defined(_RECTANGULAR_POOL)
                    float2 edge = input.halfSize - abs(input.lake.xy);
                    float shore = min(edge.x,edge.y);
                    half3 normal = normalize(TransformObjectToWorldDir(float3(0,1,0)) +
                        _Ripple * (slope.x * TransformObjectToWorldDir(float3(1,0,0)) +
                                   slope.y * TransformObjectToWorldDir(float3(0,0,1))));
                #else
                    float shore = input.lake.z;
                    half3 normal = TransformObjectToWorldNormal(float3(slope.x*_Ripple,1,slope.y*_Ripple));
                #endif
                half3 view = GetWorldSpaceNormalizeViewDir(input.world);
                half fresnel = pow(1-saturate(dot(normal,view)), 3.0);
                float depth = shore;
                half alpha = 1;
                #ifdef LAKE_SCREEN
                    float2 uv = GetNormalizedScreenSpaceUV(input.clipPos);
                    float eye = -TransformWorldToView(input.world).z;
                    float gap = EyeDepth(uv) - eye;
                    bool hasBed = gap > 0 && gap < 4;
                    if (hasBed) depth = min(depth, gap * max(0.18,dot(view,normal)));
                #endif
                float wash = slope.x * 0.055 + slope.y * 0.035;
                half shallow = 1 - smoothstep(0,_ShoreWidth,depth + wash);
                half3 tint = lerp(_Deep.rgb,_Shallow.rgb,shallow);
                #if defined(_RECTANGULAR_POOL)
                    half3 ambient = SampleSH(normal) * 0.65;
                    half clarity = 0.33 + 0.14 * shallow;
                #else
                    half3 ambient = SampleSH(normal) * 0.18;
                    half clarity = shallow * 0.44;
                #endif
                half3 water = tint * ambient * (1.22 + 0.18*slope.y + 0.13*slope.x);
                water += ambient * half3(0.035,0.075,0.11) * fresnel;
                water += Illuminate(GetMainLight(),normal,view,tint);
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    uint count = GetAdditionalLightsCount();
                    for (uint j=0; j<count; ++j)
                        water += Illuminate(GetAdditionalLight(j,input.world),normal,view,tint);
                #endif
                #ifdef LAKE_SCREEN
                    if (hasBed && clarity > 0)
                    {
                        float2 bent = saturate(uv + slope * _Refraction * saturate(gap));
                        if (EyeDepth(bent) <= eye) bent = uv;
                        water = lerp(water, SampleSceneColor(bent), clarity * (1-fresnel));
                    }
                    if (_Reflection > 0 && gap > 0)
                        water = ReflectScene(input.world,reflect(-view,normal),water,_Reflection*(0.46+0.54*fresnel));
                #else
                    #if defined(_RECTANGULAR_POOL)
                        alpha = 1 - clarity * (1-fresnel);
                    #else
                        alpha = 1 - 0.21 * shallow;
                    #endif
                #endif
                half rim = 1 - smoothstep(0.025,0.14,abs(depth - 0.08 + wash));
                half foam = rim * smoothstep(-0.45,0.72,slope.y+0.35*slope.x) * _FoamAmount;
                water = lerp(water,_Foam.rgb*ambient,foam);
                return half4(MixFog(water,input.fog),alpha);
            }
            ENDHLSL
        }
    }
}
