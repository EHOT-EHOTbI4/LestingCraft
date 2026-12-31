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
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 _ShallowColor;
            float4 _DeepColor;
            float _Lava;
            float _WaterSlice;

            TEXTURE2D_ARRAY(_AlbedoArray);
            SAMPLER(sampler_AlbedoArray);
            TEXTURE2D_ARRAY(_NormalArray);
            SAMPLER(sampler_NormalArray);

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

            float WaveNormal(float2 p, out float2 n)
            {
                float t = _Time.y;
                float nx = sin(p.x * 0.6 + t * 1.5) + sin(p.y * 0.4 - t * 1.1);
                float ny = cos(p.y * 0.5 + t * 1.2) + cos(p.x * 0.3 + t * 0.9);
                n = float2(nx, ny) * 0.5;
                return nx * ny;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS);
                float2 n;
                WaveNormal(posWS.xz * 0.15, n);
                posWS.y += n.x * 0.15 * (1.0 - _Lava);
                OUT.positionWS = posWS;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                uint slice = (uint)(_WaterSlice + 0.5);
                float2 uvr = frac(IN.uv);
                float4 waterAlbedo = SAMPLE_TEXTURE2D_ARRAY(_AlbedoArray, sampler_AlbedoArray, uvr, slice);
                float4 waterNormal = SAMPLE_TEXTURE2D_ARRAY(_NormalArray, sampler_NormalArray, uvr, slice);

                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 N = normalize(IN.normalWS);
                float3 tn = waterNormal.xyz * 2.0 - 1.0;
                tn.xy *= 0.25;
                N = normalize(N + float3(tn.x, 0, tn.y) * 0.18 * (1.0 - _Lava));
                float2 wave;
                WaveNormal(IN.positionWS.xz * 0.15, wave);
                N = normalize(N + float3(wave.x, 0, wave.y) * 0.10 * (1.0 - _Lava));
                float fres = pow(1.0 - saturate(dot(N, viewDir)), 3.0);

                float3 base = lerp(_DeepColor.rgb, _ShallowColor.rgb, fres);
                base = lerp(base, waterAlbedo.rgb, 0.28) * (0.85 + 0.25 * fres);

                Light mainLight = GetMainLight();
                half NdotL = saturate(dot(N, mainLight.direction));
                half3 lit = base * (0.45 + 0.55 * NdotL);
                float3 hVec = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(N, hVec)), 90.0);
                lit += mainLight.color * spec * (0.35 + 0.65 * fres) * (1.0 - _Lava);

                float alpha = lerp(0.76, 0.92, fres);
                if (_Lava > 0.5)
                {
                    float glow = 0.6 + 0.4 * sin(_Time.y * 3.0 + IN.positionWS.x * 0.5 + IN.positionWS.z * 0.5);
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
