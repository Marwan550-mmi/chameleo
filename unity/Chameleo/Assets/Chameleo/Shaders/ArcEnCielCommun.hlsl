#ifndef CHAMELEO_ARC_EN_CIEL_COMMUN
#define CHAMELEO_ARC_EN_CIEL_COMMUN

// Dégradé cyclique de Chaméléo : orange (Caléo), or, vert (Caléon), turquoise, bleu (Caléa), violet (Caléane), magenta, puis
// retour à l'orange. h dans [0, 1[ ; le corps du caméléon arc-en-ciel va de 0 (tête, orange) à 5/7 (queue, violet).
half3 ChameleoSpectrum(float h)
{
    const half3 k0 = half3(1.00h, 0.42h, 0.08h);
    const half3 k1 = half3(1.00h, 0.74h, 0.12h);
    const half3 k2 = half3(0.30h, 0.80h, 0.22h);
    const half3 k3 = half3(0.08h, 0.72h, 0.66h);
    const half3 k4 = half3(0.16h, 0.45h, 1.00h);
    const half3 k5 = half3(0.55h, 0.30h, 1.00h);
    const half3 k6 = half3(0.88h, 0.26h, 0.78h);
    float x = frac(h) * 7.0;
    half3 c = k0;
    c = lerp(c, k1, smoothstep(0.0, 1.0, x));
    c = lerp(c, k2, smoothstep(1.0, 2.0, x));
    c = lerp(c, k3, smoothstep(2.0, 3.0, x));
    c = lerp(c, k4, smoothstep(3.0, 4.0, x));
    c = lerp(c, k5, smoothstep(4.0, 5.0, x));
    c = lerp(c, k6, smoothstep(5.0, 6.0, x));
    c = lerp(c, k0, smoothstep(6.0, 7.0, x));
    return c;
}

// Les quatre couleurs de la famille le long du corps, dans l'ordre de l'arc-en-ciel : tête orange (Caléo), buste vert (Caléon),
// bras et jambes bleus (Caléa), queue violette (Caléane). t : 0 tête → 1 bout de la queue (couleur de sommet R, poids des os).
half3 ChameleoFamily(float t)
{
    const half3 orange = half3(1.00h, 0.36h, 0.05h);   // plus rouge : l'étalonnage de la forêt dore les tons clairs
    const half3 green = half3(0.30h, 0.82h, 0.28h);
    const half3 blue = half3(0.20h, 0.50h, 1.00h);
    const half3 violet = half3(0.62h, 0.34h, 1.00h);
    half3 c = orange;
    // transitions larges : un dégradé continu, sans bandes
    c = lerp(c, green, smoothstep(0.06, 0.26, t));
    c = lerp(c, blue, smoothstep(0.32, 0.54, t));
    c = lerp(c, violet, smoothstep(0.58, 0.82, t));
    return c;
}

float ChameleoHash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float ChameleoNoise(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = ChameleoHash31(i), b = ChameleoHash31(i + float3(1, 0, 0));
    float c = ChameleoHash31(i + float3(0, 1, 0)), d = ChameleoHash31(i + float3(1, 1, 0));
    float e = ChameleoHash31(i + float3(0, 0, 1)), g = ChameleoHash31(i + float3(1, 0, 1));
    float h = ChameleoHash31(i + float3(0, 1, 1)), k = ChameleoHash31(i + float3(1, 1, 1));
    return lerp(lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y), lerp(lerp(e, g, f.x), lerp(h, k, f.x), f.y), f.z);
}

#endif
