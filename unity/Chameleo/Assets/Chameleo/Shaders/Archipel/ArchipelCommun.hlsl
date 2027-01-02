// Commun aux shaders de « L'archipel des vents » : bruit, vent, éclair de l'orage, brume qui monte de la mer de nuages.
#ifndef ARCHIPEL_COMMUN
#define ARCHIPEL_COMMUN

float4 _ArchipelZenith, _ArchipelEclair;
float _ArchipelAurore, _ArchipelCalme;                                   // calme : 0 à l'arrivée, 1 quand toutes les îles sont réveillées
float4 _ArchipelSoleil, _ArchipelPas[4];
float4 _ArchipelFeux[3];                                                // phares rallumés : position, force

float _ArchipelOrage;                                                   // distance (z) du front d'orage

/// Chaleur des phares : une nappe d'or vivante autour de chaque lampe allumée.
half3 ArcFeux(float3 p, half3 n)
{
    half3 sum = 0;
    for (int k = 0; k < 3; k++)
    {
        float3 d = _ArchipelFeux[k].xyz - p;
        half near = saturate(1 - dot(d, d) / 132.0);
        sum += near * near * _ArchipelFeux[k].w * saturate(0.35 + 0.65 * dot(n, normalize(d)));
    }
    return sum * half3(1.0, 0.58, 0.22);
}

float ArcHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float ArcNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(ArcHash(i), ArcHash(i + float2(1, 0)), f.x), lerp(ArcHash(i + float2(0, 1)), ArcHash(i + float2(1, 1)), f.x), f.y);
}

/// Lanternes de veille : braise quand l'orage est loin, pleine flamme quand il arrive ; l'une après l'autre, sans jamais clignoter.
float ArcVeille(float3 ws)
{
    float turn = 0.5 + 0.5 * sin(dot(ws.xz, float2(0.31, 0.47)));        // change d'une lanterne à l'autre, presque pas dans une même lanterne
    float near = saturate((130.0 - 12.0 * turn - (_ArchipelOrage - ws.z)) / 42.0);
    near = near * near * (3.0 - 2.0 * near);
    return lerp(0.5, 2.1 + 0.12 * sin(_Time.y * 1.3 + turn * 6.28), near);
}

// Le vent de l'archipel souffle vers +X : une rafale qui traverse, puis un claquement de toile.
float3 ArcVent(float3 ws, float weight, float strength)
{
    if (weight * strength > 0.01)                                     // herbes et fleurs se couchent autour des caméléons
        for (int k = 0; k < 4; k++)
        {
            float3 d = ws - _ArchipelPas[k].xyz;
            float near = saturate(1 - length(d.xz) / 1.15) * step(abs(d.y - 0.5), 1.1);
            ws.xz += d.xz / max(length(d.xz), 0.05) * near * 0.55 * weight;
            ws.y -= near * 0.34 * weight;
        }
    float t = _Time.y;
    float gust = 0.6 + 0.4 * sin(t * 0.8 - ws.x * 0.12 + ws.z * 0.05);
    float wave = sin(t * 3.1 - ws.x * 1.1 + ws.z * 0.6 + ws.y * 0.8);
    ws.x += (0.16 + 0.10 * wave) * gust * weight * strength;
    ws.z += 0.16 * sin(t * 3.7 - ws.x * 1.6 + ws.y * 1.3) * gust * weight * strength;
    ws.y += 0.09 * sin(t * 4.3 - ws.x * 1.9) * gust * weight * strength;
    return ws;
}

// Lueur d'un éclair sur ce point.
half ArcEclair(float3 ws, float reach)
{
    float3 d = ws - _ArchipelEclair.xyz;
    return _ArchipelEclair.w * exp(-dot(d, d) / (reach * reach));
}

/// Une grande pièce ne cache jamais les joueurs : elle s'efface en pointillé entre la caméra et chacun d'eux.
void ArcDecoupe(float3 ws, float2 pixel)
{
    float hide = 0;
    for (int k = 0; k < 4; k++)
    {
        if (_ArchipelPas[k].y < -500) continue;
        float3 a = _ArchipelPas[k].xyz + float3(0, 0.8, 0) - _WorldSpaceCameraPos, p = ws - _WorldSpaceCameraPos;
        float far = length(a), along = dot(p, a) / far;
        float off = length(p - a * (along / far));
        hide = max(hide, saturate((2.3 - off) / 0.9) * saturate(far - 0.8 - along));
    }
    clip(1 - hide * 0.94 - frac(52.9829189 * frac(dot(floor(pixel), float2(0.06711056, 0.00583715)))));
}

/// Ombre douce sous chaque caméléon : il se détache du sol même vu en gris.
half ArcAncrage(float3 ws, half up)
{
    half dark = 0;
    for (int k = 0; k < 4; k++)
    {
        float3 d = ws - _ArchipelPas[k].xyz;
        dark = max(dark, smoothstep(1.35, 0.25, length(d.xz)) * step(-0.6, d.y) * step(d.y, 0.25));
    }
    return 1 - 0.52 * dark * saturate(up * 2 - 1);
}

/// Couleur de l'horizon dans cette direction : or du côté du soleil, mauve à l'opposé. Le ciel, la mer de nuages et la brume la partagent.
half3 ArcHorizon(float3 dir)
{
    half west = saturate(0.5 - dir.x * 0.75 - dir.z * 0.15);
    half3 fog = unity_FogColor.rgb;
    return lerp(fog * half3(0.74, 0.66, 1.06), lerp(fog, _MainLightColor.rgb * 0.62, 0.45), west * west * (3 - 2 * west));
}

// Brume des lointains : rien sur l'île où l'on joue, tout sur l'horizon.
half3 ArcLointain(half3 col, float3 ws)
{
    float d = max(0, distance(ws, _WorldSpaceCameraPos) - 34.0) * unity_FogParams.x;
    return unity_FogParams.x > 0 ? lerp(ArcHorizon(normalize(ws - _WorldSpaceCameraPos)), col, saturate(exp2(-d * d))) : col;
}

// Le bas des rochers se fond dans la lumière de la mer de nuages.
half3 ArcBrume(half3 col, float3 ws)
{
    half k = smoothstep(-5.0, -27.0, ws.y) * 0.72;
    return lerp(col, ArcHorizon(normalize(ws - _WorldSpaceCameraPos)) * 0.92, k);
}
#endif
