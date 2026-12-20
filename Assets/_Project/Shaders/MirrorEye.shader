// A single human eye drawn procedurally on a quad set into the corridor mirror's glass: the mother's eye.
// Lids that open, blink and squint; a brown iris and a pupil that follows the player and shrinks in the
// flashlight; a bloodshot white; pale skin around it that fades into the dark glass at the edges.
Shader "Zemheri/MirrorEye"
{
    Properties
    {
        _Open ("Lid open", Range(0, 1.2)) = 1
        _Look ("Look (xy)", Vector) = (0, 0, 0, 0)
        _Pupil ("Pupil size", Range(0.05, 0.45)) = 0.3
        _Fade ("Fade", Range(0, 1)) = 1
        _Blood ("Bloodshot", Range(0, 1)) = 0.85
        _Brightness ("Brightness", Range(0, 3)) = 1
        _Iris ("Iris colour", Color) = (0.27, 0.15, 0.07, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                float _Open, _Pupil, _Fade, _Blood, _Brightness;
                float4 _Look, _Iris;
            CBUFFER_END

            float hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }
            float fbm(float2 p)
            {
                float v = 0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += a * vnoise(p); p *= 2.07; a *= 0.5; }
                return v;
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
                // x in [-1, 1], y in [-0.5, 0.5]: the quad is twice as wide as it is tall.
                float2 p = float2(i.uv.x * 2 - 1, i.uv.y - 0.5);
                float ax = saturate(1 - p.x * p.x);
                // Lids: an almond with the outer corner (p.x > 0) a little lower, a heavy upper lid.
                float lowerLid = -0.2 * pow(ax, 0.9) - 0.02 * p.x;
                float upperOpen = 0.34 * pow(ax, 0.75) + 0.03 * p.x;
                float upperLid = lerp(lowerLid + 0.004, upperOpen, saturate(_Open));
                float inside = step(lowerLid, p.y) * step(p.y, upperLid) * step(abs(p.x), 0.97);

                // Skin around the eye: pale, sallow, creased, darker toward the lid edges and in the socket.
                float creases = fbm(p * float2(9, 22) + 3.1);
                float3 skin = float3(0.4, 0.31, 0.27) * (0.68 + 0.4 * creases);
                float crease = exp(-pow((p.y - (upperOpen + 0.07)) * 30, 2)) * ax;          // the fold above the lid
                float socket = saturate(1 - length(p * float2(0.9, 2.1)) * 0.9);
                skin *= 1 - 0.45 * crease - 0.25 * socket;
                float lidEdge = exp(-pow((p.y - upperLid) * 60, 2)) + exp(-pow((p.y - lowerLid) * 70, 2)) * 0.6;
                skin = lerp(skin, float3(0.22, 0.1, 0.09), saturate(lidEdge) * 0.8);
                // Lashes along the upper lid.
                float lashes = step(0.55, vnoise(float2(p.x * 70, 0))) * step(upperLid, p.y) * step(p.y, upperLid + 0.03 * ax) * ax;
                skin = lerp(skin, float3(0.02, 0.015, 0.015), lashes * 0.9);

                // The white: yellowed, shadowed under the lid, with red veins running in from the corners.
                float3 white = float3(0.8, 0.74, 0.64);
                float veinField = fbm(float2(atan2(p.y, p.x) * 3.2, length(p) * 6) + 1.7);
                float veins = smoothstep(0.035, 0.0, abs(veinField - 0.5)) * smoothstep(0.08, 0.7, abs(p.x));
                white = lerp(white, float3(0.62, 0.06, 0.05), saturate(veins * _Blood * 1.4 + _Blood * 0.12 * abs(p.x)));
                float lidShadow = saturate((p.y - (upperLid - 0.07)) / 0.07);
                white *= 1 - 0.55 * lidShadow;

                // Iris and pupil, following _Look.
                float2 c = float2(_Look.x * 0.42, _Look.y * 0.06);
                float2 d = p - c;
                float r = length(d);
                const float irisR = 0.19;
                float ang = atan2(d.y, d.x);
                float fibres = vnoise(float2(ang * 18, r * 40)) * 0.6 + vnoise(float2(ang * 40, r * 9)) * 0.4;
                float3 iris = _Iris.rgb * (0.55 + 0.9 * fibres);
                iris = lerp(iris, iris * 0.25, smoothstep(irisR * 0.7, irisR, r));            // dark limbal ring
                float irisMask = smoothstep(irisR, irisR - 0.008, r);
                float pupilMask = smoothstep(_Pupil * irisR, _Pupil * irisR - 0.006, r);
                float3 eye = lerp(white, iris, irisMask);
                eye = lerp(eye, float3(0.005, 0.004, 0.004), pupilMask);
                eye *= 1 - 0.5 * lidShadow * irisMask;
                // Wet highlight.
                float hl = smoothstep(0.03, 0.0, length(d - float2(-0.05, 0.05)));
                eye += hl * 0.8;

                // Wet, red inner rim of the lower lid, and a dark streak run down from it.
                float rim = exp(-pow((p.y - lowerLid - 0.012) * 80, 2)) * ax;
                eye = lerp(eye, float3(0.5, 0.07, 0.06), saturate(rim) * 0.85);
                float streakX = p.x + 0.16 + sin(p.y * 28) * 0.012;
                float streak = smoothstep(0.022, 0.0, abs(streakX)) * step(p.y, lowerLid) * smoothstep(-0.5, lowerLid, p.y);
                skin = lerp(skin, float3(0.09, 0.012, 0.01), streak * 0.85);
                float3 col = lerp(skin, eye, inside);
                // Fade into the dark glass toward the edges of the quad.
                float edge = saturate(1 - length(float2(p.x * 1.0, p.y * 2.0)));
                float alpha = smoothstep(0.0, 0.6, edge) * _Fade;
                return half4(col * _Brightness, alpha);
            }
            ENDHLSL
        }
    }
}
