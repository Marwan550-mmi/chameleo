// Lumière additive de la fusion : enveloppe lumineuse des quatre caméléons (contour + remplissage de leur couleur), boule
// d'énergie au centre (cœur brillant), colonne de lumière. Aucune texture ; _Spectrum fait défiler les couleurs de Chaméléo.
Shader "Chameleo/Arc-en-ciel/Lueur"
{
    Properties
    {
        [HDR] _Color ("Couleur", Color) = (1, 1, 1, 1)
        _Fill ("Remplissage", Float) = 0.2
        _Rim ("Contour", Float) = 1
        _RimPower ("Finesse du contour", Float) = 2.5
        _Core ("Cœur", Float) = 0
        _CorePower ("Netteté du cœur", Float) = 2
        _Spectrum ("Couleurs de l'arc-en-ciel (0 → 1)", Range(0, 1)) = 0
        _SpectrumSpeed ("Défilement des couleurs", Float) = 0.4
        _Fade ("Atténuation verticale (colonne)", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Faces cachées (colonne vue de l'intérieur : Front)", Float) = 2
        _Around ("Couleurs tout autour d'un axe vertical (facettes)", Range(0, 1)) = 0
        _AroundCenter ("Axe des couleurs (monde)", Vector) = (0, 0, 0, 0)
        _Deep ("Couleurs saturées (gardent leur teinte en s'ajoutant)", Range(0, 1)) = 0
        _Cover ("Couvrance (remplace la couleur de l'objet, avec _DstBlend = OneMinusSrcAlpha)", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Mélange (One : lumière ajoutée)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Lueur"
            Tags { "LightMode" = "UniversalForward" }
            Blend One [_DstBlend]
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ArcEnCielCommun.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Fill, _Rim, _RimPower, _Core, _CorePower, _Spectrum, _SpectrumSpeed, _Fade, _Around, _Deep, _Cover;
                float4 _AroundCenter;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndv = saturate(abs(dot(N, V)));
                float rim = pow(1.0 - ndv, _RimPower);
                float core = pow(ndv, _CorePower);
                float2 d = i.positionWS.xz - _AroundCenter.xz;
                float phase = lerp(i.positionWS.y * 0.35, atan2(d.y, d.x) * 0.159155 + i.positionWS.y * 0.12, _Around);
                half3 spec = ChameleoSpectrum(phase + _Time.y * _SpectrumSpeed);
                spec = lerp(spec, spec * spec, (half)_Deep);
                half3 tint = lerp(_Color.rgb, spec * max(max(_Color.r, _Color.g), _Color.b), _Spectrum);
                float k = _Fill + _Rim * rim + _Core * core;
                k *= lerp(1.0, saturate(1.0 - abs(i.uv.y - 0.5) * 2.0), _Fade);
                return half4(tint * k * _Color.a, saturate(k) * _Cover);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
