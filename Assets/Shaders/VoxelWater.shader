Shader "LestingCraft/VoxelWater"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.25,0.7,0.8,1)
        _DeepColor    ("Deep Color", Color)    = (0.02,0.18,0.35,1)
        _Lava         ("Is Lava", Range(0,1))  = 0
        _AlbedoArray  ("Albedo Array", 2DArray) = "" {}
        _NormalArray  ("Normal Array", 2DArray) = "" {}
        _WaterSlice   ("Water Slice", Float) = 7
        _WaterNormal  ("Unity ripple data", 2D) = "white" {}
        _FoamTexture  ("Unity foam detail", 2D) = "white" {}
        _FoamMask     ("Unity foam mask", 2D) = "white" {}
        _CausticsTexture ("Unity water caustics", 2D) = "black" {}
        _UseWaterTextures ("Use Unity water textures", Float) = 0
        _SkyColor ("Sky reflection", Color) = (0.48,0.66,0.82,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        LOD 100
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            // Water is a surface, not a volume of visible internal walls.
            // Correct voxel winding and backface culling remove the cyan
            // vertical artifacts seen through transparent side faces.
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 _ShallowColor;
            float4 _DeepColor;
            float4 _SkyColor;
            float _Lava;
            float _WaterSlice;
            float _UseWaterTextures;

            TEXTURE2D_ARRAY(_AlbedoArray);
            SAMPLER(sampler_AlbedoArray);
            TEXTURE2D_ARRAY(_NormalArray);
            SAMPLER(sampler_NormalArray);
            TEXTURE2D(_WaterNormal);
            SAMPLER(sampler_WaterNormal);
            TEXTURE2D(_FoamTexture);
            SAMPLER(sampler_FoamTexture);
            TEXTURE2D(_FoamMask);
            SAMPLER(sampler_FoamMask);
            TEXTURE2D(_CausticsTexture);
            SAMPLER(sampler_CausticsTexture);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);

                // Keep the voxel surface coherent: only a small top-face
                // displacement is used, while the detailed motion comes from
                // world-space texture sampling in the fragment stage.
                if (_Lava < 0.5 && normalWS.y > 0.5)
                {
                    float t = _Time.y;
                    float wave = sin(posWS.x * 0.42 + t * 1.1) +
                                 sin(posWS.z * 0.31 - t * 0.8) +
                                 cos(posWS.x * 0.23 - posWS.z * 0.27 + t * 0.7);
                    posWS.y += wave * 0.018;
                }

                OUT.positionWS = posWS;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normalWS;
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            float3 FaceTangent(float3 N)
            {
                float3 helper = abs(N.y) > 0.95 ? float3(1, 0, 0) : float3(0, 1, 0);
                return normalize(cross(helper, N));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                uint slice = (uint)(_WaterSlice + 0.5);
                float2 uvr = IN.uv;
                float4 waterAlbedo = SAMPLE_TEXTURE2D_ARRAY(_AlbedoArray, sampler_AlbedoArray, uvr, slice);
                float4 waterNormal = SAMPLE_TEXTURE2D_ARRAY(_NormalArray, sampler_NormalArray, uvr, slice);

                float3 N = normalize(IN.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float t = _Time.y;
                float2 worldUV = abs(N.y) > 0.5 ? IN.positionWS.xz :
                    (abs(N.x) > abs(N.z) ? IN.positionWS.zy : IN.positionWS.xy);

                float2 ripple = float2(0, 0);
                if (_UseWaterTextures > 0.5 && _Lava < 0.5)
                {
                    // Unity's Production Ready sample stores puddle_norm as
                    // data rather than as a conventionally imported normal
                    // map. Expand its two channels explicitly and scroll two
                    // scales to break up visible tiling.
                    float2 uvA = worldUV * 0.075 + float2(t * 0.018, t * 0.011);
                    float2 uvB = worldUV * 0.137 + float2(-t * 0.013, t * 0.021);
                    float2 nA = SAMPLE_TEXTURE2D(_WaterNormal, sampler_WaterNormal, uvA).rg * 2.0 - 1.0;
                    float2 nB = SAMPLE_TEXTURE2D(_WaterNormal, sampler_WaterNormal, uvB).rg * 2.0 - 1.0;
                    ripple = (nA + nB) * 0.5;
                }
                else
                {
                    // Procedural fallback keeps the material useful if a
                    // texture is missing from a stripped player build.
                    ripple.x = sin(worldUV.x * 0.6 + t * 1.5) + sin(worldUV.y * 0.4 - t * 1.1);
                    ripple.y = cos(worldUV.y * 0.5 + t * 1.2) + cos(worldUV.x * 0.3 + t * 0.9);
                    ripple *= 0.5;
                }

                float3 T = FaceTangent(N);
                float3 B = normalize(cross(N, T));
                float detail = waterNormal.a;
                N = normalize(N + (T * ripple.x + B * ripple.y) * 0.32 * detail * (1.0 - _Lava));

                float facing = saturate(dot(N, viewDir));
                float fresnel = pow(1.0 - facing, 4.0);
                fresnel = lerp(0.035, 1.0, fresnel);
                float3 reflectedDir = reflect(-viewDir, N);
                float3 skyReflection = lerp(_SkyColor.rgb * 0.72, _SkyColor.rgb * 1.12,
                    saturate(reflectedDir.y * 0.5 + 0.5));

                float3 base = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(0.18 + fresnel * 0.82));
                base = lerp(base, waterAlbedo.rgb, 0.05);
                Light mainLight = GetMainLight();
                float NdotL = saturate(dot(N, mainLight.direction));
                float3 lit = base * (0.58 + 0.42 * NdotL);
                lit += skyReflection * fresnel * 0.58;

                float3 halfVec = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(N, halfVec)), 110.0);
                lit += mainLight.color * spec * (0.35 + 0.65 * fresnel) * 1.25 * (1.0 - _Lava);

                float alpha = lerp(0.72, 0.91, fresnel);
                if (_UseWaterTextures > 0.5 && _Lava < 0.5)
                {
                    // Foam is restrained and modulated by Unity's mask; it is
                    // detail, not a white blanket over the whole water surface.
                    float2 foamUV = worldUV * 0.16 + float2(t * 0.025, -t * 0.017);
                    float foamDetail = SAMPLE_TEXTURE2D(_FoamTexture, sampler_FoamTexture, foamUV).r;
                    float foamMask = SAMPLE_TEXTURE2D(_FoamMask, sampler_FoamMask, worldUV * 0.035).r;
                    float foam = smoothstep(0.48, 0.78, foamDetail) * (0.35 + 0.65 * foamMask);
                    foam *= (0.18 + 0.30 * fresnel);
                    lit = lerp(lit, float3(0.88, 0.95, 1.0), foam);
                    alpha = max(alpha, foam * 0.85);

                    float2 causticUV = worldUV * 0.11 + float2(t * 0.009, -t * 0.007);
                    float3 caustics = SAMPLE_TEXTURE2D(_CausticsTexture, sampler_CausticsTexture, causticUV).rgb;
                    lit += caustics * 0.055 * (1.0 - fresnel);
                }

                if (_Lava > 0.5)
                {
                    float glow = 0.6 + 0.4 * sin(t * 3.0 + IN.positionWS.x * 0.5 + IN.positionWS.z * 0.5);
                    lit = _DeepColor.rgb * 2.0 + float3(1.0, 0.35, 0.05) * glow + waterAlbedo.rgb * 0.35;
                    alpha = 1.0;
                }

                lit = MixFog(lit, IN.fogFactor);
                return half4(lit, alpha);
            }
            ENDHLSL
        }
    }
}
