Shader "Intro/Cold CRT"
{
    Properties
    {
        [PerRendererData] _MainTex ("Phosphor mask", 2D) = "black" {}
        _Glow ("Phosphor spill", Range(0, 1)) = 0.48
        _Grain ("Glass grain", Range(0, 1)) = 0.42
        _Scanlines ("Scanline strength", Range(0, 1)) = 0.20
        _Reflection ("Glass reflection", Range(0, 1)) = 0.28
        [HideInInspector] _LoadProgress ("Loading progress", Float) = -1
        [HideInInspector] _Clock ("Unscaled time", Float) = 0
        [HideInInspector] _Aspect ("Display aspect", Float) = 1.777778
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                float _Glow, _Grain, _Scanlines, _Reflection;
                float _LoadProgress, _Clock, _Aspect;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float Grain(float2 p)
            {
                float3 q = frac(float3(p.xyx) * .1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Mask(float2 uv, float2 offset)
            {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + offset).r;
            }

            float LoadingBar(float2 uv)
            {
                float2 barPosition = uv - float2(.5, .495);
                float2 size = float2(.28, .023);
                float2 edge = size - abs(barPosition);
                float box = step(0, min(edge.x, edge.y));
                float outline = box * (1 - step(.0035, min(edge.x, edge.y)));
                float fillEnd = lerp(-.272, .272, saturate(_LoadProgress));
                float body = step(abs(barPosition.y), .014) * step(-.272, barPosition.x) * step(barPosition.x, fillEnd) * step(.0001, _LoadProgress);
                return step(0, _LoadProgress) * (outline * .55 + box * .035 + body * .84);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 glass = uv * 2 - 1;
                float2 fit = float2(max(1, _Aspect / 1.777778), max(1, 1.777778 / _Aspect));
                float2 signalUV = (uv - .5) * fit + .5;
                float bar = LoadingBar(signalUV);

                // Short horizontal sync errors recur without continuously shaking the text.
                float tick = floor(_Clock * 28);
                float beat = frac((_Clock + .52) / 3.7);
                float burst = 1 - smoothstep(.027, .071, beat);
                float row = floor(uv.y * 124);
                float rowNoise = Grain(float2(row, tick));
                float gate = step(.76, rowNoise);
                float tear = (rowNoise - .5) * .026 * gate * burst;
                signalUV.x += sin(_Clock * 9 + uv.y * 34) * .00020 + tear;
                float2 px = abs(_MainTex_TexelSize.xy);
                float center = Mask(signalUV, 0);
                float warm = Mask(signalUV, float2(px.x * .24, 0));
                float blue = Mask(signalUV, float2(-px.x * .33, 0));
                float haze = (
                    Mask(signalUV, float2(px.x * 2.1, 0)) + Mask(signalUV, float2(-px.x * 2.1, 0)) +
                    Mask(signalUV, float2(0, px.y * 1.8)) + Mask(signalUV, float2(0, -px.y * 1.8))) * .25;
                float spill = (
                    Mask(signalUV, px * float2(5, 3)) + Mask(signalUV, px * float2(-5, 3)) +
                    Mask(signalUV, px * float2(5, -3)) + Mask(signalUV, px * float2(-5, -3))) * .25;

                float raster = uv.y * 284;
                float scan = 1 - _Scanlines * (.5 + .5 * cos(raster * 6.283185)) *
                    (1 - smoothstep(.36, .9, fwidth(raster)));
                float roll = exp(-abs(frac(uv.y + _Clock * .095) - .5) * 27);
                float flicker = .965 + .026 * sin(_Clock * 11) + .022 * Grain(float2(tick, 19));
                float grain = Grain(floor(uv * float2(708, 443)) + tick * 41) - .5;
                float glassFalloff = saturate(1 - dot(glass * float2(.54, .65), glass * float2(.54, .65)));
                float reflection = exp(-dot((glass - float2(-.34,.63))*float2(1.45,3.5),
                    (glass - float2(-.34,.63))*float2(1.45,3.5)));
                float edgeVeil = smoothstep(.6, 1.25, length(glass)) * saturate(glass.y + .3);
                float3 baseLight = float3(.0024,.0048,.0090) * (.34 + glassFalloff * .76);
                baseLight += (reflection * .022 + edgeVeil * .007) * _Reflection * float3(.47,.71,1.0);
                baseLight += grain * _Grain * float3(.0030,.0055,.0090);
                baseLight += roll * float3(.0006,.0012,.0022);

                baseLight += burst * gate * (.005 + max(0, grain) * .032) * float3(.45,.70,1);

                float3 phosphor = float3(warm*.65, center*.79, blue*.94);
                phosphor = pow(saturate(phosphor), 1.19);
                phosphor += (haze * .44 + spill * .22) * _Glow * float3(.25,.55,1);
                float speckle = Grain(floor(signalUV * float2(640, 360)) + tick * 17);
                phosphor *= lerp(.74, 1.17, speckle) * (1 - burst * gate * (1 - speckle) * .68);
                phosphor += bar * float3(.44,.69,.94);
                phosphor *= scan * flicker * (.78 + .22 * glassFalloff);
                return half4(max(0, baseLight + phosphor), 1);
            }
            ENDHLSL
        }
    }
}
