Shader "EAS/RealisticVFX"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint Color", Color) = (1,1,1,1)
        _LightResponse ("Environment Light Response", Range(0, 1)) = 0.42
        _EmissiveBoost ("Emissive Boost", Range(0.5, 2.5)) = 1.15
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Transparent"
            "Queue"="Transparent"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
        }

        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            Name "RealisticVFXForward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float3 positionWS : TEXCOORD1;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _LightResponse;
                half _EmissiveBoost;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                half4 col = tex * IN.color;

                // Sample real-time URP main light + skybox spherical harmonics ambient
                Light mainLight = GetMainLight();
                half3 skyAmbient = SampleSH(half3(0, 1, 0));
                half3 envColor = saturate(mainLight.color.rgb * 0.55h + skyAmbient * 0.65h);
                half envLuma = dot(envColor, half3(0.299h, 0.587h, 0.114h));

                // Human-eye adaptation: natural warm/cool color tinting from sun/sky & softer glow in bright sunlight
                half3 tinted = lerp(col.rgb, col.rgb * (envColor * 1.15h + half3(0.18h, 0.16h, 0.14h)), _LightResponse);
                half daylightBalance = lerp(1.32h, 0.94h, saturate(envLuma));
                col.rgb = tinted * (_EmissiveBoost * daylightBalance);

                return col;
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
