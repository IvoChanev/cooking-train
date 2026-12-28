Shader "CookingTrain/PSX Lit"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HDR] _Emission ("Emission", Color) = (0,0,0,0)
        _Snow ("Snow on top faces", Range(0,1)) = 0
        _Affine ("Affine warp", Range(0,1)) = 0.55
        _FogScale ("Fog amount", Range(0,1)) = 1
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "PsxCommon.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _Color, _Emission; float _Snow, _Affine, _Cutoff, _FogScale;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; noperspective float2 uvA : TEXCOORD1; float3 wp : TEXCOORD2; float3 n : TEXCOORD3; float4 c : COLOR; };
            V vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o; o.wp = TransformObjectToWorld(i.p.xyz); o.p = PsxSnap(TransformWorldToHClip(o.wp));
                o.uv = o.uvA = TRANSFORM_TEX(i.uv, _MainTex); o.n = TransformObjectToWorldNormal(i.n); o.c = i.c; return o;
            }
            float4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                // Affine warp fades out close to the camera, where it would tear large faces apart.
                float near = saturate((distance(i.wp, _WorldSpaceCameraPos) - 1.2) / 3);
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, lerp(i.uv, i.uvA, _Affine * near)) * i.c;
                clip(t.a - _Cutoff);
                float3 n = normalize(i.n) * (front ? 1 : -1), albedo = t.rgb * _Color.rgb;
                float snow = _Snow * smoothstep(0.45, 0.75, n.y) * (PsxCar(i.wp + n * 0.1) < 0 ? 1 : 0);
                float2 g = floor(i.uv * 24); float grain = frac(sin(dot(g, float2(12.99, 78.23))) * 43758.5);
                albedo = lerp(albedo, float3(0.78, 0.82, 0.88) * (0.86 + 0.16 * grain), snow);
                float3 lit = albedo * PsxLight(i.wp, n) + _Emission.rgb * t.rgb;
                return float4(lerp(lit, PsxFog(lit, i.wp), _FogScale), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            Cull [_Cull] ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "PsxCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _Color, _Emission; float _Snow, _Affine, _Cutoff, _FogScale;
            CBUFFER_END
            float4 vert(float4 p : POSITION) : SV_POSITION { return PsxSnap(TransformObjectToHClip(p.xyz)); }
            float4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
