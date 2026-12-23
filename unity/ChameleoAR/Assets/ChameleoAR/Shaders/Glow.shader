// Pouvoirs, langues, anneaux : couleur non éclairée, bord lumineux facultatif (_Rim), sans écriture de profondeur.
Shader "ChameleoAR/Glow"
{
    Properties { [HDR] _BaseColor("Couleur", Color) = (1,1,1,1) _Rim("Bord", Range(0,1)) = 0 _ZTest("ZTest", Float) = 4 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off ZTest [_ZTest]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _BaseColor; half _Rim; float _ZTest; CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; half4 c : COLOR; };
            V vert(A i) { V o; float3 w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(w); o.n = TransformObjectToWorldNormal(i.n); o.v = GetWorldSpaceViewDir(w); o.c = i.c; return o; }
            half4 frag(V i) : SV_Target
            {
                half4 c = _BaseColor * i.c;
                half rim = pow(1 - saturate(abs(dot(normalize(i.n), normalize(i.v)))), 2);
                c.a *= lerp(1, 0.12 + 0.88 * rim, _Rim);
                return c;
            }
            ENDHLSL
        }
    }
}
