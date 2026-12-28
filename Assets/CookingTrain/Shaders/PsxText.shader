Shader "CookingTrain/PSX Text"
{
    Properties { _MainTex ("Font", 2D) = "white" {} _Color ("Tint", Color) = (1,1,1,1) _Glow ("Glow", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off ZTest LEqual Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "PsxCommon.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _Color; float _Glow;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; float3 n : TEXCOORD2; float4 c : COLOR; };
            V vert(A i) { V o; o.wp = TransformObjectToWorld(i.p.xyz); o.p = PsxSnap(TransformWorldToHClip(o.wp)); o.uv = i.uv; o.c = i.c; o.n = TransformObjectToWorldNormal(float3(0, 0, -1)); return o; }
            float4 frag(V i) : SV_Target
            {
                float a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * i.c.a * _Color.a; clip(a - 0.1);
                float3 c = i.c.rgb * _Color.rgb; c = lerp(c * PsxLight(i.wp, normalize(i.n)), c, _Glow);
                return float4(PsxFog(c, i.wp), a);
            }
            ENDHLSL
        }
    }
}
