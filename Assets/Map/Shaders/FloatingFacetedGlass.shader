Shader "Map/Floating Faceted Glass"
{
    Properties
    {
        _Environment ("Exterior reflection cubemap", Cube) = "gray" {}
        _Tint ("Glass tint", Color) = (.82,.91,.97,1)
        _Smoothness ("Smoothness", Range(0,1)) = .92
        _Opacity ("Body opacity", Range(0,1)) = 1
        _Fresnel ("Fresnel strength", Range(0,1)) = .80
        [HideInInspector] _DepthWrite ("Depth write", Float) = 1
        [HideInInspector] _DstBlend ("Destination blend", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One [_DstBlend]
            ZWrite [_DepthWrite]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURECUBE(_Environment);
            SAMPLER(sampler_Environment);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Smoothness, _Opacity, _Fresnel;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 facet : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.facet = input.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half fresnel = pow(1.0h - saturate(dot(n,v)),3.0h);
                half3 reflection = SAMPLE_TEXTURECUBE_LOD(_Environment,sampler_Environment,
                    reflect(-v,n),(1-_Smoothness)*5).rgb;
                half3 sun = GetMainLight().direction;
                half key = saturate(dot(n,sun));
                half3 body = _Tint.rgb * input.facet.rgb * (.21h + .36h*key);
                half3 color = lerp(body, reflection * _Tint.rgb, .22h + fresnel*_Fresnel*.68h);
                color = lerp(color,reflection*.62h + .24h,saturate(input.facet.a)*.45h);
                half alpha = saturate(_Opacity + fresnel*.27h + input.facet.a*.09h);
                return half4(MixFog(color,input.fog)*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
