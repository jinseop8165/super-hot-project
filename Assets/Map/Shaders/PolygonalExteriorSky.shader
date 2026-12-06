Shader "Map/Polygonal Exterior Sky"
{
    Properties
    {
        _Seam ("Subtle facet boundary", Range(0, .18)) = .085
        _Horizon ("Horizon lift", Range(0, .20)) = .085
        _Tint ("Exterior color balance", Color) = (.98,.99,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-400" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Seam, _Horizon;
                half4 _Tint;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 face : TEXCOORD0;
                float3 direction : TEXCOORD1;
            };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // Draw only in visible background pixels, regardless of the camera's far clip distance.
                o.positionCS.z = UNITY_RAW_FAR_CLIP_VALUE * o.positionCS.w;
                o.face = input.color;
                o.direction = input.positionOS.xyz;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half elevation = normalize(input.direction).y;
                half horizon = exp2(-abs(elevation)*5);
                half seam = 1-smoothstep(.006h,.057h,input.face.a);
                half3 color = input.face.rgb * _Tint.rgb;
                color += horizon * _Horizon;
                color -= seam * _Seam;
                return half4(max(0,color),1);
            }
            ENDHLSL
        }
    }
}
