Shader "CookingTrain/PSX Glass"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} _Color ("Tint", Color) = (1,1,1,.35) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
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
                float4 _MainTex_ST, _Color;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; float3 n : TEXCOORD2; float4 c : COLOR; };
            V vert(A i) { V o; o.wp = TransformObjectToWorld(i.p.xyz); o.p = PsxSnap(TransformWorldToHClip(o.wp)); o.uv = TRANSFORM_TEX(i.uv, _MainTex); o.n = TransformObjectToWorldNormal(i.n); o.c = i.c; return o; }
            float4 frag(V i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * _Color * i.c;
                return float4(PsxFog(t.rgb * (PsxLight(i.wp, float3(0,1,0)) + 0.1), i.wp), t.a);
            }
            ENDHLSL
        }
    }
}
