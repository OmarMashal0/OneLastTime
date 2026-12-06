Shader "OneLastTime/Level2/Rolling Fog"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FogColor ("Fog Color", Color) = (0, 0, 0, 0.46)
        _FogSpeed ("Fog Speed", Vector) = (0.4, 0, 0, 0)
        _FogSize ("Fog Size", Float) = 16
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "CanUseSpriteAtlas" = "True"
        }

        Pass
        {
            Name "RollingFog2D"
            Tags { "LightMode" = "Universal2D" }

            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _FogColor;
                float4 _FogSpeed;
                float _FogSize;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float GridValue(float2 cell)
            {
                return frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453);
            }

            float ValueNoise(float2 position)
            {
                float2 cell = floor(position);
                float2 weight = frac(position);
                weight = weight * weight * (3.0 - 2.0 * weight);

                float bottom = lerp(GridValue(cell), GridValue(cell + float2(1, 0)), weight.x);
                float top = lerp(GridValue(cell + float2(0, 1)), GridValue(cell + float2(1, 1)), weight.x);
                return lerp(bottom, top, weight.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 fogUV = (input.uv + _Time.y * _FogSpeed.xy) * _FogSize;
                float density = ValueNoise(fogUV) * 0.125
                    + ValueNoise(fogUV * 0.5) * 0.25
                    + ValueNoise(fogUV * 0.25) * 0.5;

                half spriteAlpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                half4 fog = _FogColor * density * input.color;
                fog.a *= spriteAlpha;
                return fog;
            }
            ENDHLSL
        }
    }
}
