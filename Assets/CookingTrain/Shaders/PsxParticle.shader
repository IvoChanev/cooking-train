Shader "CookingTrain/PSX Particle"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Destination blend", Float) = 10
        _Lit ("Lit by surroundings", Range(0,1)) = 1
        _OutdoorOnly ("Hide inside carriages", Range(0,1)) = 0
        _Boost ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha [_Dst] ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "PsxCommon.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float _Dst, _Lit, _OutdoorOnly, _Boost;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; float4 c : COLOR; };
            V vert(A i) { V o; o.wp = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.wp); o.uv = i.uv; o.c = i.c; return o; }
            float4 frag(V i) : SV_Target
            {
                if (_OutdoorOnly > 0.5 && PsxCar(i.wp) >= 0) discard;
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.c; clip(t.a - 0.02);
                float3 c = t.rgb * _Boost * lerp(float3(1,1,1), PsxLight(i.wp, float3(0,1,0)) * 1.2 + 0.05, _Lit);
                if (_Lit > 0.5) c = PsxFog(c, i.wp);
                return float4(c, t.a);
            }
            ENDHLSL
        }
    }
}
