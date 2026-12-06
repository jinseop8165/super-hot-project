Shader "Map/High-Key Daylight Glass"
{
    Properties
    {
        [HDR] _SunColor ("Sunlight", Color) = (1.48, 1.60, 1.76, 1)
        _EmissionIntensity ("HDR emission intensity", Range(0,5)) = 1
        _EdgeColor ("Edge tint", Color) = (0.76, 0.85, 0.96, 1)
        _Transmission ("Exterior transmission", Range(0,1)) = 0
        _EdgeStrength ("Edge falloff", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "SunlitWindow"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SunColor;
                half4 _EdgeColor;
                half _EdgeStrength;
                half _Transmission;
                half _EmissionIntensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half2 paneOS : TEXCOORD0;
                half fog : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.paneOS = input.positionOS.xy;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half edge = (1.0h - smoothstep(-0.84h, -0.20h, input.paneOS.y)) * _EdgeStrength;
                half skyBand = smoothstep(-.38h, .67h, input.paneOS.y);
                half sweep = 1.0h - smoothstep(.06h, .40h, abs(input.paneOS.y + .24h * input.paneOS.x - .12h));
                half3 skylight = lerp(_SunColor.rgb * .73h, _SunColor.rgb, skyBand);
                skylight = lerp(skylight, _EdgeColor.rgb, edge * .90h);
                skylight += sweep * half3(.10h, .13h, .18h);
                half alpha = saturate(1 - _Transmission + edge * _Transmission * .35h);
                return half4(MixFog(skylight * _EmissionIntensity, input.fog) * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
