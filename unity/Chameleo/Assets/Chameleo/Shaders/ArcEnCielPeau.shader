// Peau du caméléon arc-en-ciel Cale-x (cinématique de victoire). URP, compatible WebGL 2 (aucune fonction avancée).
// - la peau affiche la texture du modèle (Calex_chameleon_basecolor) ; brillance et reflet métallique de la carte metal_rough
//   (convention glTF : vert = rugosité, bleu = métal) ;
// - naissance : _Reveal fait apparaître la silhouette depuis le cœur du corps (bord lumineux aux couleurs de la peau),
//   _Glow la remplit de lumière, qui s'efface ensuite pour révéler la peau.
Shader "Chameleo/Arc-en-ciel/Peau"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [NoScaleOffset] _MetalRoughMap ("Rugosité (G) et métal (B)", 2D) = "black" {}
        _Gloss ("Brillance maximale", Range(0, 1)) = 0.7
        _Metal ("Reflet métallique", Range(0, 1)) = 0.6
        _Vivid ("Couleurs vives (1 : inchangé)", Range(1, 2.5)) = 1
        _Reveal ("Apparition (0 → 1)", Range(0, 1)) = 1
        _RevealCenter ("Centre d'apparition (monde)", Vector) = (0, 0, 0, 0)
        _RevealRadius ("Rayon d'apparition (m)", Float) = 1
        _Glow ("Lumière pure (0 → 1)", Range(0, 1)) = 0
        _GlowIntensity ("Intensité de la lumière pure", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ArcEnCielCommun.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _RevealCenter;
            float _Gloss, _Metal, _Vivid;
            float _Reveal, _RevealRadius, _Glow, _GlowIntensity;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_MetalRoughMap);

        // > 0 : visible ; le bord (valeurs proches de 0) brille. Le cœur du corps apparaît d'abord, puis les extrémités.
        // (espace monde : fiable sur un maillage animé ; le caméléon bouge à peine pendant son apparition)
        float RevealEdge(float3 positionWS)
        {
            float d = length(positionWS - _RevealCenter.xyz) / max(_RevealRadius, 1e-4);
            float n = ChameleoNoise(positionWS / max(_RevealRadius, 1e-4) * 7.0);
            return _Reveal * 1.45 - (d + n * 0.3);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half3 Shade(Light light, half3 albedo, float3 N, float3 V, float gloss, half3 specTint)
            {
                float ndl = dot(N, light.direction);
                float wrap = saturate(ndl * 0.6 + 0.4);                 // lumière enveloppante : volumes doux, style du jeu
                float att = light.distanceAttenuation * light.shadowAttenuation;
                float3 H = normalize(light.direction + V);
                float spec = pow(saturate(dot(N, H)), lerp(8.0, 80.0, gloss)) * gloss * saturate(ndl * 4.0);
                return light.color * att * (albedo * wrap * wrap + specTint * spec);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float edge = RevealEdge(i.positionWS);
                clip(edge);

                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half2 mr = SAMPLE_TEXTURE2D(_MetalRoughMap, sampler_BaseMap, i.uv).gb;     // g : rugosité, b : métal
                float gloss = (1.0 - mr.x) * _Gloss;
                float metal = mr.y * _Metal;
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fres = pow(1.0 - saturate(dot(N, V)), 3.0);

                // les parties métalliques (bijou, bordures) reflètent leur propre couleur
                half3 albedo = tex * (1.0h - (half)metal * 0.4h);
                half3 specTint = lerp(half3(1, 1, 1), tex, (half)metal);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 color = Shade(mainLight, albedo, N, V, gloss, specTint);
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                uint count = GetAdditionalLightsCount();
                for (uint li = 0u; li < count; li++)
                    color += Shade(GetAdditionalLight(li, i.positionWS), albedo, N, V, gloss, specTint) * 0.5;
                #endif
                color += albedo * SampleSH(N) * 0.6h;
                color += specTint * SampleSH(reflect(-V, N)) * metal * 0.35;
                color += tex * fres * 0.15h;                             // léger contour : la silhouette se détache du décor

                // couleurs ravivées si l'éclairage de la scène pâlit la peau (1 : texture inchangée)
                half grey = dot(color, half3(0.299h, 0.587h, 0.114h));
                color = max(0.0h, lerp(half3(grey, grey, grey), color, (half)_Vivid));

                // naissance : bord d'apparition lumineux, puis lumière pure (aux couleurs de la peau) qui s'efface
                half3 bright = tex * 1.6h + half3(0.35h, 0.35h, 0.35h);
                float rim = 1.0 - saturate(edge / 0.12);
                color += bright * rim * 2.5 * step(_Reveal, 0.999);
                half3 light = (bright + half3(1, 1, 1) * 0.3h * (half)fres) * _GlowIntensity;
                color = lerp(color, light, _Glow);
                color = MixFog(color, i.fog);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings ShadowVert(Attributes v)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirection = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = positionCS;
                o.positionWS = positionWS;
                return o;
            }

            half4 ShadowFrag(Varyings i) : SV_Target
            {
                clip(RevealEdge(i.positionWS));
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings DepthVert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half DepthFrag(Varyings i) : SV_Target
            {
                clip(RevealEdge(i.positionWS));
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
