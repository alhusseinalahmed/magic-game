Shader "MagicGame/SunlitFoliageToon"
{
    Properties
    {
        _SunlitTopColor ("Sunlit Yellow-Lime Top", Color) = (0.72, 0.84, 0.24, 1.0)
        _MidLeafColor ("Lush Mid Emerald", Color) = (0.24, 0.58, 0.22, 1.0)
        _DeepShadowColor ("Cool Shaded Canopy", Color) = (0.12, 0.30, 0.28, 1.0)
        _RimColor ("Sunlit Canopy Rim", Color) = (0.85, 0.94, 0.45, 1.0)
        _RimStrength ("Rim Strength", Range(0.0, 1.2)) = 0.35
        _FlutterSpeed ("Leaf Breeze Speed", Float) = 1.9
        _FlutterAmount ("Leaf Breeze Amount", Range(0.0, 0.15)) = 0.045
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

            // Global real-time spell shockwave uniforms driven by AnimeVFXLibrary
            float  _MagicUnscaledTime;
            float4 _GrassWaves[4];        // xyz = wave origin, w = current expanding radius
            float4 _GrassWaveParams[4];   // x = strength, y = ring width, z = dirBiasX, w = unused

            CBUFFER_START(UnityPerMaterial)
                half4 _SunlitTopColor;
                half4 _MidLeafColor;
                half4 _DeepShadowColor;
                half4 _RimColor;
                float _RimStrength;
                float _FlutterSpeed;
                float _FlutterAmount;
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
                float  waveFlash   : TEXCOORD3;
                half4  color       : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float tAnim = (_MagicUnscaledTime > 0.001) ? _MagicUnscaledTime : _Time.y;
                float wave = sin(posWS.x * 1.4 + posWS.y * 1.1 + _Time.y * _FlutterSpeed);
                posWS.x += wave * _FlutterAmount;
                posWS.y += cos(posWS.z * 1.3 + _Time.y * _FlutterSpeed * 0.8) * (_FlutterAmount * 0.4);

                // Shockwave tree recoil & violent canopy shudder from Cleave, Aard, and Ground-Slam!
                float3 shockPush = float3(0.0, 0.0, 0.0);
                float shockFlash = 0.0;
                float heightFlex = saturate((posWS.y - 1.2) / 4.5);

                for (int w = 0; w < 4; w++)
                {
                    float strength = _GrassWaveParams[w].x;
                    if (strength <= 0.005) continue;

                    float3 wOrigin = _GrassWaves[w].xyz;
                    float wRadius = _GrassWaves[w].w;
                    float wWidth = max(1.5, _GrassWaveParams[w].y * 1.65);
                    float dirBiasX = _GrassWaveParams[w].z;

                    float3 diff = posWS - wOrigin;
                    // Trees sit behind the Z=0 path (Z ~ 4..14), so scale Z distance gently for wide anime shockwave reach
                    float distEff = length(float3(diff.x, diff.y * 0.45, diff.z * 0.55));
                    float ringDist = abs(distEff - wRadius);
                    float ringMask = saturate(1.0 - ringDist / wWidth);
                    ringMask = ringMask * ringMask;

                    if (ringMask > 0.001)
                    {
                        float3 awayDir = (distEff > 0.01) ? normalize(float3(diff.x, diff.y * 0.35 + 0.25, diff.z * 0.5)) : float3(1.0, 0.2, 0.0);
                        if (abs(dirBiasX) > 0.05)
                            awayDir = normalize(lerp(awayDir, float3(dirBiasX, 0.18, 0.25), 0.6));

                        float force = ringMask * strength * (0.45 + 0.55 * heightFlex);
                        // High-frequency violent branch shudder + directional blast bend
                        float shudderX = sin(tAnim * 44.0 + posWS.x * 2.9 + posWS.y * 2.1) * 0.34;
                        float shudderY = cos(tAnim * 38.0 + posWS.z * 3.2 - posWS.x * 1.7) * 0.24;

                        shockPush += awayDir * (force * 0.72) + float3(shudderX, shudderY, shudderX * 0.5) * force;
                        shockFlash = max(shockFlash, saturate(force * 0.65));
                    }
                }

                float shockLen = length(shockPush);
                if (shockLen > 1.35)
                    shockPush = (shockPush / shockLen) * 1.35;
                posWS += shockPush;

                OUT.positionWS = posWS;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                OUT.waveFlash = shockFlash;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 nWS = normalize(IN.normalWS);
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                float ndotl = dot(nWS, mainLight.direction);
                float sunFactor = saturate(ndotl * 0.55 + 0.45) * lerp(0.55, 1.0, mainLight.shadowAttenuation);
                float upSun = saturate(nWS.y * 0.5 + 0.5) * 0.45 + sunFactor * 0.55;

                // Ghibli 3-tone foliage gradient: cool deep underside -> lush green -> sunlit yellow-lime top!
                half3 col = lerp(_DeepShadowColor.rgb, _MidLeafColor.rgb, smoothstep(0.18, 0.58, upSun));
                col = lerp(col, _SunlitTopColor.rgb, smoothstep(0.58, 0.90, upSun));
                col *= IN.color.rgb * mainLight.color;

                float fresnel = pow(1.0 - saturate(dot(nWS, viewDir)), 3.0);
                col += _RimColor.rgb * (fresnel * _RimStrength * saturate(ndotl * 0.5 + 0.6));
                // Flash of backlit sunlit sheen when a spell shockwave whips through the canopy
                col += half3(0.28, 0.34, 0.12) * IN.waveFlash;

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, _LightDirection));
                return OUT;
            }
            half4 ShadowPassFragment(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
