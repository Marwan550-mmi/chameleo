using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level01
{
    /// <summary>
    /// Levier impossible à manquer (map 1, décembre 2026 : « trop discrets, difficiles à repérer »). Le levier s'allume à sa couleur
    /// (doré : il s'actionne à la langue, par tout le monde ; orange : à la Force, par Caléo), un liseré lumineux l'entoure, une
    /// colonne de lumière monte au-dessus et quelques étincelles s'en échappent ; un cercle au sol marque d'où on l'actionne. Tout
    /// bat doucement de loin et s'intensifie quand un caméléon qui peut l'actionner est à portée ; tout s'éteint quand il a servi.
    /// Même habillage pour tous les leviers de la map.
    /// </summary>
    public class LeverBeacon : MonoBehaviour
    {
        const float TeamRange = 22f, SparkEvery = 1.3f, HaloScale = 1.16f, BeamHeight = 4f;

        public Lever lever;
        public PuzzleZone zone;
        public Color color = Color.yellow;
        [Tooltip("Rayon du cercle au sol : la place d'où on l'actionne")] public float zoneRadius = 1.6f;
        [Tooltip("Distance (m) à partir de laquelle il s'intensifie : portée de la langue, ou contact pour la Force")] public float reach = 6f;
        [Tooltip("Levier lourd : seul Caléo l'actionne (Force)")] public bool onlyCaleo;
        [Tooltip("Allume aussi le levier lui-même ; non quand une autre lueur s'en charge (prisme de Caléane aux trois leviers)")]
        public bool paintBody = true;
        // l'habillage vit sur un objet voisin du levier (posé par Niveau01Builder), jamais parmi les maillages du levier

        Renderer[] body = new Renderer[0];
        readonly List<Renderer> parts = new List<Renderer>();
        Material haloMat, ringMat, discMat, beamMat;
        Transform ring;
        Light glow;
        Vector3 top;
        float shown, near, nextSpark, lastGlow = -1f;
        bool built;

        /// <summary>0 : éteint ; 1 : allumé (tests).</summary>
        public float Shown => shown;
        /// <summary>Le levier attend encore qu'on l'actionne.</summary>
        public bool Waiting => lever && !(zone && zone.IsComplete) && !(!lever.heavy && lever.IsOn);

        void Start() => Build();

        void Build()
        {
            if (built || !lever) return;
            built = true;
            body = lever.GetComponentsInChildren<MeshRenderer>();
            var meshes = lever.GetComponentsInChildren<MeshFilter>();
            haloMat = Transparent(color, true);
            foreach (var mf in meshes)                                       // liseré : le levier un peu plus gros, en lumière additive
            {
                if (!mf.sharedMesh) continue;
                // posé à côté du levier (pas sous lui : ses enfants restent ses seuls maillages), grossi autour de son propre centre
                var go = new GameObject("Liseré", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                var scale = mf.transform.lossyScale * HaloScale;
                var center = mf.sharedMesh.bounds.center;
                go.transform.rotation = mf.transform.rotation;
                go.transform.localScale = scale;
                go.transform.position = mf.transform.TransformPoint(center) - mf.transform.rotation * Vector3.Scale(center, scale);
                go.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                Add(go.GetComponent<MeshRenderer>(), haloMat);
            }
            var bounds = new Bounds(lever.transform.position, Vector3.zero);
            foreach (var r in body) bounds.Encapsulate(r.bounds);
            top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            Vector3 foot = new Vector3(bounds.center.x, bounds.min.y + 0.05f, bounds.center.z);
            if (Physics.Raycast(foot + Vector3.up, Vector3.down, out var hit, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) foot = hit.point + Vector3.up * 0.05f;

            discMat = Transparent(color, false);
            Add(Flat("Zone", ProceduralMeshes.Disc(1f, 48), foot, zoneRadius * 0.98f).GetComponent<MeshRenderer>(), discMat);
            ringMat = Transparent(color, false);
            var ringGo = Flat("Cercle", ProceduralMeshes.Ring(0.88f, 1f, 64), foot + Vector3.up * 0.01f, zoneRadius);
            ring = ringGo.transform;
            Add(ringGo.GetComponent<MeshRenderer>(), ringMat);

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);   // colonne de lumière : repérable de loin
            Destroy(beam.GetComponent<Collider>());
            beam.name = "Colonne";
            beam.transform.SetParent(transform, false);
            beam.transform.position = top + Vector3.up * (BeamHeight * 0.5f);
            beam.transform.rotation = Quaternion.identity;
            beam.transform.localScale = new Vector3(0.24f, BeamHeight * 0.5f, 0.24f);
            beamMat = Transparent(color, true);
            Add(beam.GetComponent<MeshRenderer>(), beamMat);

            var lightGo = new GameObject("Lueur", typeof(Light));
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.position = top + Vector3.up * 0.3f;
            glow = lightGo.GetComponent<Light>();
            glow.type = LightType.Point;
            glow.color = color;
            glow.range = 5f;
            glow.shadows = LightShadows.None;
        }

        GameObject Flat(string name, Mesh mesh, Vector3 at, float scale)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            return go;
        }

        void Add(MeshRenderer r, Material m)
        {
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            parts.Add(r);
        }

        static Material Transparent(Color c, bool additive)
        {
            var m = new Material(MaterialLibrary.Unlit(Color.white));
            MaterialLibrary.MakeTransparent(m, additive);
            m.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0f));
            return m;
        }

        bool CanUse(ChameleonCharacter c) => onlyCaleo ? c.Id == CharacterId.Caleo : lever.CanBeTargetedBy(c);

        void Update()
        {
            if (!built) Build();
            if (!lever) return;
            float team = float.MaxValue, user = float.MaxValue;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning) continue;
                team = Mathf.Min(team, Vector3.Distance(c.Feet, lever.transform.position));
                if (CanUse(c)) user = Mathf.Min(user, Vector3.Distance(c.Mouth, lever.AttachPoint));
            }
            float dt = Time.deltaTime;
            shown = Mathf.MoveTowards(shown, Waiting && team < TeamRange ? 1f : 0f, dt * 2f);
            near = Mathf.MoveTowards(near, Waiting && user <= reach ? 1f : 0f, dt * 3f);
            bool visible = shown > 0.01f;
            foreach (var r in parts) if (r) r.enabled = visible;
            if (glow) glow.enabled = visible;
            float breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(2f, 5.5f, near));
            float k = shown * (0.55f + 0.45f * breathe) * (1f + 1.2f * near);
            if (paintBody && Mathf.Abs(k - lastGlow) > 0.01f)
            {
                lastGlow = k;
                foreach (var r in body) MaterialLibrary.SetEmission(r, color * (1.5f * k));
            }
            if (!visible) return;
            haloMat.color = Alpha(shown * (0.16f + 0.2f * breathe) * (1f + 0.7f * near));
            ringMat.color = Alpha(shown * (0.45f + 0.4f * near) * (0.75f + 0.25f * breathe));
            discMat.color = Alpha(shown * (0.07f + 0.13f * near));
            beamMat.color = Alpha(shown * (0.1f + 0.08f * breathe) * (1f + 0.6f * near));
            ring.localScale = Vector3.one * zoneRadius * (1f + 0.05f * breathe);
            glow.intensity = shown * (1.3f + 1.7f * near) * (0.8f + 0.2f * breathe);
            if (shown < 0.6f || Time.time < nextSpark) return;
            nextSpark = Time.time + SparkEvery * (near > 0.5f ? 0.55f : 1f);
            FxFactory.Burst(FxKind.Sparkle, top + Vector3.up * 0.15f, color, 0.4f + 0.35f * near);
        }

        Color Alpha(float a) => new Color(color.r, color.g, color.b, Mathf.Clamp01(a));

        void OnDestroy()
        {
            foreach (var m in new[] { haloMat, ringMat, discMat, beamMat }) if (m) Destroy(m);
        }
    }
}
