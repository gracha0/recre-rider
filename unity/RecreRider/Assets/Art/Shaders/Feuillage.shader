// Feuillage léger : lumière, ombre et lampadaires calculés par sommet, une seule lecture de texture par pixel.
Shader "Recre Rider/Feuillage"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Couleur", Color) = (1,1,1,1)
        _Cutoff("Découpe", Range(0,1)) = 0.4
        [HideInInspector] _SpecColor("", Color) = (0,0,0,0)
        [HideInInspector] _EmissionColor("", Color) = (0,0,0,0)
        [HideInInspector] _Surface("", Float) = 0
        [HideInInspector] _Cull("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="SimpleLit" }
        Pass
        {
            Name "Feuillage" Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half4 light : TEXCOORD1; };
            V Vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i); V o; float3 w = TransformObjectToWorld(i.p.xyz); half3 n = TransformObjectToWorldNormal(i.n);
                o.p = TransformWorldToHClip(w); o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                Light l = GetMainLight(TransformWorldToShadowCoord(w), w, half4(1,1,1,1));
                half3 c = SampleSH(n) + l.color * (l.shadowAttenuation * saturate(dot(n, l.direction) * 0.85 + 0.15));
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                uint count = GetAdditionalLightsCount();
                for (uint k = 0u; k < count; k++) { Light a = GetAdditionalLight(k, w); c += a.color * (a.distanceAttenuation * saturate(dot(n, a.direction) * 0.7 + 0.3)); }
                #endif
                o.light = half4(c, ComputeFogFactor(o.p.z)); return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv); clip(t.a - _Cutoff);
                return half4(MixFog(t.rgb * _BaseColor.rgb * i.light.rgb, i.light.a), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Simple Lit/ShadowCaster"
    }
}
