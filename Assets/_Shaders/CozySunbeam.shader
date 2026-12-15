Shader "MagicGame/CozySunbeam"
{
    Properties
    {
        [HDR] _BeamColor ("Sunbeam HDR Tint", Color) = (1.15, 0.78, 0.38, 0.14)
        _ShimmerSpeed ("Shimmer Speed", Float) = 0.6
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+1"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _MagicUnscaledTime;

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColor;
                float _ShimmerSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = (_MagicUnscaledTime > 0.0001) ? _MagicUnscaledTime : _Time.y;
                float sideFade = sin(IN.uv.x * 3.14159);
                sideFade = pow(saturate(sideFade), 2.2);

                float vertFade = smoothstep(0.0, 0.32, IN.uv.y) * smoothstep(1.0, 0.15, IN.uv.y);
                float rays = 0.75 + 0.25 * sin(IN.uv.x * 18.0 + t * _ShimmerSpeed);

                float alpha = sideFade * vertFade * rays * _BeamColor.a;
                return half4(_BeamColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
