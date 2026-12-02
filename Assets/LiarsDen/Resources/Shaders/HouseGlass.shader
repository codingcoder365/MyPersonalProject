Shader "TheRacket/HouseGlass"
{
    Properties
    {
        _BaseColor ("Glass tint", Color) = (0.66,0.83,0.81,1)
        _Tint ("Public presentation tint", Color) = (1,1,1,1)
        _Liquid ("Liquid surface", Range(0,1)) = 0
        _Smoothness ("Polish", Range(0,1)) = 0.93
        _EdgeDensity ("Rim and base density", Range(0,0.3)) = 0
        _Height ("Model height", Float) = 0.13
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Glass"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Tint;
                half _Smoothness, _EdgeDensity, _Liquid;
                float _Height;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float height : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.height = input.positionOS.y / max(_Height, 0.001);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.normalWS = NormalizeNormalPerPixel(input.normalWS);
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.bakedGI = SampleSH(data.normalWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1,1,1,1);
                data.vertexLighting = VertexLighting(input.positionWS, data.normalWS);
                half rim = pow(1 - saturate(dot(data.normalWS, data.viewDirectionWS)), 3);
                half thickBase = 1 - smoothstep(0.07, 0.24, input.height);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = _BaseColor.rgb * _Tint.rgb * lerp(0.48, 1.0, _Liquid);
                surface.metallic = 0;
                surface.specular = half3(0.04,0.04,0.04);
                surface.smoothness = _Smoothness;
                surface.normalTS = half3(0,0,1);
                surface.occlusion = 1;
                surface.alpha = saturate(lerp(0.13 + rim * 0.54 + thickBase * 0.13 + _EdgeDensity, _BaseColor.a, _Liquid) * _Tint.a);
                // A small cool edge keeps the cavity legible in the dark barn; actual highlights
                // and reflected room light still follow URP lights and the camera direction.
                surface.emission = _BaseColor.rgb * _Tint.rgb * (0.025 + rim * 0.10) * (1 - _Liquid);
                return UniversalFragmentPBR(data, surface);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
