Shader "CookingTrain/Retro Screen"
{
    Properties { _MainTex ("View", 2D) = "black" {} _Res ("Resolution", Vector) = (480,270,0,0) _Frost ("Frost", Range(0,1)) = 0 _Hurt ("Hurt", Range(0,1)) = 0 _Fade ("Fade", Range(0,1)) = 0 _Grey ("Grey", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _Res; float _Frost, _Hurt, _Fade, _Grey;
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(appdata_base i) { V o; o.p = UnityObjectToClipPos(i.vertex); o.uv = i.texcoord.xy; return o; }
            static const float bayer[16] = { 0,8,2,10, 12,4,14,6, 3,11,1,9, 15,7,13,5 };
            float h(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 45758.5453); }
            float n(float2 p) { float2 i = floor(p), f = frac(p); return lerp(lerp(h(i), h(i + float2(1,0)), f.x), lerp(h(i + float2(0,1)), h(i + float2(1,1)), f.x), f.y); }
            float4 frag(V i) : SV_Target
            {
                float2 px = floor(i.uv * _Res.xy); float2 uv = (px + .5) * _Res.zw;
                float3 c = tex2D(_MainTex, uv).rgb;
                c = c / (1 + max(0, max(c.r, max(c.g, c.b)) - .8) * .8); // soft shoulder instead of hard clipping
                c = lerp(c, dot(c, float3(.3, .59, .11)), max(_Grey, _Frost * .45));
                float2 q = i.uv * 2 - 1; float edge = dot(q * float2(.85, .95), q * float2(.85, .95));
                c *= 1 - saturate(edge - .35) * .42;
                float ice = n(px * .09) * .5 + n(px * .23) * .3 + n(px * .61) * .2;
                float f = smoothstep(1.6 - _Frost * 1.0, 2.1 - _Frost * .8, edge + ice * .75);
                c = lerp(c, float3(.60, .74, .86) * (.35 + ice * .6), f * saturate(_Frost * 2) * .85);
                c = lerp(c, float3(.45, .02, .01), _Hurt * saturate(edge * .7 + .12));
                c *= 1 - _Fade;
                // 15-bit colour with ordered dither, done in display space like the real thing.
                c = pow(saturate(c), 1 / 2.2);
                float d = (bayer[(uint)px.x % 4 + ((uint)px.y % 4) * 4] + .5) / 16 - .5;
                c = floor(c * 31 + d + .5) / 31;
                return float4(pow(saturate(c), 2.2), 1);
            }
            ENDHLSL
        }
    }
}
