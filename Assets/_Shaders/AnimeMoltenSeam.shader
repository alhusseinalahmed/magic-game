Shader "MagicGame/AnimeMoltenSeam"
{
    Properties
    {
        _BaseColor ("Charred Crust Color", Color) = (0.07, 0.05, 0.05, 1.0)
        [HDR] _EmissionColor ("Fresh Cut HDR Color", Color) = (5.5, 3.4, 0.9, 1.0)
        [HDR] _EmberColor ("Cooled Ember Vein HDR", Color) = (2.8, 0.42, 0.04, 1.0)
        _CoolProgress ("Cooling Progress (0=White-Hot, 1=Cracked Embers)", Range(0.0, 1.0)) = 0.0
        _CrackScale ("World Crack Scale", Float) = 4.2
        _PulseSpeed ("Ember Pulse Speed", Float) = 3.2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "AnimeMoltenSeam"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _MagicUnscaledTime;

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmissionColor;
                half4 _EmberColor;
                float _CoolProgress;
                float _CrackScale;
                float _PulseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
            };

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // Cellular Voronoi distance to cell border = crisp magma cracks
            float VoronoiEdge(float2 x)
            {
                float2 n = floor(x);
                float2 f = frac(x);

                float md = 8.0;
                float2 mr = 0.0;
                float2 mg = 0.0;

                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2(i, j);
                        float2 o = Hash22(n + g);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md)
                        {
                            md = d;
                            mr = r;
                            mg = g;
                        }
                    }
                }

                float edgeDist = 8.0;
                for (int j2 = -1; j2 <= 1; j2++)
                {
                    for (int i2 = -1; i2 <= 1; i2++)
                    {
                        float2 g = mg + float2(i2, j2);
                        float2 o = Hash22(n + g);
                        float2 r = g + o - f;
                        if (dot(mr - r, mr - r) > 0.0001)
                        {
                            edgeDist = min(edgeDist, dot(0.5 * (mr + r), normalize(r - mr)));
                        }
                    }
                }
                return edgeDist;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionHCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = (_MagicUnscaledTime > 0.0001) ? _MagicUnscaledTime : _Time.y;

                // Triplanar-blended Voronoi so cut caps look sharp at any 360-degree slice angle
                float3 n = abs(normalize(IN.normalWS));
                float3 w = pow(n, 4.0);
                w /= max(w.x + w.y + w.z, 0.0001);

                float2 pXY = IN.positionWS.xy * _CrackScale;
                float2 pXZ = IN.positionWS.xz * _CrackScale;
                float2 pYZ = IN.positionWS.yz * _CrackScale;

                float edge = VoronoiEdge(pXY) * w.z + VoronoiEdge(pXZ) * w.y + VoronoiEdge(pYZ) * w.x;

                // Crack veins glow hottest; crust cools dark as _CoolProgress increases
                float crackWidth = lerp(0.45, 0.11, _CoolProgress);
                float cracks = smoothstep(crackWidth, 0.0, edge);

                // Subtle rim heat glow on angled cut edges
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float fresnel = pow(1.0 - saturate(dot(normalize(IN.normalWS), viewDir)), 2.2);

                float pulse = 0.85 + 0.15 * sin(t * _PulseSpeed + edge * 12.0);
                float freshFlash = pow(1.0 - _CoolProgress, 1.8);

                half3 crust = _BaseColor.rgb * (0.65 + 0.35 * saturate(IN.normalWS.y * 0.5 + 0.5));
                half3 veinGlow = lerp(_EmberColor.rgb, _EmissionColor.rgb, freshFlash * 0.75) * cracks * pulse;
                half3 hotFlood = _EmissionColor.rgb * freshFlash * (0.75 + 0.25 * fresnel);
                half3 rimEmber = _EmberColor.rgb * fresnel * 0.45;

                return half4(crust + veinGlow + hotFlood + rimEmber, 1.0);
            }
            ENDHLSL
        }
    }
}
