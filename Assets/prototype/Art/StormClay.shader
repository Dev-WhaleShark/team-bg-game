Shader "Cheese Storm/Painted Clay"
{
    Properties
    {
        [HideInInspector] _BaseMap("Base", 2D) = "white" {}
        [HideInInspector] _BaseColor("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Paint"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Inputs { float3 pos : POSITION; float3 normal : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 color : COLOR;
                half fog : TEXCOORD2;
            };

            Varyings Vert(Inputs v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.pos);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.color = SRGBToLinear(v.color.rgb);
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                Light key = GetMainLight(TransformWorldToShadowCoord(i.world));
                half wrap = saturate((dot(n, key.direction) + 0.12h) / 1.12h);
                half3 sky = lerp(half3(0.24h,0.20h,0.225h), half3(0.46h,0.54h,0.59h), saturate(n.y * 0.55h + 0.45h));
                half3 lit = sky + key.color * wrap * lerp(0.14h, 0.80h, key.shadowAttenuation);
                return half4(MixFog(i.color * lit, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
