Shader "Map/Continuous Exterior Glass"
{
    Properties
    {
        _Environment ("Exterior environment reflection", Cube) = "gray" {}
        _Tint ("Glass tint", Color) = (.82,.91,.97,1)
        _Smoothness ("Smoothness", Range(0,1)) = .94
        _Opacity ("Transmission balance", Range(0,1)) = .52
        _Fresnel ("Edge reflection", Range(0,1)) = .74
        _JointWidth ("Panel joint width", Range(0.005,.07)) = .020
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-30" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURECUBE(_Environment);
            SAMPLER(sampler_Environment);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Smoothness, _Opacity, _Fresnel, _JointWidth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 panels : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 panels : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.panels = input.panels;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 n = normalize(input.normalWS) * IS_FRONT_VFACE(face,1,-1);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = saturate(dot(n,view));
                half fresnel = pow(1-facing,3);
                half3 reflected = SAMPLE_TEXTURECUBE_LOD(_Environment,sampler_Environment,
                    reflect(-view,n),(1-_Smoothness)*5).rgb;
                half3 baseGlass = lerp(_Tint.rgb*.61h,_Tint.rgb*reflected,.41h + fresnel*_Fresnel*.53h);
                float2 local = frac(input.panels);
                float2 edges = min(local,1-local);
                float2 aa = max(fwidth(input.panels),.0006);
                float2 strips = 1-smoothstep(_JointWidth-aa,_JointWidth+aa,edges);
                half joint = saturate(max(strips.x,strips.y));
                half pane = frac(sin(dot(floor(input.panels),float2(13.71,27.43)))*1531.3);
                half3 color = lerp(baseGlass * (.82h+.21h*pane), _Tint.rgb*.22h, joint*.78h);
                half alpha = saturate(_Opacity + fresnel*.33h + joint*.36h);
                return half4(MixFog(color,input.fog)*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
