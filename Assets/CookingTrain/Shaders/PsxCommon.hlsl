#ifndef PSX_COMMON
#define PSX_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Filled in by PsxLighting.cs, WorldView.cs and RetroCamera.cs
float4 _PsxLightPos[16], _PsxLightCol[16];
float _PsxLightCount;
float4 _PsxCarMin[3], _PsxCarMax[3], _PsxCarAmbient[3];
float4 _PsxFogColor, _PsxFogParams, _PsxSkyAmbient, _PsxGroundAmbient, _PsxSunColor, _PsxSnapRes;
float3 _PsxSunDir; float _PsxIndoor;

// PS1 hardware had no sub-pixel precision: vertices jump between whole pixels.
float4 PsxSnap(float4 clip)
{
    float2 res = max(_PsxSnapRes.xy, 60) * 0.75;
    float2 ndc = clip.xy / max(clip.w, 0.0001);
    ndc = round(ndc * res) / res;
    clip.xy = clip.w > 0.05 ? ndc * clip.w : clip.xy;
    return clip;
}

int PsxCar(float3 p)
{
    for (int i = 0; i < 3; i++) if (all(p > _PsxCarMin[i].xyz) && all(p < _PsxCarMax[i].xyz)) return i;
    return -1;
}

float3 PsxLight(float3 p, float3 n)
{
    int car = PsxCar(p + n * 0.09);
    float3 c;
    if (car >= 0)
    {
        // Cheap corner darkening so interiors read as rooms rather than flat boxes.
        float3 d = min(p - _PsxCarMin[car].xyz, _PsxCarMax[car].xyz - p);
        float3 q = saturate(d / float3(0.5, 0.6, 0.6));
        float ao = lerp(0.5, 1, saturate(q.x * q.y + q.y * q.z + q.x * q.z - q.x * q.y * q.z));
        c = _PsxCarAmbient[car].rgb * (0.8 + 0.35 * n.y) * ao;
    }
    else
    {
        c = lerp(_PsxGroundAmbient.rgb, _PsxSkyAmbient.rgb, n.y * 0.5 + 0.5);
        c += _PsxSunColor.rgb * saturate(dot(n, _PsxSunDir));
    }
    int count = (int)_PsxLightCount;
    for (int i = 0; i < count; i++)
    {
        int owner = (int)round(_PsxLightCol[i].w);
        if (owner != car) continue; // lamps stay inside their own carriage
        float3 to = _PsxLightPos[i].xyz - p; float dist = length(to);
        float a = saturate(1 - dist / _PsxLightPos[i].w);
        c += _PsxLightCol[i].rgb * (a * a) * (0.25 + 0.75 * saturate(dot(n, to / max(dist, 0.01))));
    }
    return c;
}

float3 PsxFog(float3 c, float3 p)
{
    float d = distance(p, _WorldSpaceCameraPos);
    float f = saturate((d - _PsxFogParams.x) / max(1, _PsxFogParams.y - _PsxFogParams.x));
    // Haze belongs outdoors: seen from inside, the rooms of the train stay clear all the way down.
    if (_PsxIndoor > 0 && abs(p.x) < 1.95 && p.y > 1 && p.y < 4.3 && p.z > _PsxCarMin[2].z - 0.2 && p.z < _PsxCarMax[0].z + 0.2) f *= 1 - _PsxIndoor;
    return lerp(c, _PsxFogColor.rgb, f * (2 - f));
}
#endif
