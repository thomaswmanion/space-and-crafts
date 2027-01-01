Shader "SpaceAndCrafts/ArrivalStarField"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-40" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 variation : TEXCOORD1;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 variation : TEXCOORD1;
                half4 color : COLOR;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // Test against the far depth so stars always sit behind land.
                #if UNITY_REVERSED_Z
                    output.positionCS.z = output.positionCS.w * 0.000001;
                #else
                    output.positionCS.z = output.positionCS.w * 0.999999;
                #endif
                output.uv = input.uv;
                output.variation = input.variation;
                output.color = input.color;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float r = length(p);
                float core = saturate(1.0 - r * 3.4);
                float halo = saturate(1.0 - r);
                halo *= halo * halo;
                float2 ray = saturate(1.0 - abs(p));
                float crossRay = max(pow(saturate(1.0 - abs(p.x) * 9.0), 2.0) * ray.y,
                                     pow(saturate(1.0 - abs(p.y) * 9.0), 2.0) * ray.x);
                float diagonal = pow(saturate(1.0 - abs(p.x - p.y) * 13.0), 2.0)
                    * saturate(1.0 - r) * 0.24;
                float shape = saturate(core + halo * 0.56
                    + (crossRay + diagonal) * input.variation.y);
                float twinkle = 0.83 + 0.17 * sin(_Time.y * (0.7 + input.variation.y * 0.6) + input.variation.x);
                // A cool outer edge holds the silhouette against bright painted clouds.
                // The warm center and cross rays stay legible against dark sky.
                half3 centerColor = lerp(input.color.rgb, half3(1, 0.97, 0.86), core * 0.7);
                half3 color = lerp(half3(0.42, 0.58, 0.78), centerColor,
                                   saturate(core * 3.0 + crossRay * input.variation.y));
                float opacity = max(shape, halo * 0.38);
                return half4(color, opacity * input.color.a * twinkle);
            }
            ENDHLSL
        }
    }
}

