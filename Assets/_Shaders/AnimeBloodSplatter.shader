Shader "MagicGame/AnimeBloodSplatter"
{
    Properties
    {
        _BaseColor ("Core Crimson", Color) = (0.52, 0.018, 0.025, 1.0)
        _EdgeColor ("Dark Coagulated Rim", Color) = (0.18, 0.004, 0.012, 1.0)
        _GlossColor ("Wet Specular Sheen", Color) = (0.95, 0.32, 0.30, 1.0)
        _Seed ("Splatter Shape Seed", Float) = 1.0
        _Alpha ("Opacity", Range(0.0, 1.0)) = 0.94
        _DripStretch ("Vertical Drip Factor", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-10"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "AnimeBloodDecal"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                half4 _GlossColor;
                float _Seed;
                float _Alpha;
                float _DripStretch;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float  fogFactor   : TEXCOORD1;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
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
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = (IN.uv - 0.5) * 2.0;
                float r = length(p);
                float ang = atan2(p.y, p.x);

                // Multi-harmonic organic anime splatter silhouette
                float s1 = sin(ang * 3.0 + _Seed * 6.28);
                float s2 = sin(ang * 7.0 - _Seed * 11.4) * 0.55;
                float s3 = sin(ang * 13.0 + _Seed * 19.7) * 0.30;
                float n = Noise2D(p * 3.4 + _Seed * 13.7) * 0.35;

                // Main jagged splat core
                float lobeRadius = 0.44 + (s1 * 0.14 + s2 * 0.12 + s3 * 0.08) + n * 0.22;
                // Elongated directional streaks / spikes
                float streakSpike = pow(saturate(sin(ang * 5.0 + _Seed * 8.3) * 0.5 + 0.5), 4.0) * 0.24;
                float coreField = lobeRadius + streakSpike - r;

                // Satellite droplets around the main splatter
                float drops = 0.0;
                for (int i = 0; i < 6; i++)
                {
                    float fi = (float)i + _Seed * 7.13;
                    float da = Hash21(float2(fi, 1.7)) * 6.28318;
                    float dd = 0.54 + Hash21(float2(fi, 3.9)) * 0.34;
                    float dr = 0.045 + Hash21(float2(fi, 8.2)) * 0.075;
                    float2 dPos = float2(cos(da), sin(da)) * dd;
                    drops = max(drops, smoothstep(dr, dr * 0.45, length(p - dPos)));
                }

                // Optional gravity drips on vertical walls
                float dripMask = 0.0;
                if (_DripStretch > 0.05 && p.y < 0.1)
                {
                    float dripCol = sin(p.x * 16.0 + _Seed * 9.0) * 0.5 + 0.5;
                    float dripLen = 0.32 + dripCol * 0.48 * _DripStretch;
                    float inStream = smoothstep(0.76, 0.92, dripCol) * smoothstep(-dripLen, 0.05, p.y) * smoothstep(0.55, 0.18, abs(p.x));
                    dripMask = inStream;
                }

                float coreMask = smoothstep(-0.025, 0.035, coreField);
                float mask = saturate(max(max(coreMask, drops), dripMask));

                // Fade softly near quad border so edges never clip squarely
                float borderFade = smoothstep(1.0, 0.86, max(abs(p.x), abs(p.y)));
                mask *= borderFade;

                clip(mask - 0.04);

                // Stylized anime shading: glossy dark crimson core with darker outer rim & crisp wet highlight
                float innerDepth = saturate(coreField * 3.0);
                half3 col = lerp(_EdgeColor.rgb, _BaseColor.rgb, smoothstep(0.0, 0.45, innerDepth));

                // Stylized anime liquid specular crescent near upper-left
                float specSpot = smoothstep(0.28, 0.05, length(p - float2(-0.14, 0.16))) * coreMask;
                float specEdge = smoothstep(0.16, 0.34, innerDepth) * smoothstep(0.52, 0.25, innerDepth) * saturate(-p.x * 0.6 + p.y * 0.8);
                col += _GlossColor.rgb * (specSpot * 0.32 + specEdge * 0.22);

                col = MixFog(col, IN.fogFactor);
                return half4(col, mask * _Alpha);
            }
            ENDHLSL
        }
    }
}
