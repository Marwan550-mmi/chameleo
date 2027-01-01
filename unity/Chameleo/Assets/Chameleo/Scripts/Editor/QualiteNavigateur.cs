using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Réglages de rendu du navigateur (31/12/2026). Le jeu en ligne utilisait le profil « Mobile » d'origine d'Unity : image à 80 %, aucun
    /// lissage, ombres dures en 1024. Le profil décrit maintenant l'image la plus belle ; <see cref="QualiteImage"/> la baisse pendant la
    /// partie si l'ordinateur peine.
    /// </summary>
    public static class QualiteNavigateur
    {
        const string Asset = "Assets/Settings/Mobile_RPAsset.asset", Renderer = "Assets/Settings/Mobile_Renderer.asset", Occlusion = "ScreenSpaceAmbientOcclusion";

        [MenuItem("Chaméléo/7. Belle image dans le navigateur")]
        public static void Regler()
        {
            var so = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Asset));
            so.FindProperty("m_RenderScale").floatValue = 1f;
            so.FindProperty("m_MSAA").intValue = 4;
            so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            so.FindProperty("m_SoftShadowsSupported").boolValue = true;
            so.FindProperty("m_SoftShadowQuality").intValue = 2;
            so.FindProperty("m_ShadowDepthBias").floatValue = 0.6f;
            so.FindProperty("m_ShadowNormalBias").floatValue = 0.7f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Renderer);
            var ssao = data.rendererFeatures.FirstOrDefault(f => f && f.name == Occlusion);
            if (!ssao)
            {
                var type = TypeCache.GetTypesDerivedFrom<ScriptableRendererFeature>().First(t => t.Name == Occlusion);
                ssao = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
                ssao.name = Occlusion;
                AssetDatabase.AddObjectToAsset(ssao, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long id);
                var list = new SerializedObject(data);
                var features = list.FindProperty("m_RendererFeatures");
                var map = list.FindProperty("m_RendererFeatureMap");
                features.InsertArrayElementAtIndex(features.arraySize);
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = ssao;
                map.InsertArrayElementAtIndex(map.arraySize);
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                list.ApplyModifiedPropertiesWithoutUndo();
            }
            var s = new SerializedObject(ssao).FindProperty("m_Settings");
            s.FindPropertyRelative("Downsample").boolValue = true;                       // moitié de taille : quatre fois moins cher
            s.FindPropertyRelative("Source").intValue = 0;                               // d'après la profondeur seule : pas de deuxième rendu du décor
            s.FindPropertyRelative("NormalSamples").intValue = 1;
            s.FindPropertyRelative("Intensity").floatValue = 1.1f;
            s.FindPropertyRelative("Radius").floatValue = 0.5f;
            s.FindPropertyRelative("Samples").intValue = 1;
            s.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log("NIVEAU03L_QUALITE " + string.Join(", ", data.rendererFeatures.Select(f => f ? f.name : "vide")));
        }
    }
}
