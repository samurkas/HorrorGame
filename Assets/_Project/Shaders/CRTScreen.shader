// Black-and-white tube television screen for the living-room set.
// Takes the live feed render texture and degrades it: grey with a cold tint, scanlines, snow, a rolling bar,
// horizontal tearing, barrel curvature, and the power-on line / power-off dot of an old tube.
Shader "Zemheri/CRTScreen"
{
    Properties
    {
        _MainTex ("Feed", 2D) = "black" {}
        _Signal ("Signal (0 snow, 1 clear)", Range(0, 1)) = 1
        _Power ("Power (0 off, 1 on)", Range(0, 1)) = 1
        _Brightness ("Brightness", Range(0, 4)) = 1.6
        _Tint ("Phosphor tint", Color) = (0.86, 0.93, 1, 1)
        _Tear ("Tear amount", Range(0, 1)) = 0
        _Roll ("Roll offset", Float) = 0
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Signal, _Power, _Brightness, _Tear, _Roll, _Seed;
                float4 _Tint;
            CBUFFER_END

            // Hash without sine (Dave Hoskins): no diagonal banding at high input values.
            float hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y + _Seed;
                // Barrel curvature of the tube.
                float2 c = i.uv * 2 - 1;
                c *= 1 + dot(c, c) * float2(0.06, 0.09);
                float2 uv = c * 0.5 + 0.5;
                float inside = step(0, uv.x) * step(uv.x, 1) * step(0, uv.y) * step(uv.y, 1);

                // Power: the picture opens from a bright horizontal line, and closes to a dot.
                float p = saturate(_Power);
                float openY = saturate(p * 2.2 - 0.2);
                float openX = saturate(p * 4);
                float py = abs(uv.y - 0.5) * 2;
                float px = abs(uv.x - 0.5) * 2;
                float lineMask = step(py, max(openY, 0.012)) * step(px, max(openX, 0.02));
                float flare = (1 - openY) * 3 * lineMask;

                // Lost sync: the picture rolls and tears sideways.
                float scan = floor(uv.y * 240);
                float tear = _Tear * (hash(float2(scan, floor(t * 24))) - 0.5) * 0.12;
                tear += (1 - _Signal) * sin(uv.y * 40 + t * 13) * 0.008;
                float2 fuv = float2(uv.x + tear, frac(uv.y + _Roll));
                float3 feed = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, fuv).rgb;
                float g = dot(feed, float3(0.299, 0.587, 0.114));
                g = pow(saturate(g * 2.1), 0.72);

                // Snow and the dark rolling bar.
                float snow = hash(floor(uv * float2(220, 165)) + floor(t * 30) * 17.13);
                float bar = smoothstep(0.0, 0.12, abs(frac(uv.y * 0.5 - t * 0.11) - 0.5));
                float s = smoothstep(0.12, 0.72, _Signal);
                float v = lerp(snow * 0.9, g + (snow - 0.5) * 0.12, s);
                v *= lerp(0.72, 1, bar);
                v *= 0.9 + 0.1 * sin(uv.y * 150 * 3.14159 * 2);           // scanlines
                v *= 0.97 + 0.03 * sin(t * 120);                           // 50 Hz shimmer
                float vig = saturate(1 - dot(c * 0.62, c * 0.62));
                v *= vig;

                float3 col = v * _Tint.rgb * _Brightness;
                col += flare * _Tint.rgb;
                col *= inside * lineMask * step(0.001, p);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
