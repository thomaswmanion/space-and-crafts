Shader "SpaceAndCrafts/RainbowExpanseGround"
{
    Properties
    {
        _TerrainSurface ("Terrain surface", Float) = 0
        _TrailMask ("Trail wear", 2D) = "black" {}
        [HideInInspector] _TrailBounds ("Trail bounds", Vector) = (0,0,0,0)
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
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _TerrainSurface;
                float4 _TrailBounds;
            CBUFFER_END
            TEXTURE2D(_TrailMask); SAMPLER(sampler_TrailMask);
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 color : COLOR; half fog : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float2 Hash2(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(.1031,.1030,.0973));
                q += dot(q, q.yxz + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }
            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f*f*(3.0-2.0*f);
                float a = Hash2(cell).x;
                float b = Hash2(cell+float2(1,0)).x;
                float c = Hash2(cell+float2(0,1)).x;
                float d = Hash2(cell+float2(1,1)).x;
                return lerp(lerp(a,b,f.x),lerp(c,d,f.x),f.y);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half diffuse = saturate(dot(n, light.direction));
                half3 ambient = clamp(SampleSH(n), half3(.52,.52,.52), half3(.70,.70,.70));
                half3 illumination = ambient + min(light.color, half3(1,1,1)) * diffuse * light.shadowAttenuation * .48;
                half3 pigment = i.color.rgb;
                if (_TerrainSurface > .5)
                {
                    float2 p = i.positionWS.xz;
                    float footprint = length(fwidth(p));
                    // Worn soil follows the navigable trail curves. Break the
                    // edge with world-space pigment so it reads as walked land.
                    float2 trailUV = (p - _TrailBounds.xy) * _TrailBounds.zw;
                    float inside = step(0.0,trailUV.x)*step(0.0,trailUV.y)
                        * step(trailUV.x,1.0)*step(trailUV.y,1.0);
                    float trail = SAMPLE_TEXTURE2D(_TrailMask,sampler_TrailMask,trailUV).r * inside;
                    float edgeNoise = Noise(p*.72 + float2(11,23));
                    float worn = smoothstep(.18,.74,trail + (edgeNoise-.5)*.38*trail);
                    half3 soil = half3(.53,.38,.23) * (0.90 + .20*edgeNoise);
                    pigment = lerp(pigment, soil, worn*.82);
                    float middle = Noise(p*.19 + float2(21,8));
                    float middleFade = 1.0-smoothstep(1.5,5.0,footprint);
                    float fleck = Noise(p*2.7 + float2(4,19));
                    float fineFade = 1.0-smoothstep(.07,.32,footprint);
                    // Broad, gently curved brush bands give open land a readable
                    // scale from the camera. Fade fine strokes at distance.
                    float bend = Noise(p*.028 + float2(17,5));
                    // Broad meadow washes remain legible across valleys. Reuse
                    // the low-frequency bend to avoid extra noise samples.
                    float meadow = smoothstep(.25,.75,bend);
                    float slope = 1.0 - saturate(n.y);
                    pigment *= lerp(half3(.81,.93,1.02), half3(1.13,1.05,.86), meadow);
                    pigment = lerp(pigment, pigment*half3(1.14,.94,.79),
                        smoothstep(.10,.42,slope)*.65);
                    float band = Noise(float2(p.x*.065 + p.y*.018, p.y*.032 + bend*2.0));
                    float bandFade = 1.0-smoothstep(8.0,24.0,footprint);
                    pigment *= 1.0 + (band-.5)*.18*bandFade;
                    pigment = lerp(pigment, pigment*half3(1.07,1.01,.91),
                        smoothstep(.55,.85,band)*bandFade*.45);
                    // Uneven washes and small fibers suggest hand-painted paper.
                    float wash = (middle-.5) * middleFade;
                    float fiber = Noise(float2(p.x*4.8+p.y*1.3, p.y*.85-p.x*.25));
                    pigment *= 1.0 + wash*.20 + (fleck-.5)*.15*fineFade;
                    pigment = lerp(pigment, pigment*half3(1.12,1.02,.87),
                        smoothstep(.62,.90,middle)*middleFade*.42);
                    pigment *= 1.0 + (fiber-.5)*.035*fineFade;
                    // Broken, curved strokes follow the land at a larger scale
                    // than the fine paper grain. Fade them before they shimmer
                    // at grazing angles in the distance.
                    float strokeBend = Noise(p*.035 + float2(13, 7));
                    float2 strokeP = float2(p.x*.33 + p.y*.12,
                        p.y*1.15 - p.x*.31 + strokeBend*3.0);
                    float stroke = Noise(strokeP);
                    float strokeMask = smoothstep(.53,.82,stroke)
                        * (1.0-smoothstep(.32,1.15,footprint));
                    pigment = lerp(pigment, pigment*half3(1.09,1.035,.89),
                        strokeMask*.52);
                    float coolWash = smoothstep(.63,.88,Noise(p*.065 + float2(41,12)));
                    pigment = lerp(pigment, pigment*half3(.91,1.025,1.06),
                        coolWash*.42);
                }
                half3 col = pigment * illumination;
                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
