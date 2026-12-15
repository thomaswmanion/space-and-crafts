Shader "SpaceAndCrafts/World1TerrainSplat"
{
    Properties
    {
        _GrassMap ("Grass Albedo", 2D) = "white" {}
        _GrassNormal ("Grass Normal", 2D) = "bump" {}
        _GrassTint ("Grass Tint", Color) = (0.94, 0.99, 0.92, 1)

        _TrailMap ("Cobble Trail Albedo", 2D) = "white" {}
        _TrailNormal ("Cobble Trail Normal", 2D) = "bump" {}
        _TrailTint ("Cobble Trail Tint", Color) = (1.0, 0.97, 0.91, 1)

        _CliffMap ("Cliff Slate Albedo", 2D) = "white" {}
        _CliffNormal ("Cliff Slate Normal", 2D) = "bump" {}
        _CliffTint ("Cliff Slate Tint", Color) = (0.86, 0.93, 0.99, 1)

        _CourtyardMap ("Courtyard Stone Albedo", 2D) = "white" {}
        _CourtyardNormal ("Courtyard Stone Normal", 2D) = "bump" {}
        _CourtyardTint ("Courtyard Stone Tint", Color) = (0.96, 0.94, 1.0, 1)

        _SandMap ("Cove Sand Albedo", 2D) = "white" {}
        _SandTint ("Cove Sand Tint", Color) = (0.96, 0.93, 0.87, 1)

        _GrassScale ("Grass Tile Scale", Float) = 0.17
        _TrailScale ("Trail Tile Scale", Float) = 0.28
        _CliffScale ("Cliff Tile Scale", Float) = 0.14
        _CourtyardScale ("Courtyard Tile Scale", Float) = 0.22
        _SandScale ("Sand Tile Scale", Float) = 0.24
        _NormalStrength ("Normal Strength", Range(0, 1.5)) = 0.65
        _Smoothness ("Base Smoothness", Range(0, 1)) = 0.16
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 splat      : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            TEXTURE2D(_GrassMap);     SAMPLER(sampler_GrassMap);
            TEXTURE2D(_GrassNormal);  SAMPLER(sampler_GrassNormal);
            TEXTURE2D(_TrailMap);     SAMPLER(sampler_TrailMap);
            TEXTURE2D(_TrailNormal);  SAMPLER(sampler_TrailNormal);
            TEXTURE2D(_CliffMap);     SAMPLER(sampler_CliffMap);
            TEXTURE2D(_CliffNormal);  SAMPLER(sampler_CliffNormal);
            TEXTURE2D(_CourtyardMap); SAMPLER(sampler_CourtyardMap);
            TEXTURE2D(_CourtyardNormal); SAMPLER(sampler_CourtyardNormal);
            TEXTURE2D(_SandMap);      SAMPLER(sampler_SandMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _GrassTint;
                half4 _TrailTint;
                half4 _CliffTint;
                half4 _CourtyardTint;
                half4 _SandTint;
                float _GrassScale;
                float _TrailScale;
                float _CliffScale;
                float _CourtyardScale;
                float _SandScale;
                float _NormalStrength;
                float _Smoothness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.splat = IN.color;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half3 SampleTriplanarAlbedo(TEXTURE2D_PARAM(tex, samp), float3 posWS, float3 nWS, float scale)
            {
                float3 blend = abs(nWS);
                blend = pow(blend, 3.0);
                blend /= max(blend.x + blend.y + blend.z, 1e-4);
                half3 cx = SAMPLE_TEXTURE2D(tex, samp, posWS.zy * scale).rgb;
                half3 cy = SAMPLE_TEXTURE2D(tex, samp, posWS.xz * scale).rgb;
                half3 cz = SAMPLE_TEXTURE2D(tex, samp, posWS.xy * scale).rgb;
                return cx * blend.x + cy * blend.y + cz * blend.z;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 posWS = IN.positionWS;
                float3 nWS = normalize(IN.normalWS);

                // Smooth vertex-color biome weights + slope-driven cliff rock enhancement
                half wGrass = IN.splat.r;
                half wTrail = IN.splat.g;
                half wCliff = IN.splat.b;
                half wCourt = IN.splat.a;
                half wSand  = saturate(1.0 - (wGrass + wTrail + wCliff + wCourt));

                // Extra smooth per-pixel cliff blend on steep slopes for razor-smooth natural rock edges
                half slopeRock = smoothstep(0.84h, 0.64h, (half)abs(nWS.y));
                wCliff = max(wCliff, slopeRock);
                half nonCliff = max(1.0h - slopeRock, 0.0h);
                wGrass *= nonCliff;
                wTrail *= lerp(1.0h, nonCliff, 0.75h);
                wCourt *= lerp(1.0h, nonCliff, 0.85h);

                half sum = max(wGrass + wTrail + wCliff + wCourt + wSand, 1e-4h);
                wGrass /= sum;
                wTrail /= sum;
                wCliff /= sum;
                wCourt /= sum;
                wSand  /= sum;

                // World-space UVs (planar for ground, triplanar for cliffs so steep rock never stretches!)
                float2 uvGrass = posWS.xz * _GrassScale;
                float2 uvTrail = posWS.xz * _TrailScale;
                float2 uvCourt = posWS.xz * _CourtyardScale;
                float2 uvSand  = posWS.xz * _SandScale;

                half3 colGrass = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, uvGrass).rgb * _GrassTint.rgb;
                half3 colTrail = SAMPLE_TEXTURE2D(_TrailMap, sampler_TrailMap, uvTrail).rgb * _TrailTint.rgb;
                half3 colCliff = SampleTriplanarAlbedo(TEXTURE2D_ARGS(_CliffMap, sampler_CliffMap), posWS, nWS, _CliffScale) * _CliffTint.rgb;
                half3 colCourt = SAMPLE_TEXTURE2D(_CourtyardMap, sampler_CourtyardMap, uvCourt).rgb * _CourtyardTint.rgb;
                half3 colSand  = SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, uvSand).rgb * _SandTint.rgb;

                // Subtle macro sunlit meadow variation so broad grassy hills feel painterly & alive
                float macro = 0.93 + 0.14 * sin(posWS.x * 0.09 + sin(posWS.z * 0.07)) * cos(posWS.z * 0.08);
                colGrass *= (half)macro;

                half3 albedo = colGrass * wGrass
                             + colTrail * wTrail
                             + colCliff * wCliff
                             + colCourt * wCourt
                             + colSand  * wSand;

                // Blend tangent-space normal detail into world normal (approximate planar basis for ground)
                half3 nGrassTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_GrassNormal, sampler_GrassNormal, uvGrass), _NormalStrength * 0.65);
                half3 nTrailTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_TrailNormal, sampler_TrailNormal, uvTrail), _NormalStrength);
                half3 nCliffTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_CliffNormal, sampler_CliffNormal, posWS.xz * _CliffScale), _NormalStrength * 0.9);
                half3 nCourtTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_CourtyardNormal, sampler_CourtyardNormal, uvCourt), _NormalStrength * 0.8);
                half3 nTS = normalize(nGrassTS * wGrass + nTrailTS * wTrail + nCliffTS * wCliff + nCourtTS * wCourt + half3(0, 0, 1) * wSand);

                // Perturb world normal gently along X/Z
                float3 shadedNormal = normalize(nWS + float3(nTS.x * 0.45, 0.0, nTS.y * 0.45));

                // URP Lighting (Main Light + Soft Shadows + Additional Lights + Trilight SH Ambient)
                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndl = saturate(dot(shadedNormal, mainLight.direction));
                half shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // Soft stylized half-Lambert wrap keeps sunlit Storybook meadows warm & readable in shadow
                half litWrap = saturate(ndl * 0.82h + 0.18h) * lerp(0.42h, 1.0h, shadow);
                half3 directLight = mainLight.color * litWrap;

                // Subtle warm specular sheen on courtyard stone & cobbles
                float3 viewDir = normalize(GetWorldSpaceViewDir(posWS));
                float3 halfVec = normalize(mainLight.direction + viewDir);
                half specPower = lerp(16.0h, 42.0h, wCourt + wTrail * 0.5h);
                half specStrength = (_Smoothness * 0.25h) * (wCourt * 1.4h + wTrail * 0.8h + wCliff * 0.4h + 0.15h);
                half spec = pow(saturate(dot(shadedNormal, halfVec)), specPower) * specStrength * shadow;

                // Additional lights (warm trail lanterns & zone accents)
                half3 addLight = half3(0, 0, 0);
                #ifdef _ADDITIONAL_LIGHTS
                uint count = GetAdditionalLightsCount();
                for (uint i = 0u; i < count; ++i)
                {
                    Light l = GetAdditionalLight(i, posWS);
                    half lndl = saturate(dot(shadedNormal, l.direction));
                    addLight += l.color * (l.distanceAttenuation * l.shadowAttenuation * lndl);
                }
                #endif

                half3 ambient = SampleSH(shadedNormal);
                half3 finalRGB = albedo * (directLight + addLight + ambient) + mainLight.color * spec;
                finalRGB = MixFog(finalRGB, IN.fogFactor);
                return half4(finalRGB, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthOnlyFragment(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
