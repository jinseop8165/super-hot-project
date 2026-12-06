Shader "Map/Depth-Aware Light Shaft"
{
    Properties
    {
        [HDR] _LightColor ("Light color", Color) = (0.91,0.96,1,1)
        _Intensity ("Shaft intensity", Range(0,4)) = 0.62
        _Density ("Beam density", Range(0,2)) = 0.82
        _BeamLength ("Beam length within bounds", Range(0.1,1)) = 1
        _BeamWidth ("Beam width within bounds", Range(0.1,1)) = 0.90
        _EdgeSoftness ("Edge softness", Range(0.05,0.9)) = 0.50
        _Falloff ("Distance falloff", Range(0.5,6)) = 1.8
        _DepthFade ("Depth fade in meters", Range(0.01,1)) = 0.26
        _ShadowInfluence ("Main-light shadow influence", Range(0,1)) = 0.42
        _Glow ("Glow intensity", Range(0,2)) = 0.56
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+35" "RenderType"="Transparent" }
        Pass
        {
            Name "LightShaft"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One One
            ColorMask RGB
            Cull Front
            ZTest Always
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LightColor;
                half _Intensity, _Density, _BeamLength, _BeamWidth, _EdgeSoftness;
                half _Falloff, _DepthFade, _ShadowInfluence, _Glow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 cameraWS = GetCameraPositionWS();
                float3 rayWS = normalize(input.positionWS - cameraWS);
                float3 cameraOS = TransformWorldToObject(cameraWS);
                float3 rayOS = TransformWorldToObjectDir(rayWS, false);
                float3 axis = lerp(-1.0, 1.0, step(0.0, rayOS));
                float3 inv = axis / max(abs(rayOS), 1e-6);
                float3 a = (-0.5 - cameraOS) * inv;
                float3 b = ( 0.5 - cameraOS) * inv;
                float3 lo = min(a,b);
                float3 hi = max(a,b);
                float nearT = max(0, max(lo.x, max(lo.y, lo.z)));
                float farT = min(hi.x, min(hi.y, hi.z));

                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
                #endif
                float3 surfaceWS = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float surfaceT = dot(surfaceWS - cameraWS, rayWS);
                farT = min(farT, surfaceT);
                if (farT <= nearT) return 0;

                const int steps = 12;
                float stride = (farT - nearT) / steps;
                float total = 0;
                [loop] for (int i = 0; i < steps; i++)
                {
                    float t = nearT + (i + .5) * stride;
                    float3 p = cameraOS + rayOS * t;
                    float u = (p.z + .5) / _BeamLength;
                    float radius = _BeamWidth * lerp(.19, .50, saturate(u));
                    float edge = 1 - smoothstep(1 - _EdgeSoftness, 1, length(p.xy) / radius);
                    float along = smoothstep(0,.045,u) * (1 - smoothstep(.76,1,u));
                    float fade = saturate((surfaceT - t) / _DepthFade);
                    float light = 1;
                    #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                        if (edge * along > 0.01 && _ShadowInfluence > .01)
                            light = lerp(1, MainLightRealtimeShadow(TransformWorldToShadowCoord(cameraWS + rayWS*t)), _ShadowInfluence);
                    #endif
                    total += edge * along * exp2(-_Falloff * u) * fade * light;
                }
                float scattering = 1 - exp2(-total * stride * _Density);
                return half4(_LightColor.rgb * scattering * _Intensity * (1 + _Glow * scattering), 0);
            }
            ENDHLSL
        }
    }
}
