Shader "MagicGame/AnimeAfterimage"
{
    Properties
    {
        [HDR] _RimColor ("Rim HDR Color", Color) = (0.4, 2.8, 5.5, 1.0)
        [HDR] _CoreColor ("Core Tint", Color) = (0.08, 0.35, 0.8, 1.0)
        _FresnelPower ("Fresnel Sharpness", Range(0.5, 5.0)) = 2.0
        _Alpha ("Ghost Alpha", Range(0.0, 1.0)) = 0.75
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+2"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "AnimeAfterimage"
            Blend SrcAlpha One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _CoreColor;
                float _FresnelPower;
                float _Alpha;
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
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float ndotv = saturate(dot(normalize(IN.normalWS), viewDir));
                float fresnel = pow(1.0 - ndotv, _FresnelPower);

                // Subtle anime horizontal speed-scan bands
                float scan = 0.75 + 0.25 * sin(IN.positionWS.y * 42.0);
                half3 col = (_CoreColor.rgb * 0.35 + _RimColor.rgb * fresnel * 1.35) * scan;
                float alpha = saturate((0.2 + fresnel * 0.9) * _Alpha);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
