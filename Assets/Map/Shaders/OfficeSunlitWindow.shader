Shader "Map/Office Sunlit Window"
{
    Properties
    {
        [HDR] _SunColor ("Sunlight", Color) = (1.48, 1.60, 1.76, 1)
        _EdgeColor ("Edge tint", Color) = (0.76, 0.85, 0.96, 1)
        _EdgeStrength ("Edge falloff", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "SunlitWindow"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SunColor;
                half4 _EdgeColor;
                half _EdgeStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half heightOS : TEXCOORD0;
                half fog : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.heightOS = input.positionOS.y;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half edge = (1.0h - smoothstep(-0.84h, -0.20h, input.heightOS)) * _EdgeStrength;
                return half4(MixFog(lerp(_SunColor.rgb, _EdgeColor.rgb, edge), input.fog), 1);
            }
            ENDHLSL
        }
    }
}
