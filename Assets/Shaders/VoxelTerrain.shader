Shader "LestingCraft/VoxelTerrain"
{
    Properties
    {
        _AlbedoArray ("Albedo Array", 2DArray) = "" {}
        _NormalArray ("Normal Array", 2DArray) = "" {}
        _DiagnosticMode ("Diagnostic Mode", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D_ARRAY(_AlbedoArray);
            SAMPLER(sampler_AlbedoArray);
            TEXTURE2D_ARRAY(_NormalArray);
            SAMPLER(sampler_NormalArray);
            float _BlockEmissive[64];
            float _DiagnosticMode;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float2 uv2        : TEXCOORD1;
                float3 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float  slice       : TEXCOORD3;
                float  fogFactor   : TEXCOORD4;
                float3 biomeColor  : TEXCOORD5;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS);
                OUT.positionWS = posWS;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.slice = IN.uv2.x;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                OUT.biomeColor = IN.color;
                return OUT;
            }

            float3 PerturbNormal(float3 N, float3 normalSample)
            {
                float3 tn = normalSample * 2.0 - 1.0;
                tn.xy *= 0.35;
                // GreedyMesher emits UVs in world-axis order: X faces use
                // (Z,Y), Y faces use (Z,X), Z faces use (X,Y). The old
                // cross(N,T) frame swapped or inverted these axes on several
                // face orientations, making the procedural bump shade the
                // wrong direction. Keep the frame aligned with the actual UVs.
                float3 T;
                float3 B;
                if (abs(N.x) > 0.5)
                {
                    T = float3(0, 0, 1);
                    B = float3(0, 1, 0);
                }
                else if (abs(N.y) > 0.5)
                {
                    T = float3(0, 0, 1);
                    B = float3(1, 0, 0);
                }
                else
                {
                    T = float3(1, 0, 0);
                    B = float3(0, 1, 0);
                }
                T = normalize(T - N * dot(N, T));
                B = normalize(B - N * dot(N, B) - T * dot(T, B));
                return normalize(T * tn.x + B * tn.y + N * tn.z);
            }

            float LC_Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float LC_Noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(LC_Hash12(i), LC_Hash12(i + float2(1, 0)), f.x),
                    lerp(LC_Hash12(i + float2(0, 1)), LC_Hash12(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                uint sourceSlice = (uint)(IN.slice + 0.5);
                // Grass has a living top and a soil profile on its sides and
                // underside. Keep the block ID for gameplay, but sample the
                // soil texture for non-horizontal faces. The small living edge
                // uses world height, so it remains consistent on greedy faces
                // that span more than one voxel.
                float3 faceNormal = normalize(IN.normalWS);
                bool soilSide = faceNormal.y < 0.5f &&
                    (sourceSlice == 1 || sourceSlice == 24 || sourceSlice == 30);
                uint slice = soilSide ? (uint)2 : sourceSlice;
                // Keep continuous greedy-face UVs so the hardware can select
                // mip levels correctly across block boundaries.
                float2 uvr = IN.uv;
                float4 alb = SAMPLE_TEXTURE2D_ARRAY(_AlbedoArray, sampler_AlbedoArray, uvr, slice);
                float4 nrm = SAMPLE_TEXTURE2D_ARRAY(_NormalArray, sampler_NormalArray, uvr, slice);
                float3 albedo = alb.rgb;
                float roughness = alb.a;
                float ao = nrm.a;
                float3 normalSample = nrm.xyz;
                if (soilSide)
                {
                    float4 livingAlb = SAMPLE_TEXTURE2D_ARRAY(_AlbedoArray, sampler_AlbedoArray, uvr, sourceSlice);
                    float4 livingNrm = SAMPLE_TEXTURE2D_ARRAY(_NormalArray, sampler_NormalArray, uvr, sourceSlice);
                    float livingEdge = smoothstep(0.58f, 0.95f, frac(IN.positionWS.y));
                    albedo = lerp(albedo, livingAlb.rgb, livingEdge);
                    roughness = lerp(roughness, livingAlb.a, livingEdge);
                    ao = lerp(ao, livingNrm.a, livingEdge);
                    normalSample = lerp(normalSample, livingNrm.xyz, livingEdge);
                }
                float3 N = PerturbNormal(normalize(IN.normalWS), normalSample);

                if (_DiagnosticMode > 0.5)
                {
                    if (_DiagnosticMode < 1.5) return half4(albedo, 1.0);
                    if (_DiagnosticMode < 2.5)
                        return half4(albedo * (0.35 + 0.15 * saturate(N.y)) * ao, 1.0);
                    if (_DiagnosticMode < 3.5) return half4(N * 0.5 + 0.5, 1.0);
                }
                // Constant-color capture isolates geometry from texture/lighting.
                if (_DiagnosticMode > 6.5 && _DiagnosticMode < 7.5) return half4(1.0, 0.0, 1.0, 1.0);
                if (_DiagnosticMode > 9.5 && _DiagnosticMode < 10.5) return half4(ao, ao, ao, 1.0);
                if (_DiagnosticMode > 10.5 && _DiagnosticMode < 11.5) return half4(-N * 0.5 + 0.5, 1.0);

                // Biome colors are subtle vertex tints, interpolated across
                // existing faces. A white fallback keeps older/fallback meshes
                // readable if a color channel was not uploaded.
                float3 biomeTint = IN.biomeColor;
                if (biomeTint.r + biomeTint.g + biomeTint.b < 0.001f)
                    biomeTint = float3(1.0f, 1.0f, 1.0f);
                albedo *= biomeTint;

                // Low-frequency world-space variation breaks up the visible
                // tiling without frac()-ing greedy UVs or destroying mipmaps.
                // It is deliberately subtle and works on every block face.
                float2 variationPos = abs(faceNormal.y) > 0.5 ? IN.positionWS.xz :
                    (abs(faceNormal.x) > abs(faceNormal.z) ? IN.positionWS.zy : IN.positionWS.xy);
                float macroVariation = LC_Noise2(variationPos * 0.17f + float2(11.3, 7.1));
                float fineVariation = LC_Noise2(variationPos * 1.31f + float2(3.7, 19.2));
                float tileVariation = LC_Hash12(floor(variationPos) +
                    float2(sourceSlice * 17.0, sourceSlice * 31.0));
                albedo *= lerp(0.91f, 1.09f, macroVariation) *
                    lerp(0.97f, 1.03f, fineVariation) * lerp(0.97f, 1.03f, tileVariation);
                if (sourceSlice == 1 && faceNormal.y > 0.5)
                {
                    float3 dryGrass = float3(1.08, 1.0, 0.88);
                    albedo = lerp(albedo, albedo * dryGrass, macroVariation * 0.35);
                }

                // Cascaded shadow coordinates must be evaluated per pixel.
                // Interpolating them from large greedy-mesh vertices selects
                // incorrect cascades and produces acne/large dark patches.
                float4 shadowCoord = MainLightShadowsAvailable()
                    ? TransformWorldToShadowCoord(IN.positionWS)
                    : float4(0, 0, 0, 0);
                Light mainLight = GetMainLight(shadowCoord);

                if (_DiagnosticMode > 3.5 && _DiagnosticMode < 4.5)
                    return half4(mainLight.shadowAttenuation, mainLight.shadowAttenuation,
                        mainLight.shadowAttenuation, 1.0);
                if (_DiagnosticMode > 4.5 && _DiagnosticMode < 5.5)
                    mainLight.shadowAttenuation = 1.0;
                if (_DiagnosticMode > 5.5 && _DiagnosticMode < 6.5)
                {
                    half diagnosticNdotL = saturate(dot(N, mainLight.direction));
                    return half4(diagnosticNdotL, diagnosticNdotL, diagnosticNdotL, 1.0);
                }
                if (_DiagnosticMode > 11.5 && _DiagnosticMode < 12.5)
                {
                    half diagnosticNdotL = saturate(dot(-N, mainLight.direction));
                    return half4(diagnosticNdotL, diagnosticNdotL, diagnosticNdotL, 1.0);
                }
                half NdotL = saturate(dot(N, mainLight.direction));
                half3 diffuse = albedo * mainLight.color * mainLight.shadowAttenuation * mainLight.distanceAttenuation * NdotL;

                // Sky and earth bounce fill shaded faces without flattening
                // the directional sunlight or eliminating cast shadows.
                float hemisphere = saturate(N.y * 0.5 + 0.5);
                float3 skyFill = float3(0.62, 0.72, 0.86);
                float3 groundFill = float3(0.42, 0.36, 0.30);
                // Keep the lit-surface exposure stable and add fill only where
                // the shadow map actually darkens the directional term.
                float shadowFill = lerp(1.55f, 1.0f, saturate(mainLight.shadowAttenuation));
                half3 ambient = albedo * lerp(groundFill, skyFill, hemisphere) * 0.48f * shadowFill;
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 hVec = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(N, hVec)), lerp(8.0, 64.0, 1.0 - roughness)) * (1.0 - roughness);
                half3 specular = mainLight.color * spec * mainLight.shadowAttenuation;

                float emis = _BlockEmissive[slice];
                half3 color = diffuse + ambient + specular + albedo * emis * 2.0;
                color *= ao;

                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint l = 0; l < lightCount; ++l)
                {
                    Light al = GetAdditionalLight(l, IN.positionWS);
                    half nl = saturate(dot(N, al.direction));
                    color += albedo * al.color * al.shadowAttenuation * al.distanceAttenuation * nl;
                }
                #endif

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // URP uses this pass to render voxel depth into the main light's
        // shadow map. Without it, receiving shadows can sample an invalid or
        // incomplete shadow map on the large greedy-meshed surfaces.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowPassVertex(ShadowAttributes input)
            {
                ShadowVaryings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(
                    ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowPassFragment(ShadowVaryings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
