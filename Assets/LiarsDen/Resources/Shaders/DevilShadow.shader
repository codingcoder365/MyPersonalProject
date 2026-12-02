Shader "TheRacket/DevilShadow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _BlurRadiusUV ("Diffuse Radius", Range(0.005,0.08)) = 0.034
        _HornFocus ("Horn Penumbra Scale", Range(0.35,1)) = 0.42
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [HideInInspector] PixelSnap ("Pixel Snap", Float) = 0
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "DiffuseDevilShadow"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _BlurRadiusUV;
                float _HornFocus;
            CBUFFER_END

            Varyings ShadowVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color * _Color * unity_SpriteColor;
                return output;
            }

            half4 ShadowFragment(Varyings input) : SV_Target
            {
                // A normalized Gaussian over the alpha only: source RGB/ink lines never enter the shadow.
                // Unlike inward feathering, transparent texels outside the original silhouette receive a
                // smooth falloff. Full-rectangle sprite geometry leaves room for that real penumbra.
                const float weights[5] = { 0.054489, 0.244201, 0.402620, 0.244201, 0.054489 };
                // The thin tips need a smaller penumbra than the broad body. This remains
                // a true blur (including outside texels), never an alpha cutout or outline.
                // Smoothly preserve the gap between horns while the shoulders stay diffuse.
                float hornBand = smoothstep(0.74, 0.86, input.uv.y);
                float focus = lerp(1.0, clamp(_HornFocus, 0.35, 1.0), hornBand);
                float radius = clamp(_BlurRadiusUV * focus, 0.005, 0.08) * 0.5;
                float alpha = 0;
                [unroll] for (int y = 0; y < 5; y++)
                {
                    [unroll] for (int x = 0; x < 5; x++)
                    {
                        float2 uv = input.uv + float2(x - 2, y - 2) * radius;
                        float inside = step(0, uv.x) * step(0, uv.y) * step(uv.x, 1) * step(uv.y, 1);
                        alpha += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(uv)).a
                            * inside * weights[x] * weights[y];
                    }
                }
                // The lower body disperses into the boards; the horns carry the identity, not a portrait.
                float heightDensity = lerp(0.20, 1.0, smoothstep(0.10, 0.68, input.uv.y));
                return half4(0, 0, 0, saturate(alpha) * heightDensity * input.color.a);
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
