Shader "GuavaTown/WebItemPreview"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalVS : TEXCOORD1;
            };

            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.uv = TRANSFORM_TEX(uv, _MainTex);
                output.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(normalOS));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Camera-relative key and fill keep the rotating model readable in every scene.
                float diffuse = saturate(dot(SafeNormalize(input.normalVS), normalize(float3(-0.4, 0.6, 0.7))));
                half3 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                return half4(color * (0.55h + 0.55h * diffuse), 1);
            }
            ENDHLSL
        }
    }
}
