Shader "MagicGame/AnimeBurnDissolve"
{
    Properties
    {
        _BaseColor ("Base Surface Color", Color) = (0.35, 0.32, 0.34, 1.0)
        _CharColor ("Charred Ash Color", Color) = (0.06, 0.05, 0.06, 1.0)
        [HDR] _EmberColor ("Outer Ember Flame", Color) = (5.2, 1.15, 0.08, 1.0)
        [HDR] _CoreFlameColor ("White-Hot Burn Edge", Color) = (7.5, 4.8, 1.4, 1.0)
        _BurnProgress ("Burn Progress", Range(0.0, 1.05)) = 0.0
        _NoiseScale ("Burn Pattern Scale", Float) = 3.2
        _EdgeWidth ("Burning Rim Width", Range(0.04, 0.35)) = 0.18
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
        }

        Pass
        {
            Name "AnimeBurnForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float _MagicUnscaledTime;

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _CharColor;
                half4 _EmberColor;
                half4 _CoreFlameColor;
                float _BurnProgress;
                float _NoiseScale;
                float _EdgeWidth;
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
                float3 positionOS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i + float3(0,0,0));
                float n100 = Hash31(i + float3(1,0,0));
                float n010 = Hash31(i + float3(0,1,0));
                float n110 = Hash31(i + float3(1,1,0));
                float n001 = Hash31(i + float3(0,0,1));
                float n101 = Hash31(i + float3(1,0,1));
                float n011 = Hash31(i + float3(0,1,1));
                float n111 = Hash31(i + float3(1,1,1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);
                return lerp(nxy0, nxy1, f.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float tAnim = (_MagicUnscaledTime > 0.001) ? _MagicUnscaledTime : _Time.y;

                // Multi-octave 3D crackling flame noise across the sliced object
                float3 samplePos = IN.positionOS * _NoiseScale + float3(0.0, -tAnim * 0.55, 0.0);
                float n1 = Noise3D(samplePos);
                float n2 = Noise3D(samplePos * 2.4 + 4.7) * 0.45;
                float burnField = saturate((n1 * 0.72 + n2 * 0.28) * 0.85 + 0.08);

                float threshold = _BurnProgress * 1.08;
                float edgeDelta = burnField - threshold;
                clip(edgeDelta);

                // Char the remaining surface darkly ahead of the burning front
                float charZone = 1.0 - smoothstep(_EdgeWidth, _EdgeWidth * 2.6, edgeDelta);
                float emberZone = 1.0 - smoothstep(0.0, _EdgeWidth, edgeDelta);
                float hotCore = 1.0 - smoothstep(0.0, _EdgeWidth * 0.38, edgeDelta);

                Light mainLight = GetMainLight();
                float3 nWS = normalize(IN.normalWS);
                float ndotl = saturate(dot(nWS, mainLight.direction) * 0.5 + 0.5);

                half3 litBase = _BaseColor.rgb * lerp(half3(0.45, 0.42, 0.52), mainLight.color, ndotl);
                half3 surface = lerp(litBase, _CharColor.rgb, saturate(charZone + _BurnProgress * 0.55));

                // Glowing anime orange-gold incineration rim
                float flicker = 0.88 + 0.18 * sin(tAnim * 32.0 + IN.positionWS.x * 8.0 + IN.positionWS.y * 6.0);
                half3 fireGlow = lerp(_EmberColor.rgb, _CoreFlameColor.rgb, hotCore) * (emberZone * flicker);

                half3 finalCol = surface + fireGlow;
                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
}
