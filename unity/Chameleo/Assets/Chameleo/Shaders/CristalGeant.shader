Shader "Chameleo/Cristal Geant"
{
    // Grande formation de cristal : pied sombre fondu dans la roche, pointe claire, arêtes vives. Une seule géométrie, aucune lumière à calculer.
    Properties
    {
        _BaseColor ("Pointe", Color) = (0.5, 1, 0.92, 1)
        _Pied ("Pied", Color) = (0.01, 0.1, 0.16, 1)
        _Coeur ("Cœur", Color) = (0.05, 0.5, 0.55, 1)
        _Arete ("Arêtes", Range(0, 2)) = 0.7
        _Eclat ("Éclat", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Pied, _Coeur;
            float _Arete, _Eclat;
        CBUFFER_END
        struct Entree { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
        struct Sortie { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float3 world : TEXCOORD1; float3 uvf : TEXCOORD2; };
        Sortie vert(Entree i)
        {
            Sortie o;
            o.world = TransformObjectToWorld(i.position.xyz);
            o.position = TransformWorldToHClip(o.world);
            o.normal = TransformObjectToWorldNormal(i.normal);
            o.uvf = float3(i.uv, ComputeFogFactor(o.position.z));
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            half4 frag(Sortie i) : SV_Target
            {
                half3 n = normalize(i.normal), v = normalize(GetCameraPositionWS() - i.world);
                half h = saturate(i.uvf.y);                              // 0 au pied, 1 à la pointe ; x : bord de facette
                half3 c = h < 0.5 ? lerp(_Pied.rgb, _Coeur.rgb, smoothstep(0, 1, h * 2)) : lerp(_Coeur.rgb, _BaseColor.rgb, smoothstep(0, 1, h * 2 - 1));
                half facet = 0.34 + 0.62 * saturate(dot(n, normalize(half3(-0.6, 0.55, -0.45)))) + 0.2 * saturate(dot(n, normalize(half3(0.85, 0.2, -0.3))));
                half rim = pow(1 - saturate(dot(n, v)), 2.5);
                half edge = smoothstep(0.86, 1, abs(i.uvf.x * 2 - 1));
                half breath = 1 + 0.06 * sin(_Time.y * 0.8 + i.world.x * 0.7);
                c = c * (facet * _Eclat * breath) + _BaseColor.rgb * ((rim * 0.35 + edge * 0.3) * _Arete * smoothstep(0.1, 0.7, h));
                return half4(MixFog(c, i.uvf.z), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Sortie i) : SV_Target { return i.position.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Sortie i) : SV_Target { return half4(normalize(i.normal), 0); }
            ENDHLSL
        }
    }
}
