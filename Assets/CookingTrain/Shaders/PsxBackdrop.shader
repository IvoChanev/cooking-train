Shader "CookingTrain/PSX Backdrop"
{
    Properties { _MainTex ("Photograph", 2D) = "white" {} _Fog ("Fog", Vector) = (.5,.5,.5,1) _Ink ("Ink", Vector) = (.1,.1,.1,1) _Show ("Show", Range(0,1)) = 1 _Scroll ("Scroll", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Background+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "PsxCommon.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _Fog, _Ink; float _Show, _Scroll;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; o.c = i.c; return o; }
            float4 frag(V i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(i.uv.x + _Scroll, i.uv.y));
                // The photograph sinks into the haze: strongest at the rooftops, gone at the ground.
                float3 c = lerp(_Ink.rgb, _Fog.rgb * 1.15, saturate(t.r * .9 + .12));
                c = lerp(_Fog.rgb, c, smoothstep(0, .28, i.uv.y) * .72);
                return float4(c, t.a * i.c.a * _Show);
            }
            ENDHLSL
        }
    }
}
