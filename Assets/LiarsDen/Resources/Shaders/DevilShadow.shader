Shader "TheRacket/DevilShadow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FeatherPixels ("Edge Feather (Texture Pixels)", Range(0,2)) = 1.2
        _WaverUV ("Outline Waver", Range(0,0.003)) = 0.0012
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
            Name "DevilSilhouette"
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
            float4 _MainTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _FeatherPixels;
                float _WaverUV;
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

            half SampleShadowAlpha(float2 uv, float2 offset, float2 pixel)
            {
                // Even the combined feather and waver stay within two texture pixels on each axis.
                float2 boundedOffset = clamp(offset, -2.0 * pixel, 2.0 * pixel);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + boundedOffset).a;
            }

            half4 ShadowFragment(Varyings input) : SV_Target
            {
                half sourceAlpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                float2 pixel = abs(_MainTex_TexelSize.xy);
                float2 radius = pixel * clamp(_FeatherPixels, 0.0, 2.0);
                // A tiny slow variation affects the outline only; the solid center and horns remain still.
                float2 wave = float2(sin(_Time.y * 1.35 + input.uv.y * 7.0),
                                     cos(_Time.y * 1.05 + input.uv.x * 5.0));
                wave *= 0.70710678 * clamp(_WaverUV, 0.0, 0.003);
                half softened = sourceAlpha * 4.0;
                softened += 2.0 * SampleShadowAlpha(input.uv, wave + float2( radius.x, 0), pixel);
                softened += 2.0 * SampleShadowAlpha(input.uv, wave + float2(-radius.x, 0), pixel);
                softened += 2.0 * SampleShadowAlpha(input.uv, wave + float2(0,  radius.y), pixel);
                softened += 2.0 * SampleShadowAlpha(input.uv, wave + float2(0, -radius.y), pixel);
                softened += SampleShadowAlpha(input.uv, wave + float2( radius.x,  radius.y), pixel);
                softened += SampleShadowAlpha(input.uv, wave + float2(-radius.x,  radius.y), pixel);
                softened += SampleShadowAlpha(input.uv, wave + float2( radius.x, -radius.y), pixel);
                softened += SampleShadowAlpha(input.uv, wave + float2(-radius.x, -radius.y), pixel);
                // Nine samples total. Clip the inward feather to the original alpha, so transparent
                // padding never becomes a rectangle, halo, detached edge or new visible shape.
                half alpha = min(sourceAlpha, softened * (1.0 / 16.0)) * input.color.a;
                return half4(input.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
