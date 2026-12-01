Shader "The Racket/Poison Ripple"
{
    Properties
    {
        _Tint ("Emerald", Color) = (0.18, 0.88, 0.42, 1)
        _Progress ("Progress", Range(0, 1)) = 0
        _Opacity ("Envelope", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" "IgnoreProjector"="True" }
        Pass
        {
            Name "Liquid Ripple"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Progress;
                float _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float radius = length(p);
                float t = saturate(_Progress);
                // Analytic rings remain smooth when the tiny glass occupies only a few screen pixels.
                float aa = max(fwidth(radius) * 1.2, 0.012);
                float outerRadius = lerp(0.08, 0.87, sqrt(t));
                float innerAge = saturate((t - 0.12) / 0.88);
                float innerRadius = lerp(0.025, 0.64, sqrt(innerAge));
                float outer = 1.0 - smoothstep(0.032, 0.032 + aa, abs(radius - outerRadius));
                float inner = (1.0 - smoothstep(0.026, 0.026 + aa, abs(radius - innerRadius)))
                    * smoothstep(0.10, 0.22, t);
                float impact = exp2(-radius * radius * 23.0) * (1.0 - smoothstep(0.03, 0.40, t));
                float wash = exp2(-radius * radius * 7.0) * 0.07;
                float edge = 1.0 - smoothstep(0.87, 0.99, radius);
                float alpha = saturate(outer * 0.84 + inner * 0.52 + impact * 0.44 + wash)
                    * edge * saturate(_Opacity) * _Tint.a;
                // Bounded ordinary colour, not additive HDR emission or bloom.
                half3 colour = lerp(_Tint.rgb, half3(0.64, 1.0, 0.57), saturate(outer + impact) * 0.38);
                return half4(saturate(colour), alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
