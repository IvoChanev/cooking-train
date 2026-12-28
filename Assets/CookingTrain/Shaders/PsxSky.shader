Shader "CookingTrain/PSX Sky"
{
    Properties { _Horizon ("Horizon", Vector) = (.5,.5,.5,1) _Top ("Top", Vector) = (.2,.2,.2,1) _Glow ("Glow", Vector) = (1,.8,.6,1) _Scroll ("Scroll", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "PsxCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Horizon, _Top, _Glow; float _Scroll;
            CBUFFER_END
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.p = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            float h(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float n(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h(i), h(i + float2(1,0)), f.x), lerp(h(i + float2(0,1)), h(i + float2(1,1)), f.x), f.y); }
            float4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.d); float up = saturate(d.y);
                float2 q = d.xz / (up + 0.18) * 1.6 + float2(0, _Scroll * 8 + _Time.y * 0.004);
                float c = n(q) * .55 + n(q * 2.3 + 7) * .3 + n(q * 5.1) * .15;
                float3 col = lerp(_Horizon.rgb, _Top.rgb, saturate(pow(up, .55) * 1.25));
                col = lerp(col, _Horizon.rgb * 1.12, smoothstep(.45, .75, c) * .55 * smoothstep(.02, .3, up));
                // A dead sun: a stain of light behind the ash.
                float s = saturate(dot(d, normalize(_PsxSunDir * float3(1, .45, 1))));
                col += _Glow.rgb * (pow(s, 90) * .5 + pow(s, 9) * .16);
                return float4(col, 1);
            }
            ENDHLSL
        }
    }
}
