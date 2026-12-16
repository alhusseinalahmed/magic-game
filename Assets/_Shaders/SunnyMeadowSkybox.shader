Shader "MagicGame/SunnyMeadowSkybox"
{
    Properties
    {
        _ZenithColor ("Sky Zenith (Cerulean)", Color) = (0.36, 0.58, 0.88, 1.0)
        _MidSkyColor ("Mid Sky (Airy Pastel Blue)", Color) = (0.62, 0.78, 0.96, 1.0)
        _HorizonColor ("Horizon (Misty Blue-White)", Color) = (0.86, 0.92, 0.98, 1.0)
        _GroundColor ("Below Horizon Meadow Mist", Color) = (0.62, 0.76, 0.84, 1.0)
        [HDR] _SunColor ("Warm Daylight Sun", Color) = (2.4, 2.25, 1.85, 1.0)
        _SunDirection ("Sun Direction", Vector) = (-0.42, 0.58, 0.70, 0.0)
        _CloudColor ("Cloud White", Color) = (1.0, 0.99, 0.97, 1.0)
        _CloudShadow ("Cloud Soft Blue Shadow", Color) = (0.76, 0.84, 0.94, 1.0)
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.42
        _CloudSpeed ("Cloud Drift Speed", Float) = 0.008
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

            float  _MagicUnscaledTime;
            float4 _SkyPunchShock; // x = dirX (-1..1), y = strength (0..1), z = radius (0..3.5), w = cloudPart (0..1)

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                float4 _SunDirection;
                half4 _CloudColor;
                half4 _CloudShadow;
                float _CloudCoverage;
                float _CloudSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 dirWS : TEXCOORD0; };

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
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x),
                    f.y);
            }

            float CloudFbm(float2 p)
            {
                float v = 0.0;
                float a = 0.55;
                for (int k = 0; k < 4; k++)
                {
                    v += a * ValueNoise(p);
                    p = p * 2.05 + float2(11.3, 7.7);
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

                half3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, smoothstep(0.0, 0.35, saturate(y)));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.28, 0.85, saturate(y)));
                sky = lerp(_GroundColor.rgb, sky, smoothstep(-0.15, 0.04, y));

                float sunDot = saturate(dot(dir, sunDir));
                sky += _SunColor.rgb * (pow(sunDot, 7.0) * 0.16 + pow(sunDot, 48.0) * 0.45);
                float disc = smoothstep(0.9975, 0.9988, sunDot);
                sky += _SunColor.rgb * disc * 1.4;

                if (y > 0.03)
                {
                    float2 cUV = dir.xz / (y + 0.28) * 1.25 + float2(t * _CloudSpeed, t * _CloudSpeed * 0.3);

                    // One Punch Man Serious Punch sky-splitting shockwave!
                    float shockStrength = _SkyPunchShock.y;
                    float skyHalo = 0.0;
                    float cloudClear = 0.0;
                    if (shockStrength > 0.005)
                    {
                        float punchDirX = _SkyPunchShock.x;
                        float shockRad = _SkyPunchShock.z;
                        // Project sky direction into a horizontal shock-canyon aligned with the punch!
                        float2 skyOrigin = float2(punchDirX * 0.28, 0.28);
                        float2 rel = float2(dir.x - skyOrigin.x, (dir.y - skyOrigin.y) * 1.35);
                        float dist = length(rel);

                        // Expanding luminous shockwave ring rippling across the sky
                        float ring = exp(-pow((dist - shockRad * 0.55) / 0.14, 2.0)) * shockStrength;
                        skyHalo = ring * 0.42;

                        // Directional cloud parting canyon blown open along the punch vector!
                        float alongPunch = (dir.x * punchDirX + 0.35);
                        float canyonBand = exp(-pow((dir.y - 0.32) / 0.24, 2.0)) * smoothstep(-0.15, 0.65, alongPunch);
                        float waveFront = smoothstep(shockRad * 0.85, 0.0, dist);
                        float partMask = saturate((canyonBand * 0.85 + waveFront * 0.55) * _SkyPunchShock.w);

                        // Push cloud UVs violently outward away from the shockwave center
                        float2 pushDir = (dist > 0.001) ? (rel / dist) : float2(punchDirX, 0.2);
                        cUV -= pushDir * (partMask * 1.65) + float2(punchDirX * shockStrength * 0.65, 0.0);
                        cloudClear = partMask * 0.88;
                    }

                    float c1 = CloudFbm(cUV);
                    float c2 = CloudFbm(cUV * 1.3 + float2(0.15, -0.1));
                    float thr = 1.0 - _CloudCoverage;
                    float mask = smoothstep(thr, thr + 0.18, c1) * smoothstep(0.03, 0.18, y) * smoothstep(0.95, 0.5, y);
                    mask *= saturate(1.0 - cloudClear);
                    half3 cCol = lerp(_CloudShadow.rgb, _CloudColor.rgb, smoothstep(0.25, 0.8, saturate((c1 - c2) * 3.0 + 0.55)));
                    sky = lerp(sky, cCol, mask * 0.85);
                    sky += half3(1.0, 0.96, 0.86) * skyHalo;
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
