// Ciel de la canopée : l'horizon prend la couleur de la brume du lieu, le zénith celle de l'ambiance ; nuages étirés et halo du soleil.
Shader "Chameleo/Canopee/Ciel"
{
    Properties
    {
        _Clouds ("Nuages", Range(0, 1)) = 0.55
        _Halo ("Halo du soleil", Range(0, 2)) = 0.8
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CanopeeCommun.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Clouds, _Halo;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings Vert(float4 p : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(p.xyz);
                o.dir = p.xyz;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 fog = unity_FogColor.rgb, zenith = unity_AmbientSky.rgb * half3(0.62, 0.78, 1);
                half3 col = lerp(fog, zenith, smoothstep(0.02, 0.75, d.y));
                float2 p = d.xz / max(d.y + 0.18, 0.08);
                float n = CanopeeNoise(p * float2(1.1, 2.2) + _Time.y * 0.012) * 0.65 + CanopeeNoise(p * float2(2.7, 5.1) - _Time.y * 0.018) * 0.35;
                half veil = smoothstep(0.48, 0.85, n) * smoothstep(0.02, 0.25, d.y) * _Clouds;
                half s = saturate(dot(d, _MainLightPosition.xyz));
                col = lerp(col, fog * 0.6 + _MainLightColor.rgb * 0.45, veil);
                col += _MainLightColor.rgb * (pow(s, 6) * 0.14 + pow(s, 90) * 0.5) * _Halo;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
