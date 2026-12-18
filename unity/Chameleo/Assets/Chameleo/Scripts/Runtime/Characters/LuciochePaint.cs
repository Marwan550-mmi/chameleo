using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Couleurs simples des lucioches (retour de l'équipe, 18/12/2026 : le modèle s'affichait blanc, sa texture intégrée au FBX
    /// n'étant pas reprise à l'import). Chaque partie reçoit un aplat tiré de la palette du modèle, choisi d'après l'os qui la porte :
    /// corps et tête prune, abdomen ambré qui luit (une luciole), ailes crème, pattes et antennes sombres. Le maillage découpé et les
    /// matériaux sont faits une seule fois puis partagés par toutes les lucioches. Matériaux Lit opaques : jamais de transparence.
    /// </summary>
    public static class LuciochePaint
    {
        enum Part { Body, Abdomen, Wings, Legs }

        static readonly Color BodyColor = new Color(0.40f, 0.25f, 0.56f);
        static readonly Color AbdomenColor = new Color(1f, 0.74f, 0.22f);
        static readonly Color WingColor = new Color(0.97f, 0.92f, 0.80f);
        static readonly Color LegColor = new Color(0.20f, 0.13f, 0.28f);
        const float AbdomenGlow = 0.55f;

        static readonly Dictionary<Mesh, Mesh> split = new Dictionary<Mesh, Mesh>();
        static Material[] materials;

        /// <summary>Colore le modèle instancié ; false s'il n'a pas pu être découpé (il garde alors ses matériaux).</summary>
        public static bool Apply(GameObject model)
        {
            if (!model) return false;
            bool painted = false;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = Split(r);
                if (!mesh) continue;
                r.sharedMesh = mesh;
                r.sharedMaterials = Materials();
                painted = true;
            }
            return painted;
        }

        static Part PartOf(string bone)
        {
            bone = bone.ToLowerInvariant();
            if (bone.Contains("wing")) return Part.Wings;
            if (bone.StartsWith("abd")) return Part.Abdomen;
            if (bone.Contains("leg") || bone.Contains("antenna")) return Part.Legs;
            return Part.Body;
        }

        /// <summary>Copie du maillage avec un sous-maillage par partie (selon l'os qui pèse le plus sur chaque sommet).</summary>
        static Mesh Split(SkinnedMeshRenderer r)
        {
            var source = r.sharedMesh;
            if (!source) return null;
            if (split.TryGetValue(source, out var cached) && cached) return cached;
            if (!source.isReadable)
            {
                Debug.LogWarning("Lucioche : maillage non lisible, couleurs simples impossibles (cocher Read/Write à l'import)");
                return null;
            }
            var bones = r.bones;
            var weights = source.boneWeights;
            if (bones == null || bones.Length == 0 || weights.Length != source.vertexCount) return null;
            var parts = new Part[weights.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                int b = weights[i].boneIndex0;
                parts[i] = b >= 0 && b < bones.Length && bones[b] ? PartOf(bones[b].name) : Part.Body;
            }
            var lists = new List<int>[4];
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<int>();
            for (int s = 0; s < source.subMeshCount; s++)
            {
                var tris = source.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Part a = parts[tris[t]], b = parts[tris[t + 1]], c = parts[tris[t + 2]];
                    Part p = b == c ? b : a;                                   // la partie de la majorité des trois sommets
                    lists[(int)p].Add(tris[t]); lists[(int)p].Add(tris[t + 1]); lists[(int)p].Add(tris[t + 2]);
                }
            }
            var mesh = Object.Instantiate(source);
            mesh.name = source.name + "_Couleurs";
            mesh.subMeshCount = lists.Length;
            for (int i = 0; i < lists.Length; i++) mesh.SetTriangles(lists[i], i, false);
            mesh.UploadMeshData(false);
            return split[source] = mesh;
        }

        static Material[] Materials()
        {
            if (materials != null && materials[0]) return materials;
            materials = new[]
            {
                Make("Corps", BodyColor, 0.3f),
                Make("Abdomen", AbdomenColor, 0.45f),
                Make("Ailes", WingColor, 0.25f),
                Make("Pattes", LegColor, 0.2f),
            };
            materials[(int)Part.Abdomen].EnableKeyword("_EMISSION");
            materials[(int)Part.Abdomen].SetColor("_EmissionColor", AbdomenColor * AbdomenGlow);
            return materials;
        }

        static Material Make(string name, Color c, float smoothness)
        {
            var m = new Material(MaterialLibrary.Lit(c, smoothness)) { name = "M_Lucioche_" + name };
            m.SetColor("_BaseColor", c);
            return m;
        }
    }
}
