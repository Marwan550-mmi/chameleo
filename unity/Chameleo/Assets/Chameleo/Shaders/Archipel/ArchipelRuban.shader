// Ruban de vent : filets dorés qui courent du départ à l'arrivée. uv.x = 0 au départ, 1 à l'arrivée ; _Deroule : part visible.
Shader "Chameleo/Archipel/Ruban"
{
    Properties
    {
        _Color ("Couleur", Color) = (1, 0.86, 0.5, 1)
        _Deroule ("Déroulé", Range(0, 1)) = 1
        _Speed ("Vitesse", Float) = 1.1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ArchipelCommun.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Deroule, _Speed;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                ws.y += sin(_Time.y * 2.4 - v.uv.x * 14) * 0.12 * (v.uv.y - 0.5) * 2;
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float x = i.uv.x, y = i.uv.y;
                float t = _Time.y * _Speed;
                float lane = y * 5;
                float a = ArcNoise(float2(x * 9 - t * 4, floor(lane) * 7.3));
                float line1 = smoothstep(0.5, 0.15, abs(frac(lane) - 0.5)) * smoothstep(0.35, 0.7, a);
                half edge = smoothstep(0, 0.18, y) * smoothstep(1, 0.82, y);
                half body = 0.34 + 0.16 * sin(x * 30 - t * 9);
                half head = smoothstep(_Deroule, _Deroule - 0.06, x) * smoothstep(0, 0.03, x + 0.01);
                half tip = smoothstep(0.1, 0, abs(x - _Deroule)) * step(_Deroule, 0.995);
                half alpha = saturate((body + line1 * 0.75) * edge * head + tip * edge * 0.6);
                half3 col = lerp(_Color.rgb, half3(1, 1, 0.94), saturate(line1 * 0.7 + tip));
                return half4(col * 1.25, alpha * _Color.a);
            }
            ENDHLSL
        }
    }
}
