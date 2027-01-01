Shader "LestingCraft/VoxelLeaves"
{
    Properties
    {
        _AlbedoArray ("Albedo Array", 2DArray) = "" {}
        _NormalArray ("Normal Array", 2DArray) = "" {}
        _WindStrength ("Wind Strength", Range(0,2)) = 0.35
        _CutoutMinSlice ("Ground detail first slice", Float) = 38
        _CutoutMaxSlice ("Ground detail last slice", Float) = 43
        _DiagnosticMode ("Diagnostic Mode", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        LOD 100
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            // Voxel leaves are solid volumes now; rendering backfaces through
            // the canopy produces dark internal surfaces and z-fighting-like
            // stripes. The mesher's winding matches the opaque terrain pass.
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D_ARRAY(_AlbedoArray);
            SAMPLER(sampler_AlbedoArray);
            TEXTURE2D_ARRAY(_NormalArray);
            SAMPLER(sampler_NormalArray);
            float _WindStrength;
            float _CutoutMinSlice;
            float _CutoutMaxSlice;
            float _DiagnosticMode;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float2 uv2        : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float  slice       : TEXCOORD3;
                float  fogFactor   : TEXCOORD4;
                float  faceFlag    : TEXCOORD5;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS;
                float3 posWS = TransformObjectToWorld(posOS);
                bool customDetail = IN.uv2.y >= 1.5;
                bool groundDetail = customDetail ||
                    (IN.uv2.x >= _CutoutMinSlice && IN.uv2.x <= _CutoutMaxSlice);
                float detailHeight = groundDetail ? saturate(IN.uv.y) : 0.0;
                float wind = sin(_Time.y * 1.6 + posWS.x * 0.35 + posWS.z * 0.35);
                // Tree crowns keep a very small sway. Ground details bend from
                // their base instead of translating the whole plant as a cube.
                float treeSway = groundDetail ? 0.0 : wind * _WindStrength * 0.08;
                float detailSway = wind * _WindStrength * 0.32 * detailHeight;
                posWS.x += treeSway + detailSway;
                posWS.z += cos(_Time.y * 1.3 + posWS.z * 0.3) *
                    (_WindStrength * (groundDetail ? 0.24f : 0.06f) * (groundDetail ? detailHeight : 1.0));
                OUT.positionWS = posWS;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.slice = IN.uv2.x;
                OUT.faceFlag = IN.uv2.y;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            float3 PerturbNormal(float3 N, float3 normalSample)
            {
                float3 tn = normalSample * 2.0 - 1.0;
                tn.xy *= 0.35;
                // Match the world-axis UV layout emitted by GreedyMesher for
                // solid voxel faces. Crossed plant quads do not use this frame.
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

            float LC_LeafHash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float LC_LeafNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(LC_LeafHash(i), LC_LeafHash(i + float2(1, 0)), f.x),
                    lerp(LC_LeafHash(i + float2(0, 1)), LC_LeafHash(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings IN, bool isFront : SV_IsFrontFace) : SV_Target
            {
                uint slice = (uint)(IN.slice + 0.5);
                // UV2 is a constant per quad, but perspective interpolation can
                // put an integer slice a fraction below its encoded value.
                // Use the rounded ID for every slice test, not just sampling.
                float sliceId = (float)slice;
                bool customDetail = IN.faceFlag >= 1.5;
                bool groundDetail = customDetail ||
                    (sliceId >= _CutoutMinSlice && sliceId <= _CutoutMaxSlice);
                bool internalFace = !groundDetail && IN.faceFlag > 0.5;
                // Keep continuous greedy UVs for hardware mipmap selection.
                // Crossed vegetation quads use their own 0..1 plant UVs.
                float2 uvr = IN.uv;
                float4 alb = SAMPLE_TEXTURE2D_ARRAY(_AlbedoArray, sampler_AlbedoArray, uvr, slice);
                float4 nrm = SAMPLE_TEXTURE2D_ARRAY(_NormalArray, sampler_NormalArray, uvr, slice);
                // CI-only isolation: 24 hides ground details, 25 hides trees.
                if (_DiagnosticMode > 23.5 && _DiagnosticMode < 24.5 && groundDetail)
                    clip(-1);
                if (_DiagnosticMode > 24.5 && _DiagnosticMode < 25.5 && !groundDetail)
                    clip(-1);
                // Mode 26 is a constant-color, tree-only capture. It uses the
                // rounded detail cutout so tree geometry can be inspected
                // without lighting or alpha noise.
                if (_DiagnosticMode > 25.5 && _DiagnosticMode < 26.5)
                {
                    if (groundDetail) clip(-1);
                    return half4(1.0, 0.0, 1.0, 1.0);
                }
                // Tree-only slice visualization: hide ground details first,
                // then show exactly which array slices remain visible.
                if (_DiagnosticMode > 28.5 && _DiagnosticMode < 29.5)
                {
                    if (groundDetail) clip(-1);
                    return half4(sliceId / 64.0, sliceId / 64.0, sliceId / 64.0, 1.0);
                }
                // Old cube details are clipped on horizontal faces. Custom
                // crossed quads are vertical and do not need this test.
                if (!customDetail && groundDetail && abs(IN.normalWS.y) > 0.5)
                    clip(-1);
                // Existing tree canopies keep their established solid-voxel
                // path. Only the newly added grass/fern/reed/flower slices use
                // the procedural alpha mask, so their blades have open space.
                if (groundDetail)
                    clip(alb.a - 0.5);

                float3 albedo = alb.rgb;
                // Subtle world-space colour patches prevent every oak crown
                // from using one flat green fill, while retaining voxel edges.
                float2 leafVariationPos = IN.positionWS.xz +
                    float2(IN.positionWS.y * 0.37, -IN.positionWS.y * 0.21);
                float leafVariation = LC_LeafNoise(leafVariationPos * 0.19f + float2(7.1, 13.7));
                albedo *= lerp(0.91f, 1.09f, leafVariation);
                float ao = nrm.a;
                float3 N = normalize(IN.normalWS);
                // Internal cutout faces are single-sided geometry viewed from
                // either side. Keep their lighting normal facing the viewer.
                if (!isFront) N = -N;
                // A crossed plant quad has an arbitrary world orientation;
                // its procedural normal map is not a meaningful tangent-space
                // surface. Keep the geometric normal for stable blade light.
                if (!groundDetail) N = PerturbNormal(N, nrm.xyz);

                if (_DiagnosticMode > 22.5 && _DiagnosticMode < 23.5)
                {
                    if (!internalFace) clip(-1);
                    return half4(1.0, 0.0, 0.0, 1.0);
                }
                if (_DiagnosticMode > 19.5 && _DiagnosticMode < 20.5)
                    return half4(N * 0.5 + 0.5, 1.0);
                if (_DiagnosticMode > 20.5 && _DiagnosticMode < 21.5)
                    return half4(1.0, 0.0, 1.0, 1.0);
                if (_DiagnosticMode > 21.5 && _DiagnosticMode < 22.5)
                    return half4(albedo, 1.0);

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
                // Leaves are thin, two-sided surfaces. Wrapped diffuse and a
                // small transmission term keep shaded foliage readable while
                // retaining the direction of the sunlight.
                half NdotL = dot(N, mainLight.direction);
                // Keep a small two-sided fill for plants, but do not wash out
                // the directional shading of dense voxel crowns.
                float wrap = groundDetail ? 0.22 : 0.10;
                half wrappedNdotL = saturate((NdotL + wrap) / (1.0 + wrap));
                half shadowFloor = groundDetail ? 0.72 : 0.78;
                half leafShadow = lerp(shadowFloor, 1.0, mainLight.shadowAttenuation);
                half3 diffuse = albedo * mainLight.color * leafShadow * wrappedNdotL;
                float hemisphere = saturate(N.y * 0.5 + 0.5);
                float3 skyFill = float3(0.75, 0.85, 1.00);
                float3 groundFill = float3(0.50, 0.45, 0.38);
                float ambientStrength = groundDetail ? 0.48 : 0.38;
                float ambientShadowFill = groundDetail
                    ? lerp(1.35f, 1.0f, saturate(mainLight.shadowAttenuation)) : 1.0f;
                half3 ambient = albedo * lerp(groundFill, skyFill, hemisphere) * ambientStrength * ambientShadowFill;
                half backlit = pow(saturate(-NdotL), 1.5);
                float transmissionStrength = groundDetail ? 0.22 : 0.16;
                half3 transmitted = albedo * float3(0.35, 0.65, 0.25) *
                    backlit * leafShadow * transmissionStrength;

                half3 color = (diffuse + ambient + transmitted) * ao;
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // Foliage and small plants must participate in the main light's
        // shadow map. The cutout test is shared with ForwardLit so a blade
        // casts a blade-shaped shadow instead of a solid quad shadow.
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

            TEXTURE2D_ARRAY(_AlbedoArray);
            SAMPLER(sampler_AlbedoArray);
            float _WindStrength;
            float _CutoutMinSlice;
            float _CutoutMaxSlice;
            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float slice : TEXCOORD1;
                float faceFlag : TEXCOORD2;
            };

            ShadowVaryings ShadowPassVertex(ShadowAttributes input)
            {
                ShadowVaryings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                bool customDetail = input.uv2.y >= 1.5;
                bool groundDetail = customDetail ||
                    (input.uv2.x >= _CutoutMinSlice && input.uv2.x <= _CutoutMaxSlice);
                float detailHeight = groundDetail ? saturate(input.uv.y) : 0.0;
                float wind = sin(_Time.y * 1.6 + posWS.x * 0.35 + posWS.z * 0.35);
                float treeSway = groundDetail ? 0.0 : wind * _WindStrength * 0.08;
                float detailSway = wind * _WindStrength * 0.32 * detailHeight;
                posWS.x += treeSway + detailSway;
                posWS.z += cos(_Time.y * 1.3 + posWS.z * 0.3) *
                    (_WindStrength * (groundDetail ? 0.24f : 0.06f) * (groundDetail ? detailHeight : 1.0));

                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - posWS);
                #else
                float3 lightDirectionWS = _LightDirection;
                #endif
                posWS = ApplyShadowBias(posWS, normalWS, lightDirectionWS);
                output.positionCS = TransformWorldToHClip(posWS);
                #if UNITY_REVERSED_Z
                output.positionCS.z = min(output.positionCS.z, output.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                output.positionCS.z = max(output.positionCS.z, output.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                output.uv = input.uv;
                output.slice = input.uv2.x;
                output.faceFlag = input.uv2.y;
                return output;
            }

            half4 ShadowPassFragment(ShadowVaryings input) : SV_Target
            {
                uint slice = (uint)(input.slice + 0.5);
                float4 alb = SAMPLE_TEXTURE2D_ARRAY(_AlbedoArray, sampler_AlbedoArray, input.uv, slice);
                bool customDetail = input.faceFlag >= 1.5;
                bool groundDetail = customDetail ||
                    ((float)slice >= _CutoutMinSlice && (float)slice <= _CutoutMaxSlice);
                if (groundDetail) clip(alb.a - 0.5);
                return 0;
            }
            ENDHLSL
        }
    }
}
