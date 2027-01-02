// Nuages à facettes : la mer (houle lente), les moutonnements et l'orage (violet, éclairé du dedans par les éclairs).
Shader "Chameleo/Archipel/Nuage"
{
    Properties
    {
        _BaseColor ("Teinte", Color) = (1, 1, 1, 1)
        _EmissionColor ("Lueur ajoutée (jeu)", Color) = (0, 0, 0, 0)
        _Soft ("Douceur de la lumière", Range(0, 1)) = 0.6
        _Swell ("Houle (m)", Range(0, 3)) = 0.9
        _Flash ("Éclairs", Range(0, 4)) = 0
        _Edge ("Liseré de soleil", Range(0, 2)) = 0.5
        _Haze ("Part de brume", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ArchipelCommun.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _EmissionColor;
                float _Soft, _Swell, _Flash, _Edge, _Haze;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half4 color : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float t = _Time.y;
                ws.y += (sin(t * 0.35 + ws.x * 0.06 + ws.z * 0.045) + 0.6 * sin(t * 0.55 - ws.x * 0.11 + ws.z * 0.08)) * _Swell * v.color.a;
                ws.x += sin(t * 0.22 + ws.z * 0.05) * _Swell * v.color.a * 0.8;
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half wrap = saturate((dot(n, sun.direction) + _Soft) / (1 + _Soft));
                half shade = lerp(0.72, 1, sun.shadowAttenuation);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half against = pow(saturate(dot(-v, sun.direction) * 0.5 + 0.5), 3);
                half rim = pow(1 - saturate(dot(n, v)), 2.5);
                half3 col = i.color.rgb * _BaseColor.rgb * (SampleSH(n) * 1.05 + sun.color * wrap * shade * 0.8);
                col += sun.color * rim * (0.25 + against) * _Edge * saturate(0.5 + n.y);
                // traînée d'or : la mer de nuages s'allume dans l'axe du soleil couchant
                half toward = saturate(dot(normalize(-v.xz), normalize(_ArchipelSoleil.xz + float2(0, 1e-4))));
                float2 sea = i.positionWS.xz;
                half ripple = ArcNoise(sea * float2(0.05, 0.15) + _Time.y * 0.05) * 0.6 + ArcNoise(sea * float2(0.14, 0.40) - _Time.y * 0.04) * 0.4;
                col += sun.color * (pow(toward, 9) * 0.34 + pow(toward, 60) * 0.5) * saturate(n.y * 1.3 - 0.2) * (0.16 + 1.1 * smoothstep(0.34, 0.74, ripple));
                half peak = max(col.r, max(col.g, col.b));
                col /= 1 + max(0, peak - 0.82) * 0.75;                              // jamais brûlé : on garde le relief des nuages face au soleil
                half flash = ArcEclair(i.positionWS, 34) * _Flash;
                flash = flash / (1 + flash * 0.9);                                   // vu de tout près, l'éclair teinte le nuage sans le brûler
                col += flash * lerp(half3(0.62, 0.46, 1.25), half3(0.78, 0.66, 1.15), saturate(flash));
                col += _EmissionColor.rgb;
                half tempest = saturate(_Flash - 1);                                 // matière de l'orage seulement
                if (tempest > 0)
                {
                    // lueurs à l'intérieur : de temps en temps, une poche de nuage s'illumine toute seule
                    float2 pocket = i.positionWS.xy / float2(40, 30) + float2(0, 7);
                    float beat = floor(_Time.y * 0.55);
                    float luck = ArcHash(floor(pocket) + beat * 3.7);
                    float since = frac(_Time.y * 0.55);
                    half glow = step(0.80, luck) * smoothstep(0.0, 0.08, since) * exp(-since * 4.5);
                    half inside = saturate(1 - length(frac(pocket) - 0.5) * 2.1);
                    col += half3(0.72, 0.56, 1.35) * glow * inside * inside * 1.5 * (1 - 0.75 * _ArchipelCalme);
                    col = lerp(col, lerp(col, ArcHorizon(-v), 0.55) * 1.08, _ArchipelCalme * 0.5);      // île après île, il s'éclaircit
                    col = lerp(col, ArcHorizon(-v) * 0.96, smoothstep(-9.0, -24.0, i.positionWS.y) * 0.9);      // ses pieds se perdent dans la brume
                }
                half foot = smoothstep(4.0, -24.0, i.positionWS.y);                 // le bas se perd toujours dans la brume
                half3 seen = lerp(col, ArcLointain(col, i.positionWS), lerp(_Haze, 1, foot));
                // houle de la mer de nuages : creux mauves, crêtes dorées, qui glissent doucement jusqu'à l'horizon
                half deep = smoothstep(-15.0, -22.0, i.positionWS.y);
                float2 drift = float2(_Time.y * 0.012, _Time.y * 0.006);
                half wave = ArcNoise(sea * float2(0.018, 0.034) + drift) * 0.5 + ArcNoise(sea * float2(0.05, 0.085) - drift * 2) * 0.32 + ArcNoise(sea * 0.19 + drift * 3) * 0.18;
                half crest = smoothstep(0.34, 0.66, wave);
                seen *= lerp(half3(1, 1, 1), lerp(half3(0.66, 0.56, 0.86), half3(1.10, 1.06, 1.0), crest), deep * 0.8);
                return half4(seen, 1);
            }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
