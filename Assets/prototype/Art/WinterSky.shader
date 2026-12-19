Shader "Cheese Storm/Winter Sky"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 clip : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings Vert(float3 pos : POSITION)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(pos);
                o.dir = pos;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float h = saturate(normalize(i.dir).y * 1.9);
                return half4(lerp(half3(.84, .91, .97), half3(.28, .59, .88), pow(h, .64)), 1);
            }
            ENDHLSL
        }
    }
}
