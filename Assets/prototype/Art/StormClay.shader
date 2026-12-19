Shader "Cheese Storm/Painted Clay"
{
    Properties
    {
        [Toggle] _WinterGround("Packed snow and wet asphalt", Float) = 0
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

            CBUFFER_START(UnityPerMaterial)
                float _WinterGround;
            CBUFFER_END

            float Grain(float2 p)
            {
                float3 q = frac(float3(p.xyx) * .1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            half3 Ground(float2 p, half3 baseColor)
            {
                float grain = Grain(floor(p * 70));
                float grit = Grain(floor(p * 13));
                if (baseColor.g < .48h)
                {
                    // Slight aggregate and long brush marks left in the direction of travel.
                    float grooves = Grain(floor(p * float2(48, .64)));
                    float track = abs(frac(p.x + .5) - .5);
                    float slush = smoothstep(.405, .5, track + .055 * (grit - .5));
                    return baseColor * (.72 + .37 * grain + .17 * grit + .11 * grooves) +
                        half3(.11,.14,.16) * slush * (.22 + grit);
                }
                // The packed village floor sits outside the removable snow meshes.
                return baseColor * half3(.72h, .81h, .93h) * (.967 + .044 * grain + .016 * grit);
            }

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
                half3 sky = lerp(half3(0.245h,0.29h,0.35h), half3(0.335h,0.417h,0.54h), saturate(n.y * 0.55h + 0.45h));
                half3 lit = sky + key.color * wrap * lerp(0.08h, 0.685h, key.shadowAttenuation);
                half3 pigment = _WinterGround > .5 ? Ground(i.world.xz, i.color) : i.color;
                // Keep headroom on the sun-facing slopes so adjacent drifts stay readable.
                if (pigment.r > .65h && pigment.b > .7h)
                    lit *= .94h + .045h * n.y + .017h * Grain(floor(i.world.xz * 72));
                return half4(MixFog(pigment * lit, i.fog), 1);
            }
            ENDHLSL
        }
        // Drawn only into the workshop thumbnails. No extra camera or scene objects.
        Pass
        {
            Name "Workshop"
            Tags { "LightMode"="WorkshopPreview" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex PreviewVertex
            #pragma fragment PreviewPixel
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            float4 _PreviewFrame;
            struct Model { float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; };
            struct Picture { float4 clip : SV_POSITION; half3 color : COLOR; };
            Picture PreviewVertex(Model v)
            {
                Picture o;
                float3 p = mul(unity_ObjectToWorld, v.vertex).xyz;
                float2 xy = (p.xy - _PreviewFrame.xy) * _PreviewFrame.zw;
                #if UNITY_UV_STARTS_AT_TOP
                    xy.y = -xy.y;
                #endif
                float depth = .5 - p.z * .1;
                #if UNITY_REVERSED_Z
                    depth = 1 - depth;
                #endif
                o.clip = float4(xy, depth, 1);
                float3 n = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                n *= n.z < 0 ? -1 : 1;
                half light = .71h + .42h * saturate(dot(n, float3(-.5, .71, .46))) + .03h * n.y;
                o.color = SRGBToLinear(saturate(v.color.rgb * light + half3(0,0,.012h)));
                return o;
            }
            half4 PreviewPixel(Picture i) : SV_Target { return half4(i.color, 1); }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
