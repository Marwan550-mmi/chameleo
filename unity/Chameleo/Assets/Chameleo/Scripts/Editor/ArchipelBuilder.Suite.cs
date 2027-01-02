using System.Linq;
using Chameleo.Archipel;
using Chameleo.Canopee;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>L'archipel des vents, seconde moitié : les phares, le grand vol et l'œil de l'orage.</summary>
    public static partial class ArchipelBuilder
    {
        static readonly Vector3 Eye = new Vector3(0f, 16f, 215f);

        static PuzzleZone Phares()
        {
            var z = Zone<Etape5Phares>("Phares", 5, new Vector3(0f, 7f, 124f), 137.4f, new Vector3(0f, 7f, 139.4f));
            z.cameraOffset = new Vector3(0f, 10.2f, -19f);                                   // plus bas et plus loin : les trois phares entiers dans l'image
            z.cameraMinZoom = 1f;
            z.ring = At("Cercle", z.transform, new Vector3(0f, 7f, 123f));
            z.waitSpot = At("Attente", z.transform, new Vector3(0f, 7f, 117.2f));
            z.lamps = Many("INT_Lampe_", 3, z.transform);
            foreach (var roof in Many("INT_Toit_", 3, z.transform)) roof.name += "_Pose";
            z.curtain = U("INT_Rideau", z.transform);
            z.bolt = Empty("Foudre", z.transform, z.ring.position).AddComponent<HiddenDanger>();
            var wall = Box("Rideau_Ferme", z.transform, new Vector3(0f, 9f, 136.2f), new Vector3(6f, 5f, 0.5f), null, gameplayLayer);
            Object.DestroyImmediate(wall.GetComponent<MeshRenderer>());
            z.barrier = wall.GetComponent<Collider>();
            z.gap = Gap(z.transform, new Vector3(0f, 7f, 136.4f), new Vector3(6f, 2f, 1f));
            return z;
        }

        static PuzzleZone Vol()
        {
            var z = Zone<Etape6Vol>("Vol", 6, new Vector3(0f, 20f, 168f), 400f, new Vector3(0f, 7f, 140.5f));
            z.exitLine = null;
            z.exitPoint = null;
            z.cameraFramesHeights = true;
            z.cameraMinZoom = 1.35f;
            z.cameraOffset = new Vector3(0f, 3.5f, -15.2f);                                     // à hauteur de vol : l'horizon, le soleil, les anneaux au loin
            z.kites = Many("INT_Cerf_", 4, z.transform);
            z.ringModel = U("INT_Anneau", z.transform);
            z.cloudModel = U("INT_Nuage", z.transform);
            z.stormModel = U("INT_Nuage_Orage", z.transform);
            z.dock = At("Ponton", z.transform, new Vector3(0f, 7f, 140.2f));
            z.landing = Spawns("Atterrissage", z.transform, Marks(7));
            AssetDatabase.DeleteAsset(GenDir + "/M_Archipel_Signe.mat");
            var m = new Material(MaterialLibrary.VertexColor(false)) { name = "M_Archipel_Signe" };
            AssetDatabase.CreateAsset(m, GenDir + "/M_Archipel_Signe.mat");
            z.signMaterial = m;
            return z;
        }


        static FinaleArchipel Oeil()
        {
            var z = Zone<FinaleArchipel>("Oeil", 7, Eye, 500f, Eye);
            z.staging = Level02.RainbowFinale.Staging.Canopy;
            z.exitLine = z.exitPoint = null;
            z.arena = At("Centre_Arene", z.transform, Eye);
            z.source = At("Source", z.transform, Eye);
            z.heart = U("INT_Coeur", z.transform);
            z.sourceRenderers = new Renderer[0];
            z.gatherRadius = 17f;
            z.socles = Enumerable.Range(0, 4).Select(i => At("Place_" + i, z.transform, Eye + new Vector3(-3.6f + 2.4f * i, 0f, -5f))).ToArray();
            z.sails = Many("INT_Voile_", 4, z.transform);
            z.mosaic = Many("INT_Mosaique_", 4, z.transform);
            z.handles = Enumerable.Range(1, 4).Select(i =>
            {
                var h = U("INT_Poignee_" + i, z.transform).gameObject.AddComponent<Poignee>();
                h.personal = true;
                h.owner = (CharacterId)(i - 1);
                h.color = Cue.Of(h.owner);
                h.glow = Glowing(h.transform);
                h.available = false;
                return h;
            }).ToArray();
            z.swirls = Enumerable.Range(1, 4).Select(i => Ribbon("Ruban_Oeil_" + i, z.transform)).ToArray();
            z.lastRainbow = Rainbow(z.transform);
            z.fusion = ArcEnCielBuilder.Build(z.transform, Eye);
            z.fusion.meetForward = 4.5f;
            z.fusion.creature.height = 4.6f;
            z.fusion.veils = new Renderer[0];
            return z;
        }

        static Transform Rainbow(Transform parent)
        {
            var go = new GameObject("Dernier_Arc_En_Ciel", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent);
            go.transform.position = Eye + new Vector3(0f, -5f, 34f);
            go.GetComponent<MeshFilter>().sharedMesh = SaveMesh(ProceduralMeshes.Rainbow(31f, 5f, 72), "Dernier_Arc");
            var r = go.GetComponent<MeshRenderer>();
            string path = GenDir + "/M_Archipel_Iris.mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(MaterialLibrary.VertexColor(false)) { name = "M_Archipel_Iris" };
            AssetDatabase.CreateAsset(m, path);
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }
    }
}
