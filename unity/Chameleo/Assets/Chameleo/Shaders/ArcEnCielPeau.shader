// Peau du caméléon arc-en-ciel (cinématique de victoire). URP, compatible WebGL 2 (aucune fonction avancée).
// - dégradé qui suit le corps : couleurs des sommets préparées dans Blender (R : tête → queue, G : cape, B : ventre) ;
// - la texture d'origine garde ses détails (luminance) et ses yeux (alpha = peau à teinter, 0 sur les yeux) ;
// - aspect néon : une seule rampe de couleurs continue (orange → vert → bleu → violet), émise par le caméléon, contour
//   lumineux au-delà de 1 (halo par le bloom) ; écailles en relief, paillettes discrètes, lumière qui parcourt le corps ;
// - naissance : _Reveal fait apparaître la silhouette depuis le cœur du corps (bord lumineux aux couleurs du dégradé),
//   _Glow la remplit de lumière pure, qui s'efface ensuite pour révéler la peau ; _Wave : onde de couleurs tête → queue.
Shader "Chameleo/Arc-en-ciel/Peau"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture (alpha : peau à teinter)", 2D) = "white" {}
        [Normal] _BumpMap ("Écailles (normales)", 2D) = "bump" {}
        _BumpScale ("Relief des écailles", Range(0, 2)) = 0.8
        _Detail ("Détails de la texture d'origine", Range(0, 1)) = 0.6
        _Belly ("Ventre plus clair", Range(0, 1)) = 0.3
        _Gloss ("Brillance", Range(0, 1)) = 0.55
        _Iridescence ("Irisation", Range(0, 1)) = 0.6
        _Sparkle ("Paillettes des écailles", Range(0, 1)) = 0.5
        _SparkleScale ("Densité des paillettes (cellules par UV)", Float) = 220
        _FlowSpeed ("Vitesse de la lumière", Float) = 0.25
        _FlowStrength ("Lumière qui parcourt le corps", Range(0, 2)) = 0.45
        _HueShift ("Décalage de teinte", Float) = 0
        _SelfLight ("Éclat propre (néon)", Range(0, 1)) = 0.5
        _Neon ("Contour néon", Range(0, 4)) = 1.8
        _Vivid ("Couleurs vives (1 : inchangé)", Range(1, 2.5)) = 1
        _Reveal ("Apparition (0 → 1)", Range(0, 1)) = 1
        _RevealCenter ("Centre d'apparition (monde)", Vector) = (0, 0, 0, 0)
        _RevealRadius ("Rayon d'apparition (m)", Float) = 1
        _Glow ("Lumière pure (0 → 1)", Range(0, 1)) = 0
        _GlowIntensity ("Intensité de la lumière pure", Float) = 1
        _Wave ("Onde de couleurs (0 → 1)", Range(0, 1)) = 0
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
            float _BumpScale, _Detail, _Belly, _Gloss, _Iridescence, _Sparkle, _SparkleScale;
            float _FlowSpeed, _FlowStrength, _HueShift, _SelfLight, _Neon, _Vivid;
            float _Reveal, _RevealRadius, _Glow, _GlowIntensity, _Wave;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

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
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float4 body : TEXCOORD4;        // r : tête → queue, g : cape, b : ventre
                float fog : TEXCOORD5;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.body = v.color;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half3 Shade(Light light, half3 albedo, float3 N, float3 V, float gloss, half3 specTint)
            {
                float ndl = dot(N, light.direction);
                float wrap = saturate(ndl * 0.6 + 0.4);                 // lumière enveloppante : volumes doux, style du jeu
                float att = light.distanceAttenuation * light.shadowAttenuation;
                float3 H = normalize(light.direction + V);
                float spec = pow(saturate(dot(N, H)), lerp(12.0, 90.0, gloss)) * gloss * saturate(ndl * 4.0);
                return light.color * att * (albedo * wrap * wrap + specTint * spec);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float edge = RevealEdge(i.positionWS);
                clip(edge);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                float3 N = normalize(TransformTangentToWorld(nTS, float3x3(i.tangentWS.xyz, bitangent, i.normalWS)));
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndv = saturate(dot(N, V));
                float fres = pow(1.0 - ndv, 3.0);

                float t = i.body.r, cape = i.body.g, belly = i.body.b;
                // néon : une seule rampe de couleurs continue sur tout le corps, cape comprise (orange → vert → bleu → violet),
                // qui glisse légèrement avec l'angle de vue ; la lumière vient surtout du caméléon lui-même
                float tt = saturate(t + (fres * 0.1 - 0.03) * _Iridescence + _HueShift);
                half3 neon = ChameleoFamily(tt);
                float hue = tt * (5.0 / 7.0);
                float rnd = ChameleoHash31(float3(floor(i.uv * _SparkleScale), 1.0));

                // la texture d'origine ne garde que ses volumes (luminance, faiblement) et ses yeux (alpha 0)
                half lum = dot(tex.rgb, half3(0.299h, 0.587h, 0.114h));
                half3 tinted = neon * lerp(1.0h, 0.7h + 0.45h * saturate(lum * 1.3h), (half)_Detail);
                tinted = lerp(tinted, lerp(tinted, half3(1.0h, 0.97h, 0.92h), 0.4h), saturate(belly) * _Belly);
                half3 albedo = lerp(tex.rgb, tinted, tex.a);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 specTint = lerp(half3(1, 1, 1), neon, 0.6h);
                half3 color = Shade(mainLight, albedo, N, V, _Gloss, specTint) * 0.6h;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                uint count = GetAdditionalLightsCount();
                for (uint li = 0u; li < count; li++)
                    color += Shade(GetAdditionalLight(li, i.positionWS), albedo, N, V, _Gloss, specTint) * 0.4;
                #endif
                color += albedo * SampleSH(N) * 0.5h;
                // cœur du néon : la couleur émise par le caméléon, saturée, quel que soit l'éclairage de la scène
                color += neon * _SelfLight * tex.a;
                // limite douce qui garde la teinte (l'étalonnage de la forêt dore les hautes lumières) : le corps reste coloré
                half peak = max(color.r, max(color.g, color.b));
                color *= peak > 0.75h ? (0.75h + (peak - 0.75h) * 0.25h) / peak : 1.0h;

                // contour de néon : lumière au-delà de 1 sur les bords (le bloom en fait un halo) ; couleur saturée (canaux au
                // carré) pour que le halo garde la teinte au lieu de blanchir
                half3 deep = neon * neon;
                color += deep * pow(1.0 - ndv, 2.2) * _Neon * tex.a;
                // paillettes discrètes
                float3 R = reflect(-V, N);
                float glint = pow(saturate(dot(R, mainLight.direction)), 24.0) * step(0.9, rnd) * (0.6 + 0.4 * sin(_Time.y * 3.0 + rnd * 40.0));
                color += lerp(half3(1, 1, 1), neon, 0.5h) * glint * _Sparkle * tex.a;
                // lumière qui parcourt le corps, de la tête vers la queue
                float band = frac(t * 1.3 - _Time.y * _FlowSpeed);
                color += deep * smoothstep(0.12, 0.0, abs(band - 0.5) - 0.02) * _FlowStrength * tex.a;
                // onde de couleurs (victoire) : un anneau lumineux qui descend de la tête au bout de la queue
                color += lerp(deep, half3(1, 1, 1), 0.2h) * smoothstep(0.14, 0.0, abs(t - (_Wave * 1.3 - 0.15))) * step(0.001, _Wave) * 1.8;
                // second plafond, sur le néon : un canal saturé (le rouge de la tête) ne laisse plus monter les autres vers le jaune
                peak = max(color.r, max(color.g, color.b));
                color *= peak > 0.8h ? (0.8h + (peak - 0.8h) * 0.2h) / peak : 1.0h;

                // l'éclairage chaud et les reflets pâlissaient le corps : la teinte du dégradé est ravivée (pas les yeux)
                half grey = dot(color, half3(0.299h, 0.587h, 0.114h));
                color = max(0.0h, lerp(half3(grey, grey, grey), color, lerp(1.0h, (half)_Vivid, tex.a)));

                // naissance : bord d'apparition aux couleurs du dégradé, lumière pure qui s'efface
                float rim = 1.0 - saturate(edge / 0.12);
                color += ChameleoSpectrum(hue + _Time.y * 0.5) * rim * 3.0 * step(_Reveal, 0.999);
                // silhouette de lumière dessinée par les quatre couleurs de la famille (tête orange → queue violette)
                half3 light = (deep * 1.2h + neon * 0.3h + half3(1, 1, 1) * 0.25h * (half)fres) * _GlowIntensity;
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
