using System.Linq;
using Chameleo.Level03;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Couleurs des mécanismes de la map 3 (31 décembre 2026). Une règle, partout : à la couleur d'un caméléon = à lui seul ; doré = à tout le
    /// monde. Avant : dalles des orgues dorées et prises par n'importe qui sous des orgues de couleur, levier de Caléo bleu nuit, socles gris.
    /// </summary>
    public static partial class Niveau03LumiereBuilder
    {
        static readonly string[] ColourNames = { "Orange", "Bleu", "Vert", "Violet" };        // ordre de CharacterId
        /// <summary>Dalles des orgues de gauche à droite, chacune devant l'orgue de la même couleur.</summary>
        static readonly CharacterId[] ChordOrder = { CharacterId.Caleo, CharacterId.Caleon, CharacterId.Caleane, CharacterId.Calea };
        const float PressedGlow = 0.4f;                                                        // PressurePlate la double : au-delà, la couleur vire au blanc

        [MenuItem("Chaméléo/3 d. Map 3 : retoucher les couleurs (sans reconstruire)")]
        public static void RetouchColours()
        {
            genDir = GenDir;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Colours();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("NIVEAU03L_COULEURS_DONE");
        }

        static void Colours()
        {
            Physics.SyncTransforms();
            var gold = SlabMaterial("M_Dalle_Doree", Level01.PowerColors.Tongue);
            var goldRim = RimMaterial();
            var bridge = Object.FindFirstObjectByType<Palier1PontCristal>();
            foreach (var plate in new[] { bridge.nearPlate, bridge.farPlate }) Paint(plate, gold, goldRim, Level01.PowerColors.Tongue);

            var chord = Object.FindFirstObjectByType<ChordLock>();
            for (int i = 0; i < chord.plates.Length; i++)
            {
                var id = ChordOrder[i];
                chord.plates[i].requireSpecific = true;
                chord.plates[i].requiredCharacter = id;
                Paint(chord.plates[i], SlabMaterial("M_Dalle_" + ColourNames[(int)id], Level01.PowerColors.Of(id)), Crystal(id), Level01.PowerColors.Of(id));
                EditorUtility.SetDirty(chord.plates[i]);
            }

            var lever = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).First(r => r.name == "INT_Z4_LevierCristal");
            Amber(lever.transform);

            var final = Object.FindFirstObjectByType<FusionLumiere>();
            var slab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtDir}/{Prefix}_interactive.fbx").GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "INT_A_Dalle_Tenue");
            var pieces = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            final.socleSlabs = new Renderer[4];
            final.socleCrystals = new Renderer[4];
            for (int i = 0; i < 4; i++)
            {
                var id = (CharacterId)i;
                var stone = pieces.First(r => r && r.name == "INT_Z5_Socle_" + ColourNames[i]);
                var old = final.transform.Find("Dalle_Socle_" + ColourNames[i]);
                if (old) Object.DestroyImmediate(old.gameObject);
                var go = new GameObject("Dalle_Socle_" + ColourNames[i], typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(final.transform, true);
                go.transform.rotation = slab.transform.rotation;
                go.transform.localScale = slab.transform.lossyScale * SocleSlabScale;
                go.GetComponent<MeshFilter>().sharedMesh = slab.sharedMesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterials = new[] { SlabMaterial("M_Dalle_" + ColourNames[i], Level01.PowerColors.Of(id)), Crystal(id) };
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                float top = stone.bounds.max.y;
                go.transform.position = new Vector3(stone.bounds.center.x, top, stone.bounds.center.z);
                go.transform.position += Vector3.up * (top + SocleSlabLift - r.bounds.max.y);
                var crystal = pieces.First(p => p && p.name == "Z5_Cristal_Socle_" + ColourNames[i]);
                crystal.sharedMaterials = crystal.sharedMaterials.Select(_ => Crystal(id)).ToArray();
                var place = final.socles[i].position;                                       // celle de Caléane était 38 cm trop bas, dans la pierre
                final.socles[i].position = new Vector3(place.x, top, place.z);
                final.socleSlabs[i] = r;
                final.socleCrystals[i] = crystal;
                Debug.Log($"NIVEAU03L_COULEURS socle {ColourNames[i]} : dessus {top:0.00}, place {place.y:0.00}");
            }
            EditorUtility.SetDirty(final);
            AssetDatabase.SaveAssets();
        }

        const float SocleSlabScale = 0.8f, SocleSlabLift = 0.02f;

        static void Paint(PressurePlate plate, Material body, Material rim, Color colour)
        {
            plate.glow.sharedMaterials = new[] { body, rim };
            plate.activeColor = colour * PressedGlow;
            EditorUtility.SetDirty(plate);
        }

        static Material Crystal(CharacterId id) => AssetDatabase.LoadAssetAtPath<Material>($"{ArtDir}/Materials/M_Cristal_Orgue_{ColourNames[(int)id]}.mat");

        /// <summary>Pierre teintée : le milieu de la dalle, sous un liseré de cristal de la même couleur.</summary>
        static Material SlabMaterial(string name, Color colour)
        {
            var m = Stone(name, "M_Dalle_Mecanisme");
            m.SetColor("_BaseColor", Color.Lerp(new Color(0.3f, 0.31f, 0.38f), colour, 0.6f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", colour * 0.06f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material RimMaterial()
        {
            var m = Stone("M_Rune_Doree", "M_Rune_Mecanisme");
            m.SetColor("_BaseColor", Level01.PowerColors.Tongue);
            m.SetColor("_EmissionColor", Level01.PowerColors.Tongue * 0.3f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Stone(string name, string model)
        {
            string path = $"{ArtDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = new Material(AssetDatabase.LoadAssetAtPath<Material>($"{ArtDir}/Materials/{model}.mat")) { name = name };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
