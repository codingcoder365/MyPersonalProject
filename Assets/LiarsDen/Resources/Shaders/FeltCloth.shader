// Original cloth response over the existing felt texture. Lighting and shadow code are
// the installed URP Lit implementation; no emission, postprocess, new lights or recolouring.
Shader "TheRacket/FeltCloth"
{
    Properties
    {
        [MainTexture] _BaseMap ("Existing Felt Weave", 2D) = "white" {}
        [MainColor] _BaseColor ("Existing Felt Colour", Color) = (0.286,0.424,0.341,1)
        _Smoothness ("Base Rough Cloth Response", Range(0,1)) = 0.16
        _Metallic ("Metallic", Range(0,1)) = 0
        [HideInInspector] _SpecColor ("Specular", Color) = (0.2,0.2,0.2,1)
        [HideInInspector] _BumpMap ("Flat Normal", 2D) = "bump" {}
        [HideInInspector] _BumpScale ("Normal Scale", Float) = 1
        [HideInInspector] _Cutoff ("Cutoff", Range(0,1)) = 0.5
        [HideInInspector] _Surface ("Surface", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _ZWrite ("Depth Write", Float) = 1
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" }
        LOD 300
        Pass
        {
            Name "FeltForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            // Keep URP's shared material layout and complete light/shadow path. Only the
            // cloth normal and roughness vary; sampled albedo and material tint stay exact.
            #define _NORMALMAP 1
            #define InitializeStandardLitSurfaceData InitializeOriginalFeltSurfaceData
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #undef InitializeStandardLitSurfaceData

            void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData surfaceData)
            {
                InitializeOriginalFeltSurfaceData(uv, surfaceData);
                // Neighbouring fibres of the existing generated weave perturb
                // the normal by less than a few degrees, so the real swinging pendant
                // makes a quiet cloth highlight rather than a painted moving light spot.
                half centre = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).r;
                half across = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + float2(_BaseMap_TexelSize.x,0)).r;
                half along = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + float2(0,_BaseMap_TexelSize.y)).r;
                surfaceData.normalTS = normalize(half3((centre-across)*0.26h,(centre-along)*0.26h,1));
                half nap = saturate((centre-0.70h)/0.30h);
                surfaceData.smoothness = saturate(_Smoothness + (nap-0.5h)*0.12h);
            }
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }
        // The unchanged opaque table keeps the ordinary URP depth and cast-shadow paths.
        // All passes share LitInput's standard UnityPerMaterial layout.
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    Fallback "Universal Render Pipeline/Lit"
}
