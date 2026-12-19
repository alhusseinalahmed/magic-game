Shader "MagicGame/CozyMedievalMineBlock"
{
    Properties
    {
        _BaseColor ("Base Tint", Color) = (1, 1, 1, 1)
        _EarthTex ("Hand-Painted Soil/Terrain Texture", 2D) = "white" {}
        _StoneTex ("Hand-Painted Rock/Brick Texture", 2D) = "white" {}
        _BumpMap ("Stylized Rock Normal Map", 2D) = "bump" {}
        _TexScale ("World Texture Scale", Float) = 0.24
        _TexContrast ("Texture Contrast", Range(0.2, 1.5)) = 0.85
        _BumpStrength ("Normal Bump Strength", Range(0.0, 1.5)) = 0.65
        _ShadowColor ("Cozy Shadow Tint", Color) = (0.36, 0.30, 0.44, 1.0)
        _HighlightColor ("Warm Sun Tint", Color) = (1.0, 0.96, 0.88, 1.0)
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_EarthTex); SAMPLER(sampler_EarthTex);
            TEXTURE2D(_StoneTex); SAMPLER(sampler_StoneTex);
            TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _TexScale;
                float _TexContrast;
                float _BumpStrength;
                half4 _ShadowColor;
                half4 _HighlightColor;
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
                // Seamless world-space UV mapping so adjacent blocks blend into natural handcrafted stone & earth!
                float3 nWS = normalize(IN.normalWS);
                float2 uv = (abs(nWS.y) > 0.7)
                    ? IN.positionWS.xz * _TexScale
                    : (abs(nWS.x) > 0.7 ? IN.positionWS.zy * _TexScale : IN.positionWS.xy * _TexScale);

                half3 earthSample = SAMPLE_TEXTURE2D(_EarthTex, sampler_EarthTex, uv * 0.85).rgb;
                half3 stoneSample = SAMPLE_TEXTURE2D(_StoneTex, sampler_StoneTex, uv * 1.15).rgb;

                // Blend smoothly between earthy soil texture near surface (IN.color.a ~ 0) and carved medieval stone deeper (IN.color.a ~ 1)
                half stoneMix = saturate(IN.color.a);
                half3 rawTex = lerp(earthSample, stoneSample, stoneMix);
                half3 detail = lerp(half3(1, 1, 1), rawTex * 1.38, _TexContrast);

                // Subtle hand-painted bump normal perturbation in world XY
                half3 bumpTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv * 1.15), _BumpStrength);
                float3 perturbedN = normalize(nWS + float3(bumpTS.x, bumpTS.y, 0.0) * 0.45);

                half3 albedo = _BaseColor.rgb * IN.color.rgb * detail;

                // Crisp stylized directional lighting (fast, zero heavy shadow cascade sampling!)
                Light mainLight = GetMainLight();
                float ndotl = dot(perturbedN, mainLight.direction);
                float litBand = smoothstep(-0.12, 0.35, ndotl);

                half3 color = lerp(albedo * _ShadowColor.rgb, albedo * _HighlightColor.rgb * mainLight.color, litBand);
                color += SampleSH(perturbedN) * albedo * 0.32;

                // Nearby warm lanterns / Geode glow point lights (culled to 3-5 nearby lights for locked high FPS!)
                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint i = 0u; i < lightCount; ++i)
                {
                    Light addLight = GetAdditionalLight(i, IN.positionWS);
                    float addNdotL = saturate(dot(perturbedN, addLight.direction) * 0.65 + 0.35);
                    color += albedo * addLight.color * (addLight.distanceAttenuation * addNdotL * 0.75);
                }
                #endif

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
