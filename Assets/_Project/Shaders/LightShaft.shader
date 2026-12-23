// A shaft of moonlight falling through a window: a slanted box of thin, dusty air, marched a few steps per pixel.
// The mesh is the slanted box itself; only its back faces are drawn, so the camera may stand inside the light.
// Object space: the window lies in the z = 0 plane (x across, y up), the light travels along +z and slides by _Slant.
Shader "Zemheri/LightShaft"
{
    Properties
    {
        [HDR] _Color ("Light colour", Color) = (0.35, 0.5, 0.9, 1)
        _Size ("Window width, height, shaft length", Vector) = (1, 1, 4, 0)
        _Slant ("Slide per metre (x, y)", Vector) = (0, -0.6, 0, 0)
        _Density ("Density", Range(0, 2)) = 0.3
        _Dust ("Dust contrast", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Shaft"
            Cull Front ZWrite Off ZTest Always Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; float eyeDepth : TEXCOORD1; };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _Size, _Slant;
                float _Density, _Dust;
            CBUFFER_END

            float hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1, 0, 0)), f.x), lerp(hash(i + float3(0, 1, 0)), hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0, 0, 1)), hash(i + float3(1, 0, 1)), f.x), lerp(hash(i + float3(0, 1, 1)), hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            // Straightens the slanted box, so it can be treated as an upright one.
            float3 unslant(float3 p) { p.xy -= _Slant.xy * p.z; return p; }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.positionOS = v.positionOS.xyz;
                o.eyeDepth = -TransformWorldToView(ws).z;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 cam = TransformWorldToObject(GetCameraPositionWS());
                float3 a = unslant(cam);
                float3 d = unslant(i.positionOS) - a;                     // t = 1 is this back face

                float3 lo = float3(-_Size.x * 0.5, -_Size.y * 0.5, 0), hi = float3(_Size.x * 0.5, _Size.y * 0.5, _Size.z);
                float3 inv = 1.0 / (abs(d) < 1e-5 ? 1e-5 : d);
                float3 t0 = (lo - a) * inv, t1 = (hi - a) * inv;
                float3 tmin = min(t0, t1), tmax = max(t0, t1);
                float near = max(max(max(tmin.x, tmin.y), tmin.z), 0.0);
                float far = min(min(tmax.x, tmax.y), tmax.z);

                float2 uv = i.positionCS.xy / _ScaledScreenParams.xy;
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                far = min(far, scene / max(i.eyeDepth, 1e-4));            // stops at the first solid thing
                if (far <= near) return 0;

                const int steps = 14;
                float metres = length(TransformObjectToWorldDir(i.positionOS - cam, false)) * (far - near);
                float jitter = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                float sum = 0;
                for (int s = 0; s < steps; s++)
                {
                    float3 p = a + d * lerp(near, far, (s + jitter) / steps);
                    float2 e = abs(p.xy) / (_Size.xy * 0.5);              // 0 middle, 1 edge
                    float edge = smoothstep(1.0, 0.72, e.x) * smoothstep(1.0, 0.72, e.y);
                    float spread = saturate(p.z / _Size.z);
                    // The crossing bars of the window, softer the further the light has travelled.
                    float bar = lerp(0.035, 0.12, spread);
                    float bars = saturate(min(abs(p.x), abs(p.y)) / bar);
                    float fall = (1 - spread) * (1 - spread) * smoothstep(0.0, 0.05, spread);
                    float dust = lerp(1.0, noise(p * 2.3 + float3(_Time.y * 0.05, -_Time.y * 0.07, _Time.y * 0.03)) * 1.7, _Dust);
                    sum += edge * lerp(0.45, 1.0, bars) * fall * dust;
                }
                return half4(_Color.rgb * (sum / steps * metres * _Density), 0);
            }
            ENDHLSL
        }
    }
}
