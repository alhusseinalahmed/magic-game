Shader "MagicGame/AnimeEnergySlash"
{
    Properties
    {
        [HDR] _CoreColor ("Core HDR Color", Color) = (5.0, 5.0, 5.0, 1.0)
        [HDR] _EdgeColor ("Edge HDR Color", Color) = (6.0, 1.6, 0.15, 1.0)
        _CoreWidth ("Core Sharpness", Range(0.05, 0.8)) = 0.28
        _NoiseScale ("Noise Scale (X, Y)", Vector) = (5.0, 2.2, 0, 0)
        _ScrollSpeed ("Scroll Speed (X, Y)", Vector) = (-3.5, 0.4, 0, 0)
        _NoiseStrength ("Energy Crackle", Range(0.0, 1.5)) = 0.65
        _Dissolve ("Dissolve Erosion", Range(0.0, 1.0)) = 0.0
        _TipSoftness ("Tip Taper", Range(0.01, 0.45)) = 0.12
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+5"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "AnimeEnergySlash"
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _MagicUnscaledTime;

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _EdgeColor;
                float _CoreWidth;
                float4 _NoiseScale;
                float4 _ScrollSpeed;
                float _NoiseStrength;
                float _Dissolve;
                float _TipSoftness;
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
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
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

            float Fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.55;
                for (int k = 0; k < 3; k++)
                {
                    v += amp * ValueNoise(p);
                    p = p * 2.07 + float2(17.1, 31.7);
                    amp *= 0.5;
                }
                return v;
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

                // Distance from blade centerline (0 at center, 1 at edge)
                float distFromCenter = abs(IN.uv.y - 0.5) * 2.0;

                // Taper tips sharply like an anime katana slash
                float tipMask = smoothstep(0.0, _TipSoftness, IN.uv.x) * smoothstep(1.0, 1.0 - _TipSoftness, IN.uv.x);

                // Dual-layer scrolling plasma noise
                float2 nUV1 = IN.uv * _NoiseScale.xy + _ScrollSpeed.xy * t;
                float2 nUV2 = IN.uv * (_NoiseScale.xy * 1.9) + (_ScrollSpeed.xy * 1.55) * t;
                float n1 = Fbm(nUV1);
                float n2 = ValueNoise(nUV2);
                float plasma = lerp(n1, n2, 0.42);

                // Distort edge silhouette with plasma crackle
                float warpedDist = distFromCenter - (plasma - 0.45) * _NoiseStrength * 0.45;

                // Sharp hot core + wider fiery glow halo
                float coreMask = smoothstep(_CoreWidth, 0.0, warpedDist);
                float auraMask = pow(saturate(1.0 - warpedDist), 1.65);

                // Jagged anime dissolve erosion as _Dissolve goes 0 -> 1
                float dissolveField = plasma * 0.72 + (1.0 - distFromCenter) * 0.42;
                float dissolveCut = _Dissolve * 1.15;
                float dissolveMask = smoothstep(dissolveCut - 0.08, dissolveCut + 0.12, dissolveField);

                // Bright ember edge right along the dissolving tear line
                float tearEdge = smoothstep(dissolveCut - 0.08, dissolveCut + 0.04, dissolveField)
                               * (1.0 - smoothstep(dissolveCut + 0.04, dissolveCut + 0.22, dissolveField))
                               * saturate(_Dissolve * 3.0);

                // Vertex color tints the edge while preserving hot white core punch
                half3 edgeCol = _EdgeColor.rgb * IN.color.rgb;
                half3 coreCol = _CoreColor.rgb * lerp(half3(1.0, 1.0, 1.0), IN.color.rgb, 0.35);

                half3 finalCol = edgeCol * (auraMask * (0.7 + plasma * 0.85) + tearEdge * 1.4)
                               + coreCol * (coreMask * (0.9 + n2 * 0.4));

                float alpha = saturate((auraMask + coreMask) * tipMask * dissolveMask) * IN.color.a;
                return half4(finalCol * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
