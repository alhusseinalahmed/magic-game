Shader "MagicGame/StylizedLowPolyToon"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.78, 0.72, 0.64, 1.0)
        _ShadowColor ("Shadow Tint (Cozy Violet)", Color) = (0.32, 0.25, 0.48, 1.0)
        _HighlightColor ("Sun Highlight Tint", Color) = (1.0, 0.92, 0.78, 1.0)
        [HDR] _RimColor ("Golden Rim Light", Color) = (1.15, 0.78, 0.38, 1.0)
        _RimPower ("Rim Sharpness", Range(1.0, 8.0)) = 3.2
        _RimStrength ("Rim Strength", Range(0.0, 1.5)) = 0.42
        _ToonThreshold ("Shadow Threshold", Range(-0.5, 0.5)) = 0.08
        _ToonSmoothness ("Shadow Softness", Range(0.01, 0.4)) = 0.12
        _WorldGradStrength ("World Height Gradient", Range(0.0, 0.5)) = 0.14
        [HDR] _EmissionColor ("HDR Emission", Color) = (0, 0, 0, 1)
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
                half4 _BaseColor;
                half4 _ShadowColor;
                half4 _HighlightColor;
                half4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float _ToonThreshold;
                float _ToonSmoothness;
                float _WorldGradStrength;
                half4 _EmissionColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float  fogFactor   : TEXCOORD2;
                half4  color       : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS);
                float3 viewDirWS = normalize(_WorldSpaceCameraPos - IN.positionWS);

                // Support optional per-vertex color variation (defaults to white on standard meshes)
                half3 albedo = _BaseColor.rgb * IN.color.rgb;

                // Subtle painterly top-bright / bottom-deep world gradient
                float upBias = saturate(normalWS.y * 0.5 + 0.5);
                albedo *= lerp(1.0 - _WorldGradStrength, 1.0 + _WorldGradStrength * 0.65, upBias);

                // Main directional golden-hour light + crisp soft toon ramp
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                float ndotl = dot(normalWS, mainLight.direction);
                float litBand = smoothstep(_ToonThreshold - _ToonSmoothness, _ToonThreshold + _ToonSmoothness, ndotl);
                float shadowAtten = lerp(0.25, 1.0, mainLight.shadowAttenuation);
                float toonLight = litBand * shadowAtten;

                // Cozy violet-indigo shadow color instead of flat dark grey
                half3 shadowCol = albedo * _ShadowColor.rgb;
                half3 litCol = albedo * _HighlightColor.rgb * mainLight.color;
                half3 color = lerp(shadowCol, litCol, toonLight);

                // Warm top ambient sky bounce
                half3 ambientBounce = SampleSH(normalWS) * albedo * 0.28;
                color += ambientBounce;

                // Golden-hour anime rim highlight on sunlit silhouettes
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _RimPower);
                float sunRimMask = saturate(ndotl * 0.5 + 0.65);
                color += _RimColor.rgb * (fresnel * _RimStrength * sunRimMask);

                // Additional point lights (cozy lanterns + Cleave/Aard dynamic flash lights!)
                #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS);
                    float addNdotL = saturate(dot(normalWS, addLight.direction) * 0.65 + 0.35);
                    float atten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                    color += albedo * addLight.color * (addNdotL * atten);
                }
                #endif

                color += _EmissionColor.rgb;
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
