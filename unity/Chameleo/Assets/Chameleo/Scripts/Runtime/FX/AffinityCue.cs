using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>
    /// « Ce mécanisme est pour lui » : un anneau au sol à la couleur du caméléon utile (orange : Caléo et sa force ; couleur du
    /// propriétaire pour une plaque réservée). Discret quand l'équipe est là, il s'illumine et pétille quand le bon caméléon
    /// approche ; il disparaît dès que le mécanisme n'attend plus rien. Aucun texte. Ce que Caléa et Caléane perçoivent n'est jamais
    /// marqué : c'est à leur pouvoir de le montrer. Posé au chargement de chaque map (comme les présentations d'épreuves).
    /// Map 1 (retour de la professeure, décembre 2026, à la place des présentations d'épreuve) : le mécanisme lui-même s'allume
    /// aussi à cette couleur, en pulsant doucement, tant qu'il attend ce pouvoir (la pierre à stabiliser, le barrage, la roue…).
    /// </summary>
    public class AffinityCue : MonoBehaviour
    {
        const float TeamRange = 13f, NearRange = 4.5f, Radius = 1.15f, LogRadius = 0.55f, RingEvery = 1.1f;

        CharacterId who;
        IForceInteractable force;
        PressurePlate plate;
        Transform ring;
        Renderer ringRenderer;
        Material material;
        Color color;
        float shown, near, nextRing;
        bool greeted, tintBody;
        Renderer[] body = new Renderer[0];

        public CharacterId Who => who;
        /// <summary>0 : éteint ; 1 : le bon caméléon est tout près.</summary>
        public float Glow => shown * (0.35f + 0.65f * near);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            // leviers qui ont déjà leur propre balise lumineuse (map 1) : pas de second anneau ni de seconde lueur
            var beaconed = new System.Collections.Generic.HashSet<Lever>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var b in root.GetComponentsInChildren<Level01.LeverBeacon>(true)) if (b.lever) beaconed.Add(b.lever);
            foreach (var root in scene.GetRootGameObjects())
            {
                bool tint = scene.name == MapOneScene;
                foreach (var f in root.GetComponentsInChildren<IForceInteractable>(true))
                    if (f is Component c && !(f is IDanger) && !(f is Lever l && (!l.heavy || beaconed.Contains(l))))
                        c.gameObject.AddComponent<AffinityCue>().Init(CharacterId.Caleo, f, null, tint);
                foreach (var p in root.GetComponentsInChildren<PressurePlate>(true))
                    if (p.requireSpecific) p.gameObject.AddComponent<AffinityCue>().Init(p.requiredCharacter, null, p, tint);
            }
        }

        const string MapOneScene = "Niveau01_GrandeForet";

        void Init(CharacterId id, IForceInteractable f, PressurePlate p, bool tint)
        {
            who = id;
            force = f;
            plate = p;
            tintBody = tint;
            if (tint) body = BodyOf(f);
        }

        /// <summary>Maillages du mécanisme, sans ceux qu'un autre élément colore lui-même (rune révélée, effets, lignes).</summary>
        Renderer[] BodyOf(IForceInteractable f)
        {
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                var owner = r.GetComponentInParent<IRevealable>();
                if (owner != null && !ReferenceEquals(owner, f)) continue;
                list.Add(r);
            }
            return list.ToArray();
        }

        /// <summary>Le mécanisme s'allume à la couleur du caméléon utile (map 1) ; éteint dès qu'il n'attend plus rien.</summary>
        void PaintBody(float breathe)
        {
            if (!tintBody) return;
            float k = shown * (0.22f + 0.3f * breathe) * (0.65f + 0.35f * near);
            foreach (var r in body) if (r) MaterialLibrary.SetEmission(r, color * k);
        }

        void Build(Color c)
        {
            color = c;
            var go = new GameObject("Repere_" + who, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform.parent, true);
            go.GetComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.84f, 1f, 48);
            ring = go.transform;
            material = new Material(MaterialLibrary.Unlit(c));
            MaterialLibrary.MakeTransparent(material, true);
            ringRenderer = go.GetComponent<Renderer>();
            ringRenderer.sharedMaterial = material;
            ringRenderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        bool Waiting => force != null ? force.IsForceAvailable && !(force is Lever l && l.IsOn) : plate && !plate.IsPressed;

        void Update()
        {
            var c = ChameleonCharacter.Find(who);
            if (!c) return;
            if (!ring) Build(c.Definition.color);
            float team = float.MaxValue;
            foreach (var o in ChameleonCharacter.All) if (o && !o.IsRespawning) team = Mathf.Min(team, Vector3.Distance(o.Feet, transform.position));
            float d = c.IsRespawning ? float.MaxValue : Vector3.Distance(c.Feet, transform.position);
            shown = Mathf.MoveTowards(shown, Waiting && team < TeamRange ? 1f : 0f, Time.deltaTime * 2f);
            near = Mathf.MoveTowards(near, d < NearRange ? 1f : 0f, Time.deltaTime * 2.5f);
            ringRenderer.enabled = shown > 0.01f;
            if (!ringRenderer.enabled) { greeted = false; PaintBody(0f); return; }
            var log = force as PushableLog;                                       // rondin : l'anneau montre où se placer pour pousser, il ne coupe plus le bois
            Vector3 at = log ? log.PushStand : force != null ? force.ClosestPoint(c.Feet) : transform.position;
            at.y = transform.position.y + 1f;
            if (Physics.Raycast(at, Vector3.down, out var hit, 4f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) at = hit.point;
            ring.position = at + Vector3.up * 0.06f;
            float breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(1.8f, 5f, near));
            ring.localScale = Vector3.one * (log ? LogRadius : Radius) * (1f + 0.08f * breathe);
            material.color = new Color(color.r, color.g, color.b, shown * Mathf.Lerp(0.16f, 0.75f, near) * (0.7f + 0.3f * breathe));
            PaintBody(breathe);
            if (near < 0.6f) { if (near <= 0f) greeted = false; return; }
            if (!greeted)
            {
                greeted = true;                                              // le mécanisme reconnaît le bon caméléon
                FxFactory.Burst(FxKind.Sparkle, at + Vector3.up * 0.5f, color, 0.8f);
            }
            if (Time.time < nextRing) return;
            nextRing = Time.time + RingEvery;
            FxFactory.Pulse(at + Vector3.up * 0.05f, Radius * 1.5f, color);
        }

        void OnDestroy()
        {
            if (ring) Destroy(ring.gameObject);
            if (material) Destroy(material);
        }
    }
}
