Shader "LestingCraft/Skybox/PartlyCloudy"
{
    Properties
    {
        _SkyTexture ("Partly cloudy panorama", 2D) = "white" {}
        _HorizonColor ("Horizon tint", Color) = (0.68,0.78,0.88,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            // URP draws the skybox after opaque geometry. Depth-test it so
            // terrain and foliage remain visible; transparent water still
            // draws afterward as usual.
            ZTest LEqual
            HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_SkyTexture);
        SAMPLER(sampler_SkyTexture);
        float4 _HorizonColor;

        struct Attributes
        {
            float4 positionOS : POSITION;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 directionOS : TEXCOORD0;
        };

        Varyings vert(Attributes IN)
        {
            Varyings OUT;
            VertexPositionInputs input = GetVertexPositionInputs(IN.positionOS.xyz);
            OUT.positionCS = input.positionCS;
            // Unity's skybox mesh is camera-centred. Use its object-space
            // vertices as the view direction; world position would include
            // the player's world offset and distort the panorama.
            OUT.directionOS = IN.positionOS.xyz;
            return OUT;
        }

        half4 frag(Varyings IN) : SV_Target
        {
            float3 direction = normalize(IN.directionOS);
            // Equirectangular panorama lookup. The lower hemisphere is gently
            // replaced by the horizon tint so the HDRI's ground does not show
            // through a hole in the voxel world.
            float u = atan2(direction.z, direction.x) * 0.159154943 + 0.5;
            // Unity texture V is bottom-origin; negate Y so the image's sky
            // remains at the top of the panorama.
            float v = acos(clamp(-direction.y, -1.0, 1.0)) * 0.318309886;
            // Barely perceptible drift keeps the panorama alive without
            // moving the horizon or affecting the world simulation.
            u = frac(u + _Time.y * 0.0007);
            float3 panorama = SAMPLE_TEXTURE2D(_SkyTexture, sampler_SkyTexture, float2(u, v)).rgb;
            float aboveHorizon = smoothstep(-0.10, 0.16, direction.y);
            float3 color = lerp(_HorizonColor.rgb, panorama, aboveHorizon);
            return half4(color, 1.0);
        }
        ENDHLSL
        }
    }
    Fallback Off
}
