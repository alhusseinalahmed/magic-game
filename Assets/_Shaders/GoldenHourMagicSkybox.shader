Shader "MagicGame/GoldenHourMagicSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith (Twilight Indigo)", Color) = (0.14, 0.14, 0.34, 1.0)
        _MidSkyColor ("Mid Sky (Soft Rose-Violet)", Color) = (0.58, 0.33, 0.49, 1.0)
        _HorizonColor ("Horizon (Warm Peach-Gold)", Color) = (1.0, 0.62, 0.34, 1.0)
        _GroundColor ("Below Horizon Mist", Color) = (0.28, 0.20, 0.32, 1.0)
        [HDR] _SunColor ("Sun Core HDR", Color) = (3.2, 2.2, 1.1, 1.0)
        _SunDirection ("Sun Direction", Vector) = (-0.52, 0.24, 0.82, 0.0)
        _SunSize ("Sun Disc Size", Range(0.01, 0.2)) = 0.068
        _CloudLitColor ("Cloud Sunlit Edge", Color) = (1.0, 0.82, 0.58, 1.0)
        _CloudShadowColor ("Cloud Rose Shadow", Color) = (0.48, 0.30, 0.50, 1.0)
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.48
        _CloudSpeed ("Cloud Drift Speed", Float) = 0.012
        _StarIntensity ("Twilight Star Sparkle", Range(0.0, 2.0)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _MagicUnscaledTime;

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                float4 _SunDirection;
                float _SunSize;
                half4 _CloudLitColor;
                half4 _CloudShadowColor;
                float _CloudCoverage;
                float _CloudSpeed;
                float _StarIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 dirWS       : TEXCOORD0;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 41.23);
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

            float CloudFbm(float2 p)
            {
                float v = 0.0;
                float a = 0.55;
                for (int k = 0; k < 4; k++)
                {
                    v += a * ValueNoise(p);
                    p = p * 2.04 + float2(13.7, 9.2);
                    a *= 0.48;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirWS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = (_MagicUnscaledTime > 0.0001) ? _MagicUnscaledTime : _Time.y;
                float3 dir = normalize(IN.dirWS);
                float3 sunDir = normalize(_SunDirection.xyz);

                float y = dir.y;

                // 3-stop painterly sunset gradient
                half3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, smoothstep(0.0, 0.34, saturate(y)));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.28, 0.82, saturate(y)));

                // Soft below-horizon warm violet mist
                sky = lerp(_GroundColor.rgb, sky, smoothstep(-0.18, 0.04, y));

                // Golden sunset glow & oversized anime sun disc
                float sunDot = saturate(dot(dir, sunDir));
                float wideHalo = pow(sunDot, 4.0) * 0.48;
                float tightHalo = pow(sunDot, 28.0) * 0.95;
                float sunDisc = smoothstep(1.0 - _SunSize * 0.045, 1.0 - _SunSize * 0.028, sunDot);
                sky += _SunColor.rgb * (wideHalo * 0.45 + tightHalo * 0.65) + _SunColor.rgb * sunDisc * 1.6;

                // Stylized painted sunset clouds
                if (y > 0.02)
                {
                    float2 cloudUV = dir.xz / (y + 0.24) * 1.45 + float2(t * _CloudSpeed, t * _CloudSpeed * 0.35);
                    float c1 = CloudFbm(cloudUV);
                    float c2 = CloudFbm(cloudUV * 1.35 + float2(0.18, -0.12));

                    float threshold = 1.0 - _CloudCoverage;
                    float cloudMask = smoothstep(threshold, threshold + 0.16, c1) * smoothstep(0.02, 0.18, y) * smoothstep(0.95, 0.45, y);

                    // Sunlit golden underside / rim on clouds facing the sun
                    float rimLight = saturate((c1 - c2) * 3.5 + sunDot * 0.75);
                    half3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudLitColor.rgb, smoothstep(0.2, 0.82, rimLight));
                    cloudCol += _SunColor.rgb * pow(sunDot, 8.0) * 0.25;

                    sky = lerp(sky, cloudCol, cloudMask * 0.85);
                }

                // Crisp twinkling pinprick twilight stars high in the indigo sky
                if (y > 0.24)
                {
                    float2 starPos = (dir.xz / (y + 0.35)) * 68.0;
                    float2 starGrid = floor(starPos);
                    float2 starLocal = frac(starPos) - 0.5;
                    float rnd = Hash21(starGrid);
                    if (rnd > 0.986)
                    {
                        float2 jitter = float2(Hash21(starGrid + 11.3), Hash21(starGrid + 27.9)) - 0.5;
                        float d = length(starLocal - jitter * 0.55);
                        float starDot = smoothstep(0.13, 0.01, d);
                        float twinkle = 0.55 + 0.45 * sin(t * (2.5 + rnd * 6.0) + rnd * 40.0);
                        float starFade = smoothstep(0.24, 0.62, y);
                        sky += half3(1.0, 0.95, 0.84) * (starDot * twinkle * starFade * _StarIntensity * 1.4);
                    }
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
