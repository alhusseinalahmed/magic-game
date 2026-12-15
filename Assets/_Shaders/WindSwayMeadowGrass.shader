Shader "MagicGame/WindSwayMeadowGrass"
{
    Properties
    {
        _RootColor ("Grass Root Color", Color) = (0.12, 0.42, 0.14, 1.0)
        _TipColor ("Grass Sunlit Tip Color", Color) = (0.48, 0.84, 0.20, 1.0)
        _WindSpeed ("Wind Speed", Float) = 2.4
        _WindStrength ("Wind Sway Amount", Range(0.0, 0.45)) = 0.14
        _WindWaveScale ("Wind Wave Frequency", Float) = 0.52
        _ShadowTint ("Shadow Tint", Color) = (0.44, 0.62, 0.72, 1.0)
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Global real-time interactive grass uniforms driven by AnimeVFXLibrary
            float  _MagicUnscaledTime;
            float4 _GrassPlayerPos;       // xyz = player feet, w = parting radius
            float4 _GrassWaves[4];        // xyz = wave origin, w = current expanding radius
            float4 _GrassWaveParams[4];   // x = strength, y = ring width, z = dirBiasX, w = unused

            CBUFFER_START(UnityPerMaterial)
                half4 _RootColor;
                half4 _TipColor;
                float _WindSpeed;
                float _WindStrength;
                float _WindWaveScale;
                half4 _ShadowTint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float2 uv          : TEXCOORD1;
                float  windGust    : TEXCOORD2;
                float  waveFlash   : TEXCOORD3;
                float  fogFactor   : TEXCOORD4;
                half4  color       : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float swayMask = IN.uv.y * IN.uv.y;

                // 1. Ambient traveling sunlit breeze wave
                float wavePhase = posWS.x * _WindWaveScale + posWS.z * (_WindWaveScale * 0.72) + _Time.y * _WindSpeed;
                float gust = sin(wavePhase) * 0.7 + sin(wavePhase * 2.15 + 1.3) * 0.3;

                float2 totalPushXZ = float2(gust * _WindStrength, gust * _WindStrength * 0.38);
                float totalFlattenY = 0.0;
                float waveHighlight = 0.0;

                // 2. Smooth player boot/slide parting
                if (_GrassPlayerPos.w > 0.01)
                {
                    float3 toBladeP = posWS - _GrassPlayerPos.xyz;
                    float vertMask = saturate(1.0 - abs(toBladeP.y) / 1.85);
                    float distP = length(toBladeP.xz);
                    float partMask = saturate(1.0 - distP / _GrassPlayerPos.w) * vertMask;
                    if (partMask > 0.001)
                    {
                        float2 awayDir = (distP > 0.01) ? (toBladeP.xz / distP) : float2(1.0, 0.0);
                        float push = partMask * partMask * 0.52;
                        totalPushXZ += awayDir * push;
                        totalFlattenY += push * 0.55;
                    }
                }

                // 3. Expanding spell & landing shockwave ripples (Aard, Ground-Slam, Cleave, Hard Land!)
                for (int w = 0; w < 4; w++)
                {
                    float strength = _GrassWaveParams[w].x;
                    if (strength <= 0.005) continue;

                    float3 wOrigin = _GrassWaves[w].xyz;
                    float wRadius = _GrassWaves[w].w;
                    float wWidth = max(0.5, _GrassWaveParams[w].y);
                    float dirBiasX = _GrassWaveParams[w].z;

                    float3 diff = posWS - wOrigin;
                    float heightMask = saturate(1.0 - abs(diff.y) / 5.5);
                    float distXZ = length(diff.xz);

                    // Crisp traveling shockwave crest with gentle trailing wake
                    float ringDist = abs(distXZ - wRadius);
                    float ringMask = saturate(1.0 - ringDist / wWidth);
                    ringMask = ringMask * ringMask * heightMask;

                    if (ringMask > 0.001)
                    {
                        float2 radialDir = (distXZ > 0.01) ? (diff.xz / distXZ) : float2(1.0, 0.0);
                        float2 pushDir = radialDir;
                        float coneMask = 1.0;

                        // Directional wave (e.g. Aard cone blast!) sweeps grass strongly forward in the blast direction
                        if (abs(dirBiasX) > 0.05)
                        {
                            float2 blastDir = normalize(float2(dirBiasX, 0.0));
                            float align = dot(radialDir, blastDir);
                            coneMask = smoothstep(-0.25, 0.45, align);
                            pushDir = normalize(lerp(radialDir, blastDir, 0.65));
                        }

                        float waveForce = ringMask * coneMask * strength;
                        float tAnim = (_MagicUnscaledTime > 0.001) ? _MagicUnscaledTime : _Time.y;
                        float violentWhip = sin(tAnim * 48.0 + posWS.x * 4.5 + posWS.z * 3.7) * 0.24 * waveForce;
                        totalPushXZ += pushDir * (waveForce * 1.15) + float2(-pushDir.y, pushDir.x) * violentWhip;
                        totalFlattenY += waveForce * 0.72;
                        waveHighlight = max(waveHighlight, saturate(waveForce * 0.85));
                    }
                }

                // Clamp displacement so blades whip violently flat during big Cleaves without exploding
                float pushLen = length(totalPushXZ);
                if (pushLen > 1.38)
                    totalPushXZ = (totalPushXZ / pushLen) * 1.38;

                posWS.x += totalPushXZ.x * swayMask;
                posWS.z += totalPushXZ.y * swayMask;
                posWS.y -= min(totalFlattenY, 0.64) * swayMask;

                OUT.positionWS = posWS;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.windGust = gust;
                OUT.waveFlash = waveHighlight;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Alpha > 0.5 = slender grass blade; Alpha <= 0.5 = wildflower blossom
                half3 grassCol = lerp(_RootColor.rgb, _TipColor.rgb, saturate(IN.uv.y)) * IN.color.rgb;
                // Sunlit breeze sheen + bright shockwave ripple highlight as spells sweep through grass!
                grassCol += half3(0.11, 0.15, 0.02) * saturate(IN.windGust * 0.5 + 0.5) * IN.uv.y;
                grassCol += half3(0.22, 0.30, 0.12) * IN.waveFlash * IN.uv.y;

                half3 flowerCol = IN.color.rgb * (0.90 + 0.22 * IN.uv.y);
                half3 albedo = (IN.color.a > 0.5) ? grassCol : flowerCol;

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float shadow = lerp(0.55, 1.0, mainLight.shadowAttenuation);

                half3 lit = albedo * lerp(_ShadowTint.rgb, mainLight.color, shadow);
                lit = MixFog(lit, IN.fogFactor);
                return half4(lit, 1.0);
            }
            ENDHLSL
        }
    }
}
