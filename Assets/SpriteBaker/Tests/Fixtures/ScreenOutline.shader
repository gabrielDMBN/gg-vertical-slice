Shader "Hidden/Sprite Baker Tests/Screen Outline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 step = 2 * _BlitTexture_TexelSize.xy;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                half coverage = max(
                    max(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv + float2(step.x, 0)).a,
                        SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv - float2(step.x, 0)).a),
                    max(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv + float2(0, step.y)).a,
                        SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv - float2(0, step.y)).a));
                return color.a > 0 ? color : half4(0, 0, 0, coverage);
            }
            ENDHLSL
        }
    }
}
