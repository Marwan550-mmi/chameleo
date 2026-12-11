// Halo et ondes de la fusion, sur un simple quad (UV 0 → 1) : anneau aux couleurs de Chaméléo qui tournent, cœur brillant,
// rayons doux. Posé face à la caméra : halo de la boule d'énergie ; posé à plat : onde de couleurs qui s'étend sur le sol.
Shader "Chameleo/Arc-en-ciel/Halo"
{
    Properties
    {
        [HDR] _Tint ("Teinte", Color) = (1, 1, 1, 1)
        _Radius ("Rayon de l'anneau (0 → 0,5)", Range(0, 0.5)) = 0.32
        _Width ("Épaisseur de l'anneau", Range(0.002, 0.5)) = 0.06
        _Ring ("Anneau", Float) = 1
        _Core ("Cœur", Float) = 0
        _Rays ("Rayons", Float) = 0
        _RayCount ("Nombre de rayons", Float) = 8
        _Spin ("Rotation des couleurs", Float) = 0.15
        _Bands ("Tours de couleurs", Float) = 1
        _Intensity ("Intensité", Float) = 1.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Halo"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ArcEnCielCommun.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Radius, _Width, _Ring, _Core, _Rays, _RayCount, _Spin, _Bands, _Intensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float r = length(p);
                float a = atan2(p.y, p.x) * (0.5 / PI) + 0.5;
                float x = (r - _Radius) / _Width;
                float ring = exp(-x * x) * _Ring;
                float inside = saturate(1.0 - r * 2.0);
                float core = _Core * inside * inside * inside;
                float rays = _Rays * pow(abs(cos(a * PI * _RayCount + _Time.y * 0.7)), 12.0) * inside * inside;
                half3 c = ChameleoSpectrum(a * _Bands + _Time.y * _Spin);
                half3 col = c * (ring + rays) + lerp(c, half3(1, 1, 1), 0.65h) * core;
                return half4(col * _Intensity * _Tint.rgb * _Tint.a, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
