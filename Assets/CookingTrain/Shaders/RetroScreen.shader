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
            float2 h2(float2 p) { return frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)))) * 43758.5453); }
            // Needles of ice: every cell holds a few thin blades lying in their own direction, as frost grows on a pane.
            float needles(float2 p) { float2 g = floor(p), f = frac(p); float v = 0; for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { float2 o = float2(x, y), r = h2(g + o), d = f - o - r; float a = r.x * 6.28 + r.y * 3; float2 u = float2(cos(a), sin(a)); float along = dot(d, u), side = abs(dot(d, float2(-u.y, u.x))); float len = .5 + .7 * r.y; float blade = saturate(1 - side * (9 + 14 * saturate(along / len))) * step(0, along) * saturate(1.15 - along / len); float barb = saturate(1 - abs(frac(along * 7) - .5) * 5) * saturate(1 - side * 5) * step(0, along) * saturate(1 - along / len) * .55; v = max(v, max(blade, barb)); } return v; }
            float h(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 45758.5453); }
            float n(float2 p) { float2 i = floor(p), f = frac(p); return lerp(lerp(h(i), h(i + float2(1,0)), f.x), lerp(h(i + float2(0,1)), h(i + float2(1,1)), f.x), f.y); }
            float4 frag(V i) : SV_Target
            {
                float2 px = floor(i.uv * _Res.xy); float2 uv = (px + .5) * _Res.zw;
                float2 q = i.uv * 2 - 1; float edge = dot(q * float2(.85, .95), q * float2(.85, .95));
                float ice = n(px * .035) * .55 + n(px * .11) * .3 + n(px * .4) * .15;
                float grow = smoothstep(1.75 - _Frost * 1.35, 2.25 - _Frost * 1.05, edge + ice * .8) * saturate(_Frost * 2.5);
                float vein = grow > .01 ? saturate(max(needles(px * .035 + ice * .5), needles(px * .08 + 7.3) * .7) + .25 * n(px * .8) * ice) : 0;
                // Looking through the ice bends and smears what is behind it.
                uv += (float2(ice, vein) - .5) * grow * _Res.zw * 11;
                float3 c = tex2D(_MainTex, uv).rgb;
                if (grow > .02) c = (c + tex2D(_MainTex, uv + _Res.zw * float2(3, 1) * grow).rgb + tex2D(_MainTex, uv - _Res.zw * float2(2, 3) * grow).rgb) / 3;
                c = c / (1 + max(0, max(c.r, max(c.g, c.b)) - .8) * .8); // soft shoulder instead of hard clipping
                c = lerp(c, dot(c, float3(.3, .59, .11)) * lerp(float3(1, 1, 1), float3(.80, .96, 1.16), _Frost), max(_Grey, _Frost * .6));
                c *= 1 - saturate(edge - .35) * .42;
                c *= 1 - _Frost * .35 * saturate(edge * .9);
                c = lerp(c, float3(.58, .69, .79) * (.2 + ice * .42 + vein * .42), grow * (.5 + .34 * vein));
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
