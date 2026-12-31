// Flaques de la map 3. UV posées par Niveau03LumiereBuilder.Eau : u = 0 sur la rive, 1 vers le milieu.
// Eau sombre et profonde, fondue dans le sol mouillé ; de fines lignes de lumière dérivent lentement et le regard rasant y prend la lueur
// des cristaux. Le dessin suit la position dans le monde : deux flaques voisines ne sont jamais identiques.
Shader "Chameleo/FlaqueGrotte"
{
    Properties
    {
        _Shallow ("Eau près de la rive", Color) = (0.12, 0.27, 0.38, 1)
        _Deep ("Eau au milieu", Color) = (0.06, 0.17, 0.3, 1)
        _Light ("Lueur des cristaux", Color) = (0.5, 0.82, 0.95, 1)
        _Alpha ("Opacité", Range(0, 1)) = 0.92
        _Lines ("Force des reflets", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Flaque"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Light;
                float _Alpha, _Lines;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float u : TEXCOORD0; float3 positionWS : TEXCOORD1; float fog : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.u = v.uv.x;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float n1 = Noise(p * 2.1 + float2(_Time.y * 0.16, 0.0));
                float n2 = Noise(p * 2.5 + float2(4.7, -_Time.y * 0.21));
                half shore = smoothstep(0.0, 0.3, i.u + (n1 - 0.5) * 0.14);
                half middle = smoothstep(0.15, 1.0, i.u);
                half lines = (1.0 - smoothstep(0.0, 0.07, abs(n1 - n2))) * smoothstep(0.1, 0.55, i.u);
                half3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                half sheen = pow(1.0 - saturate(view.y), 2.0);
                half band = smoothstep(0.52, 0.8, Noise(p * float2(0.55, 1.3) + _Time.y * 0.05));   // grande lueur douce, comme un plafond qui se reflète

                half3 col = lerp(_Shallow.rgb, _Deep.rgb, middle);
                col += _Light.rgb * (lines * _Lines * 0.55 + band * 0.16 + sheen * 0.22);
                col = MixFog(col, i.fog);
                return half4(col, saturate(shore * _Alpha));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
