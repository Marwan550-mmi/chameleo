// Décor vivant de la map 4 : couleurs, ombres de contact et mousse peintes par sommet (Blender, niveau_04_vivante), texture et relief
// facultatifs, vent, lumière qui traverse les feuilles. Un seul shader pour l'écorce, le sol, la roche, les feuillages et les lueurs.
Shader "Chameleo/Canopee/Vegetal"
{
    Properties
    {
        _BaseColor ("Teinte", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BaseMap ("Texture", 2D) = "white" {}
        [NoScaleOffset] _BumpMap ("Relief", 2D) = "bump" {}
        _BumpScale ("Force du relief", Range(0, 2)) = 0
        _TexStrength ("Présence de la texture", Range(0, 1)) = 1
        _Wind ("Vent", Range(0, 2)) = 1
        _Translucency ("Lumière à travers les feuilles", Range(0, 1)) = 0
        _Glow ("Lueur propre (× couleur du sommet)", Range(0, 4)) = 0
        [HDR] _EmissionColor ("Lueur ajoutée", Color) = (0, 0, 0, 1)
        _Gloss ("Brillance", Range(0, 1)) = 0
        _Rim ("Liseré de lumière", Range(0, 1)) = 0.15
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Faces cachées", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "CanopeeCommun.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _EmissionColor;
            float _BumpScale, _TexStrength, _Wind, _Translucency, _Glow, _Gloss, _Rim, _Cull;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_local_fragment _ _ESTOMPE

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float3 uvFog : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = CanopeeWind(TransformObjectToWorld(v.positionOS.xyz), v.color.a, _Wind);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.uvFog = float3(v.uv, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                #if defined(_ESTOMPE)
                    // décor devant l'équipe : trame fine selon l'opacité de la teinte (OcclusionFader), les couleurs restent justes
                    clip(_BaseColor.a - frac(52.9829189 * frac(dot(floor(i.positionCS.xy), float2(0.06711056, 0.00583715)))) - 0.001);
                #endif
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvFog.xy).rgb;
                half3 albedo = i.color.rgb * _BaseColor.rgb * lerp(half3(1, 1, 1), tex, _TexStrength);
                float3 n = normalize(i.normalWS);
                if (_BumpScale > 0.001)
                {
                    // repère tangent reconstruit à l'écran : pas de tangentes à exporter
                    half3 b = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uvFog.xy), _BumpScale);
                    float3 dpx = ddx(i.positionWS), dpy = ddy(i.positionWS);
                    float2 dux = ddx(i.uvFog.xy), duy = ddy(i.uvFog.xy);
                    float3 pyn = cross(dpy, n), pxn = cross(n, dpx);
                    float3 t = pyn * dux.x + pxn * duy.x, bt = pyn * dux.y + pxn * duy.y;
                    float inv = rsqrt(max(max(dot(t, t), dot(bt, bt)), 1e-12));
                    n = normalize(t * inv * b.x + bt * inv * b.y + n * b.z);
                }
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                if (_Translucency <= 0.001 && !front) n = -n;             // feuillages : normales de volume, valables des deux côtés
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shadow = sun.shadowAttenuation;
                half wrap = saturate(dot(n, sun.direction) * 0.72 + 0.28);
                half3 light = sun.color * wrap * shadow;
                light += sun.color * _Translucency * pow(saturate(dot(v, -normalize(sun.direction + n * 0.35))), 3.0) * (0.35 + 0.65 * shadow);
                light += SampleSH(n);
                half spec = pow(saturate(dot(n, normalize(sun.direction + v))), 48.0) * _Gloss * shadow;
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, i.positionWS);
                        light += l.color * l.distanceAttenuation * saturate(dot(n, l.direction) * 0.7 + 0.3);
                    LIGHT_LOOP_END
                #endif
                half rim = pow(1.0 - saturate(dot(n, v)), 3.0) * _Rim * (0.3 + 0.7 * shadow);
                half3 col = albedo * light + sun.color * (spec + rim * albedo * 1.6);
                col += i.color.rgb * _Glow * (0.88 + 0.12 * sin(_Time.y * 1.6 + i.positionWS.x * 0.9 + i.positionWS.z * 0.7)) + _EmissionColor.rgb;
                return half4(MixFog(col, i.uvFog.z), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 ws = CanopeeWind(TransformObjectToWorld(v.positionOS.xyz), v.color.a, _Wind);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, TransformObjectToWorldNormal(v.normalOS), _LightDirection)));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(Attributes v) : SV_POSITION { return TransformWorldToHClip(CanopeeWind(TransformObjectToWorld(v.positionOS.xyz), v.color.a, _Wind)); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct V2 { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V2 Vert(Attributes v)
            {
                V2 o;
                o.positionCS = TransformWorldToHClip(CanopeeWind(TransformObjectToWorld(v.positionOS.xyz), v.color.a, _Wind));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 Frag(V2 i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
