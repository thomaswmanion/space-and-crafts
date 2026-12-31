Shader "SpaceAndCrafts/KingdomCloth"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 wind : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                half fog : TEXCOORD0;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 p = input.positionOS.xyz;
                // The attachment edge and all timber have zero flex.
                float wave = sin(_Time.y * 2.2 + input.wind.y + p.x * 1.5 + p.z * .8);
                float flutter = sin(_Time.y * 3.7 + input.wind.y * 2.0 + p.z * 3.0);
                p.x += input.wind.x * (.15 * wave + .035 * flutter);
                p.z += input.wind.x * .07 * wave;
                output.positionCS = TransformObjectToHClip(p);
                output.color = input.color;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                return half4(MixFog(input.color.rgb, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
