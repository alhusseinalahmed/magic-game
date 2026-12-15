Shader "MagicGame/AnimeSoftParticle"
{
    Properties
    {
        [HDR] _TintColor ("HDR Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _ShapeMode ("Shape (0=Orb, 1=Spark, 2=Star, 3=Ring, 4=Puff)", Float) = 0
        _CoreBoost ("Hot Center Boost", Range(0.0, 3.0)) = 1.2
        _Softness ("Edge Softness", Range(0.05, 4.0)) = 1.8
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+8"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "AnimeSoftParticle"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TintColor;
                float _ShapeMode;
                float _CoreBoost;
                float _Softness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                half4  color       : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                float shape = 0.0;
                float core = 0.0;

                if (_ShapeMode < 0.5)
                {
                    // 0: Soft glowing orb
                    shape = pow(saturate(1.0 - r), _Softness);
                    core = pow(saturate(1.0 - r * 1.9), 2.5);
                }
                else if (_ShapeMode < 1.5)
                {
                    // 1: Razor anime spark needle (elongated along X/Y when stretched)
                    float d = length(float2(p.x * 1.0, p.y * 2.1));
                    shape = pow(saturate(1.0 - d), 1.45);
                    core = pow(saturate(1.0 - d * 1.8), 2.2);
                }
                else if (_ShapeMode < 2.5)
                {
                    // 2: 4-point anime star impact flare
                    float ax = abs(p.x);
                    float ay = abs(p.y);
                    float crossH = saturate(1.0 - ax) * exp(-ay * 9.5);
                    float crossV = saturate(1.0 - ay) * exp(-ax * 9.5);
                    float glow = pow(saturate(1.0 - r), 2.2) * 0.75;
                    shape = saturate(crossH + crossV + glow);
                    core = pow(saturate(1.0 - r * 2.4), 2.0) + (crossH + crossV) * 0.5;
                }
                else if (_ShapeMode < 3.5)
                {
                    // 3: Stylized crisp kinetic ring
                    float ringDist = abs(r - 0.76);
                    shape = smoothstep(0.22, 0.0, ringDist) * smoothstep(1.0, 0.92, r);
                    core = smoothstep(0.08, 0.0, ringDist);
                }
                else
                {
                    // 4: Stylized soft anime dust / smoke puff
                    float puff = smoothstep(1.0, 0.25, r);
                    float rim = smoothstep(0.3, 0.85, r) * puff;
                    shape = saturate(puff * 0.75 + rim * 0.25);
                    core = 0.0;
                }

                float alpha = saturate(shape * IN.color.a * _TintColor.a);
                if (alpha < 0.002)
                    discard;

                half3 baseRgb = IN.color.rgb * _TintColor.rgb;
                half3 hotRgb = lerp(baseRgb, half3(1.0, 1.0, 1.0) * max(baseRgb.r, max(baseRgb.g, baseRgb.b)), 0.65);
                half3 finalRgb = baseRgb + hotRgb * (core * _CoreBoost);

                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
}
