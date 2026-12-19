Shader "Cheese Storm/Winter Workwear"
{
    Properties
    {
        _BaseMap("Synty palette", 2D) = "white" {}
        _Coat("Coat", Color) = (0.15,0.42,0.48,1)
        [HideInInspector] _Hip("Hip", Vector) = (0,0.85,0,1)
        [HideInInspector] _Neck("Neck", Vector) = (0,1.45,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Hip, _Neck;
                half4 _Coat;
            CBUFFER_END
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings Vert(float3 pos : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(pos);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = uv;
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float3 spine = _Neck.xyz - _Hip.xyz;
                float t = dot(i.world - _Hip.xyz, spine) / max(dot(spine, spine), .001);
                // The orange palette entries identify the jumpsuit, including its seams.
                // Keep the original face, hair, hardware and boots on the skinned model.
                if (tex.r > .145 && tex.g < .30 && tex.r > tex.g * 1.5 && tex.b < .085)
                {
                    half shade = clamp(tex.r / .428h, .56h, 1.22h);
                    half3 trousers = half3(.040,.060,.081);
                    half3 garment = t < .09 ? trousers : _Coat.rgb;
                    if (t > .09 && t < .145) garment *= .66h;
                    if (t > .68 && t < .785) garment = half3(.57,.70,.72);
                    tex = shade * garment;
                }
                else if (t > .12 && t < .90 && tex.b > .18 && tex.r < .72)
                    tex *= half3(.27,.45,.51);
                half3 n = normalize(i.normal);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 ambient = lerp(half3(.25,.30,.36), half3(.45,.51,.57), saturate(n.y * .5h + .5h));
                half diffuse = saturate(dot(n, sun.direction) * .80h + .2h);
                half3 lit = ambient + sun.color * diffuse * lerp(.07h, .83h, sun.shadowAttenuation);
                return half4(MixFog(tex * lit, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
