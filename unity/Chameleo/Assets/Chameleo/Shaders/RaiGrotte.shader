Shader "Chameleo/Rai Grotte"
{
    // Rai de lumière : cône ouvert, bords fondus, qui s'éteint aux deux bouts. S'ajoute à l'image sans rien voiler.
    Properties
    {
        _BaseColor ("Couleur", Color) = (0.6, 0.8, 1, 1)
        _Force ("Force", Range(0, 2)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Force;
            CBUFFER_END
            struct Entree { float4 position : POSITION; float3 normal : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float3 axe : TEXCOORD1; };
            struct Sortie { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float3 world : TEXCOORD1; float3 uvf : TEXCOORD2; half4 color : COLOR; float3 axe : TEXCOORD3; };
            Sortie vert(Entree i)
            {
                Sortie o;
                o.world = TransformObjectToWorld(i.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.uvf = float3(i.uv, ComputeFogFactor(o.position.z));
                o.color = i.color;
                o.axe = TransformObjectToWorldDir(i.axe);
                return o;
            }
            half4 frag(Sortie i) : SV_Target
            {
                half3 v = GetCameraPositionWS() - i.world;
                half near = saturate((length(v) - 3) / 5);                // jamais un voile collé à la caméra
                half3 axe = normalize(i.axe);
                v -= axe * dot(v, axe);                                   // regard ramené en travers du rai : bords fondus sous tous les angles
                half soft = saturate(dot(normalize(i.normal), normalize(v)));
                half y = i.uvf.y;
                half ends = smoothstep(0, 0.35, y) * (1 - smoothstep(0.55, 1, y));
                half streak = 0.8 + 0.2 * sin(i.uvf.x * 31.4 + _Time.y * 0.25) * sin(i.uvf.x * 69.1 - _Time.y * 0.17);
                half fog = 1;
            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                fog = ComputeFogIntensity(i.uvf.z);
            #endif
                return half4(i.color.rgb * (_Force * soft * soft * ends * streak * near * fog), 1);
            }
            ENDHLSL
        }
    }
}
