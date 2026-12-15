Shader "MagicGame/AnimeShockwaveDistort"
{
    Properties
    {
        [HDR] _CoreColor ("Inner Rim HDR Color", Color) = (3.5, 6.0, 8.0, 1.0)
        [HDR] _EdgeColor ("Outer Aura HDR Color", Color) = (0.25, 2.8, 6.5, 1.0)
        _DistortionStrength ("Air Warp Strength", Range(0.0, 0.12)) = 0.038
        _NoiseScale ("Streak Noise Scale", Vector) = (9.0, 3.0, 0, 0)
        _ScrollSpeed ("Scroll Speed", Vector) = (0.8, -4.5, 0, 0)
        _IsRingMode ("Ring Mode (0=Ribbon Arc, 1=Radial Ring)", Range(0, 1)) = 0
        _RingThickness ("Ring Thickness", Range(0.04, 0.45)) = 0.22
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "AnimeShockwaveDistort"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            float _MagicUnscaledTime;

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _EdgeColor;
                float _DistortionStrength;
                float4 _NoiseScale;
                float4 _ScrollSpeed;
                float _IsRingMode;
                float _RingThickness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                half4  color       : COLOR;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = (_MagicUnscaledTime > 0.0001) ? _MagicUnscaledTime : _Time.y;
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionHCS.xy);

                float mask = 0.0;
                float coreMask = 0.0;
                float2 distortDir = float2(0.0, 0.0);
                float streakNoise = 0.5;

                if (_IsRingMode > 0.5)
                {
                    // Radial expanding ring on a quad
                    float2 centered = IN.uv * 2.0 - 1.0;
                    float r = length(centered);
                    float angle = atan2(centered.y, centered.x);
                    float2 polarUV = float2(angle * 2.2, r * _NoiseScale.y) + _ScrollSpeed.xy * t;
                    streakNoise = ValueNoise(polarUV);

                    float targetR = 0.78;
                    float d = abs(r - targetR);
                    mask = smoothstep(_RingThickness, 0.0, d) * smoothstep(1.0, 0.88, r);
                    coreMask = smoothstep(_RingThickness * 0.35, 0.0, d);
                    distortDir = (r > 0.001) ? (centered / r) : float2(0.0, 1.0);
                }
                else
                {
                    // Curved crescent ribbon mesh: uv.x = along arc (0..1), uv.y = trailing(0) -> leading edge(1)
                    float arcTaper = smoothstep(0.0, 0.16, IN.uv.x) * smoothstep(1.0, 0.84, IN.uv.x);
                    float2 nUV = IN.uv * _NoiseScale.xy + _ScrollSpeed.xy * t;
                    float n1 = ValueNoise(nUV);
                    float n2 = ValueNoise(nUV * 2.3 + float2(7.1, 13.4));
                    streakNoise = lerp(n1, n2, 0.45);

                    // Sharp leading shock front near uv.y = 0.78, wispy turbulent trail behind toward 0
                    float front = smoothstep(1.0, 0.76, IN.uv.y);
                    float tail = pow(saturate(IN.uv.y / 0.78), 1.35) * (0.55 + streakNoise * 0.75);
                    mask = saturate(front * tail * arcTaper);
                    coreMask = smoothstep(0.18, 0.0, abs(IN.uv.y - 0.78)) * arcTaper * (0.75 + n2 * 0.5);

                    float waveAngle = (IN.uv.x - 0.5) * 3.14159;
                    distortDir = float2(cos(waveAngle), sin(waveAngle)) * (streakNoise - 0.35);
                }

                float intensity = saturate(mask * IN.color.a);
                if (intensity < 0.002)
                    discard;

                // Sample and refract the live URP opaque scene behind the shockwave
                float2 uvOffset = distortDir * _DistortionStrength * intensity * (0.65 + streakNoise * 0.7);
                half3 refractedR = SampleSceneColor(saturate(screenUV + uvOffset * 1.15));
                half3 refractedG = SampleSceneColor(saturate(screenUV + uvOffset));
                half3 refractedB = SampleSceneColor(saturate(screenUV + uvOffset * 0.85));
                half3 warpedScene = half3(refractedR.r, refractedG.g, refractedB.b);

                // Layer crisp HDR energy rim over refracted air
                half3 energy = _EdgeColor.rgb * IN.color.rgb * (mask * (0.5 + streakNoise * 0.9))
                             + _CoreColor.rgb * (coreMask * 1.35);

                half3 outColor = warpedScene + energy * IN.color.a;
                float outAlpha = saturate(intensity * 1.4 + coreMask * IN.color.a);
                return half4(outColor, outAlpha);
            }
            ENDHLSL
        }
    }
}
