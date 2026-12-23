// Commun aux shaders de la map 4 « La canopée vivante » : bruit et vent.
#ifndef CANOPEE_COMMUN
#define CANOPEE_COMMUN

float CanopeeHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float CanopeeNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(CanopeeHash(i), CanopeeHash(i + float2(1, 0)), f.x), lerp(CanopeeHash(i + float2(0, 1)), CanopeeHash(i + float2(1, 1)), f.x), f.y);
}

// Balancement : une houle lente qui traverse la map, puis un frisson de feuille. `weight` vient de l'alpha du sommet.
float3 CanopeeWind(float3 ws, float weight, float strength)
{
    float t = _Time.y;
    float gust = 0.55 + 0.45 * sin(t * 0.55 + ws.x * 0.07 + ws.z * 0.11);
    float sway = sin(t * 1.35 + ws.x * 0.35 + ws.z * 0.28) * 0.16 * gust;
    float flutter = sin(t * 4.1 + dot(ws, float3(2.1, 1.7, 2.6))) * 0.045 * gust;
    ws.x += (sway + flutter) * weight * strength;
    ws.z += (sway * 0.45 - flutter) * weight * strength;
    ws.y += flutter * 0.6 * weight * strength;
    return ws;
}
#endif
