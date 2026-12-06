Shader "Map/Typography/Blue Aura"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _NarrativeCurvature ("Narrative curvature", Float) = 0
        _Core ("Core tint", Color) = (.26,.61,1,1)
        _Halo ("Outer tint", Color) = (.51,.79,1,1)
        _Opacity ("Opacity", Range(0,1)) = .35
        _Softness ("Softness", Range(0,1)) = .8
        _Falloff ("Falloff", Range(.5,6)) = 2.7
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest [unity_GUIZTestMode]
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "NarrativeScreenLens.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Core, _Halo;
                half _Opacity, _Softness, _Falloff;
                float _NarrativeCurvature;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 viewport : TEXCOORD1; };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                o.viewport = o.positionCS.xy / o.positionCS.w;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // Invert the same lens used by the text without adding vertices to the aura quad.
                float2 unwarped = NarrativeLensInverse(i.viewport, _NarrativeCurvature);
                float2 delta = unwarped - i.viewport;
                float2 uv = i.uv + ddx(i.uv) * (delta.x / ddx(i.viewport.x))
                                 + ddy(i.uv) * (delta.y / ddy(i.viewport.y));
                float2 p = uv*2-1;
                float rr = dot(p,p);
                float shape = exp2(-rr*_Falloff) * (1-smoothstep(1-_Softness*.74,1,rr));
                half opacity = saturate(shape*_Opacity);
                half3 tint = lerp(_Core.rgb,_Halo.rgb,saturate(rr*1.6));
                return half4(tint*opacity,opacity);
            }
            ENDHLSL
        }
    }
}

