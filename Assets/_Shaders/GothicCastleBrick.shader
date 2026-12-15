Shader "MagicGame/GothicCastleBrick"
{
    Properties
    {
        _BrickColorA ("Brick Slate Base", Color) = (0.28, 0.30, 0.39, 1.0)
        _BrickColorB ("Brick Weathered Variant", Color) = (0.20, 0.21, 0.29, 1.0)
        _MortarColor ("Mortar Crevice Color", Color) = (0.08, 0.08, 0.13, 1.0)
        _ShadowColor ("Gothic Shadow Tint", Color) = (0.14, 0.16, 0.30, 1.0)
        _HighlightColor ("Dusk Sun Highlight", Color) = (1.0, 0.84, 0.68, 1.0)
        [HDR] _RimColor ("Rim Highlight", Color) = (1.25, 0.65, 0.36, 1.0)
        _RimStrength ("Rim Strength", Range(0.0, 1.5)) = 0.45
        _BrickScale ("Brick Scale (Width, Height)", Vector) = (0.95, 1.85, 0, 0)
        _MortarWidth ("Mortar Groove Width", Range(0.01, 0.16)) = 0.055
        _BevelStrength ("Brick Edge Bevel Strength", Range(0.0, 1.5)) = 0.85
        _SnowAmount ("Top Frost/Snow Dusting", Range(0.0, 1.0)) = 0.48
        _SnowColor ("Frost/Snow Color", Color) = (0.82, 0.87, 0.96, 1.0)
        _ToonThreshold ("Toon Shadow Threshold", Range(-0.5, 0.5)) = 0.06
        _ToonSmoothness ("Toon Softness", Range(0.01, 0.35)) = 0.12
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
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BrickColorA;
                half4 _BrickColorB;
                half4 _MortarColor;
                half4 _ShadowColor;
                half4 _HighlightColor;
                half4 _RimColor;
                float _RimStrength;
                float4 _BrickScale;
                float _MortarWidth;
                float _BevelStrength;
                float _SnowAmount;
                half4 _SnowColor;
                float _ToonThreshold;
                float _ToonSmoothness;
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
                float  fogFactor   : TEXCOORD2;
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

            // Evaluates staggered running-bond castle masonry:
            // returns float4(mortarMask, brickIDHash, bevelGradX, bevelGradY)
            float4 SampleBricks2D(float2 p, float2 scale, float mortar)
            {
                float2 uv = p * scale;
                float row = floor(uv.y);
                // Offset odd courses by half a brick + slight irregular gothic stone variation
                float rowOffset = fmod(abs(row), 2.0) * 0.5 + (Hash21(float2(row, 3.7)) - 0.5) * 0.14;
                uv.x += rowOffset;

                float2 cellId = floor(uv);
                float2 f = frac(uv);

                // Subtle hand-hewn chip noise along brick borders
                float chip = (ValueNoise(p * 4.5) - 0.5) * 0.032;
                float mx = mortar * 0.65;
                float my = mortar;

                float edgeX = min(f.x, 1.0 - f.x) + chip;
                float edgeY = min(f.y, 1.0 - f.y) + chip;

                float maskX = smoothstep(mx * 0.5, mx * 1.4, edgeX);
                float maskY = smoothstep(my * 0.5, my * 1.4, edgeY);
                float brickMask = maskX * maskY;

                // Bevel gradient near brick edges so directional & brazier lights catch stone chamfers!
                float bevelW = mortar * 3.0;
                float gx = (1.0 - smoothstep(0.0, bevelW, f.x)) - (1.0 - smoothstep(0.0, bevelW, 1.0 - f.x));
                float gy = (1.0 - smoothstep(0.0, bevelW, f.y)) - (1.0 - smoothstep(0.0, bevelW, 1.0 - f.y));

                float idHash = Hash21(cellId);
                return float4(brickMask, idHash, gx, gy);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 nWS = normalize(IN.normalWS);
                float3 absN = abs(nWS);
                float3 triW = pow(absN, 6.0);
                triW /= max(triW.x + triW.y + triW.z, 0.0001);

                // Triplanar masonry projection (front/back XY, side ZY, top/bottom XZ flagstones)
                float4 bXY = SampleBricks2D(IN.positionWS.xy, _BrickScale.xy, _MortarWidth);
                float4 bZY = SampleBricks2D(IN.positionWS.zy, _BrickScale.xy, _MortarWidth);
                float4 bXZ = SampleBricks2D(IN.positionWS.xz, _BrickScale.xx * 0.95, _MortarWidth * 0.9);

                float brickMask = bXY.x * triW.z + bZY.x * triW.x + bXZ.x * triW.y;
                float brickHash = bXY.y * triW.z + bZY.y * triW.x + bXZ.y * triW.y;

                // Subtle surface stone grain
                float grain = ValueNoise(IN.positionWS.xy * 3.8 + IN.positionWS.z * 2.1);

                // Perturb world normal along brick bevels for crisp carved stone relief!
                float3 bevelN = float3(
                    bXY.z * triW.z + bXZ.z * triW.y,
                    bXY.w * triW.z + bZY.w * triW.x,
                    bZY.z * triW.x + bXZ.w * triW.y
                );
                float3 bumpedN = normalize(nWS + bevelN * (_BevelStrength * 0.38));

                // Individual stone block tint + dark mortar crevices
                half3 stoneCol = lerp(_BrickColorB.rgb, _BrickColorA.rgb, brickHash);
                stoneCol *= (0.88 + grain * 0.24);
                half3 albedo = lerp(_MortarColor.rgb, stoneCol, brickMask);

                // Stylized Spade-Kingdom frost / light snow dusting on top-facing horizontal ledges
                float snowNoise = ValueNoise(IN.positionWS.xz * 0.85 + 7.1);
                float snowMask = smoothstep(0.62, 0.88, nWS.y + (snowNoise - 0.5) * 0.22) * _SnowAmount;
                snowMask = smoothstep(0.18, 0.55, snowMask);
                albedo = lerp(albedo, _SnowColor.rgb, snowMask);
                bumpedN = normalize(lerp(bumpedN, nWS, snowMask * 0.75));

                // Main directional light + gothic cel-shaded shadow band
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                float ndotl = dot(bumpedN, mainLight.direction);
                float litBand = smoothstep(_ToonThreshold - _ToonSmoothness, _ToonThreshold + _ToonSmoothness, ndotl);
                float shadowAtten = lerp(0.22, 1.0, mainLight.shadowAttenuation);
                float toonLight = litBand * shadowAtten;

                half3 shadowCol = albedo * _ShadowColor.rgb;
                half3 litCol = albedo * _HighlightColor.rgb * mainLight.color;
                half3 color = lerp(shadowCol, litCol, toonLight);

                // Ambient dusk sky bounce
                color += SampleSH(bumpedN) * albedo * 0.30;

                // Crisp rim highlight along sunset edges (enhanced slightly on frost edges)
                float3 viewDirWS = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float fresnel = pow(1.0 - saturate(dot(bumpedN, viewDirWS)), 3.0);
                float sunRim = saturate(ndotl * 0.5 + 0.65);
                color += _RimColor.rgb * (fresnel * _RimStrength * sunRim * (1.0 + snowMask * 0.4));

                // Additional point lights (roaring iron fire-braziers + Cleave/Aard flashes!)
                #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS);
                    float addNdotL = saturate(dot(bumpedN, addLight.direction) * 0.72 + 0.28);
                    float atten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                    color += albedo * addLight.color * (addNdotL * atten);
                }
                #endif

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                return OUT;
            }

            half4 ShadowPassFragment(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthOnlyFragment(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
