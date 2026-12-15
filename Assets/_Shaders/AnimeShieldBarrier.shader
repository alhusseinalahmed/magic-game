Shader "MagicGame/AnimeShieldBarrier"
{
    Properties
    {
        [HDR] _RimColor ("Shield Rim HDR", Color) = (0.35, 2.8, 5.5, 1.0)
        [HDR] _HitFlashColor ("Hit Flash HDR", Color) = (5.0, 5.0, 5.0, 1.0)
        _CoreAlpha ("Interior Alpha", Range(0.0, 0.5)) = 0.08
        _FresnelPower ("Rim Sharpness", Range(1.0, 6.0)) = 2.6
        _HexScale ("Arcane Pattern Scale", Float) = 6.5
        _HitFlash ("Hit Flash Amount", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+12"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _MagicUnscaledTime;

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _HitFlashColor;
                float _CoreAlpha;
                float _FresnelPower;
                float _HexScale;
                float _HitFlash;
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
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float fresnel = pow(1.0 - saturate(dot(n, v)), _FresnelPower);

                // Animated arcane lattice bands across the barrier dome
                float bands = abs(sin((IN.positionWS.y * _HexScale - t * 2.4))) * abs(sin((IN.positionWS.x * _HexScale + t * 1.1)));
                float lattice = smoothstep(0.55, 0.92, bands) * 0.45;
                float pulse = 0.85 + 0.15 * sin(t * 5.0);

                half3 col = lerp(_RimColor.rgb, _HitFlashColor.rgb, _HitFlash) * pulse;
                float alpha = saturate(_CoreAlpha + fresnel * 0.85 + lattice * (0.25 + fresnel * 0.65) + _HitFlash * 0.65);
                return half4(col * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
