// Décor de « L'archipel des vents » : couleur peinte par sommet, facettes franches, toiles et herbes au vent (alpha du sommet), lueurs.
Shader "Chameleo/Archipel/Decor"
{
    Properties
    {
        _BaseColor ("Teinte", Color) = (1, 1, 1, 1)
        _EmissionColor ("Lueur ajoutée (jeu)", Color) = (0, 0, 0, 0)
        _Glow ("Lueur propre", Range(0, 3)) = 0
        [Toggle] _Veille ("Lanternes de veille : la lueur suit l'orage (0 : lueur fixe d'avant)", Float) = 0
        _Wind ("Vent", Range(0, 2)) = 0
        _Through ("Lumière à travers la toile", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Faces cachées", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "ArchipelCommun.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _EmissionColor;
            float _Glow, _Wind, _Through, _Cull, _Veille;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        float3 Place(Attributes v) { return ArcVent(TransformObjectToWorld(v.positionOS.xyz), v.color.a, _Wind); }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma shader_feature_local_fragment _DECOUPE
            #pragma multi_compile_instancing
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half4 color : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = Place(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                // alpha 1 sur une matière qui luit : lanterne de veille (ailleurs l'alpha est le poids du vent)
                float glow = _Glow;
                if (_Glow * _Veille > 0.001) glow *= lerp(1, ArcVeille(o.positionWS), v.color.a);        // une seule matière est concernée : rien à calculer pour le reste
                o.color = half4(v.color.rgb, glow);
                return o;
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                #if defined(_DECOUPE)
                ArcDecoupe(i.positionWS, i.positionCS.xy);
                #endif
                half3 base = i.color.rgb * _BaseColor.rgb;
                half3 n = normalize(i.normalWS) * (front ? 1 : -1);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half facing = dot(n, sun.direction);
                half lit = saturate(facing) * sun.shadowAttenuation;
                half behind = saturate(-facing) * _Through * sun.shadowAttenuation;
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half rim = pow(1 - saturate(dot(n, v)), 3) * saturate(0.35 + 0.65 * n.y);
                half3 shade = lerp(half3(0.74, 0.66, 1.04), half3(1, 1, 1), saturate(lit + behind));         // l'ombre tire au violet
                half3 col = base * (SampleSH(n) * shade + sun.color * (lit + behind * 0.75)) + rim * unity_FogColor.rgb * 0.10;
                col *= ArcAncrage(i.positionWS, n.y);
                half flash = ArcEclair(i.positionWS, 75) * saturate(0.35 + 0.65 * n.z);
                col += base * flash * half3(0.85, 0.75, 1.3);
                col += base * ArcFeux(i.positionWS, n) * 1.7;
                // lueur du jeu : elle remplace la couleur (une fleur crème devient vraiment bleue), négative elle éteint
                half light = dot(i.color.rgb, half3(0.33, 0.33, 0.33));
                half call = saturate(max(_EmissionColor.r, max(_EmissionColor.g, _EmissionColor.b)));
                col += base * i.color.a * lerp(half3(1, 1, 1), half3(1, 0.82, 0.6), saturate(i.color.a - 0.45));      // plus elle brûle, plus elle tire à l'ambre
                col = lerp(col, max(0, _EmissionColor.rgb) * (0.45 + 0.75 * light), call * 0.88);
                col *= 1 + min(0, _EmissionColor.rgb);
                col = ArcBrume(col, i.positionWS);
                return half4(ArcLointain(col, i.positionWS), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float4 p = TransformWorldToHClip(ApplyShadowBias(Place(v), TransformObjectToWorldNormal(v.normalOS), _LightDirection));
                #if UNITY_REVERSED_Z
                p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
                #else
                p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return p;
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            float4 Vert(Attributes v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformWorldToHClip(Place(v)); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
