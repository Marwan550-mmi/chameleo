using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Décors qui gênent la vue de la caméra de groupe (finition de décembre 2026), estompés progressivement — jamais tout le décor :
    /// 1. ce qui se trouve entre la caméra et un caméléon (le personnage reste visible à travers) ;
    /// 2. ce qui encombre le premier plan (arbre, tronc ou rocher tout près de l'objectif) ;
    /// 3. ce qui entoure la caméra elle-même (elle ne « traverse » plus un décor) ;
    /// 4. un grand décor (montagne, massif, pilier) qui cache la sortie du palier en cours, à moins de 45 m (on voit où aller).
    /// Petits et moyens décors : test sur leur boîte englobante. Grands décors (montagnes, arbres géants, piliers fusionnés) : test exact
    /// sur un maillage de collision posé à la construction des maps sur la couche « Estompage », qui ne touche ni les caméléons ni la physique.
    /// Le sol et les plateformes (plats et larges) ne sont jamais estompés. Mesure aussi, pour l'audit, quels décors cachent l'action.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class OcclusionFader : MonoBehaviour
    {
        const float Interval = 0.12f, Hold = 0.45f, FadeSpeed = 3.5f, FadedAlpha = 0.22f;
        const float SmallMinHeight = 1.2f, BigSize = 20f, ForegroundShare = 0.4f, CameraClearance = 1.2f, ExitSight = 45f, EnemySight = 18f;

        /// <summary>Secondes pendant lesquelles chaque décor a caché au moins un caméléon (audit de visibilité, par nom et position).</summary>
        public static readonly Dictionary<string, float> HiddenSeconds = new Dictionary<string, float>();
        public static void ResetStats() => HiddenSeconds.Clear();

        public int FadedCount => fades.Count;

        class Fade
        {
            public Material[] original;
            public List<Renderer> light;                            // lumière et habit posés sur cette paroi (map 3) : éteints pendant l'estompage

            public void Show(bool on)
            {
                if (light != null) foreach (var l in light) if (l) l.enabled = on;
            }
            public float alpha = 1f, until;
        }

        /// <summary>Début du nom de ce qui est posé sur une paroi et rangé sous elle (MiseEnSceneBuilder).</summary>
        public const string WallLight = "Lumiere_Paroi";

        const string CanopyShader = "Chameleo/Canopee/Vegetal";
        static Material template;
        static readonly Dictionary<Material, Material> fadeMaterials = new Dictionary<Material, Material>();
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), BaseMap = Shader.PropertyToID("_BaseMap");

        readonly List<Renderer> small = new List<Renderer>();
        readonly Dictionary<Renderer, Fade> fades = new Dictionary<Renderer, Fade>();
        readonly HashSet<Renderer> hiding = new HashSet<Renderer>();
        readonly HashSet<string> grounds = new HashSet<string>();
        readonly Plane[] frustum = new Plane[6];
        readonly Vector3[] targets = new Vector3[2];
        // lire un nom ou tirer un rayon crée un objet à jeter : gardés, sinon le navigateur fait le ménage en pleine partie
        readonly Dictionary<Renderer, string> names = new Dictionary<Renderer, string>(), labels = new Dictionary<Renderer, string>();
        readonly Dictionary<Collider, string> groundNames = new Dictionary<Collider, string>();
        readonly Collider[] around = new Collider[64];
        RaycastHit[] hits = new RaycastHit[64];
        MaterialPropertyBlock block;
        Camera cam;
        float next;

        void Awake()
        {
            cam = GetComponent<Camera>();
            block = new MaterialPropertyBlock();
            if (!template) template = Resources.Load<Material>("Chameleo/M_Estompage");
        }

        /// <summary>Recense les petits et moyens décors estompables sous cette racine (toute la scène si null).</summary>
        public void Collect(Transform root)
        {
            small.Clear();
            var renderers = root ? root.GetComponentsInChildren<MeshRenderer>() : FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            foreach (var r in renderers)
                if (IsSmallDecor(r)) small.Add(r);
            // corps des accroches (stalactites rangées sous les paliers, hors de cette racine) : estompés quand ils cachent un caméléon ;
            // la pointe lumineuse, trop petite pour être estompée, reste la cible visible
            foreach (var a in TongueAnchor.All)
                foreach (var r in a.GetComponentsInChildren<MeshRenderer>())
                    if (IsSmallDecor(r) && !small.Contains(r)) small.Add(r);
        }

        static bool IsDecor(Renderer r)
        {
            int layer = r.gameObject.layer;
            if (layer == Layers.Character || layer == Layers.Water || layer == Layers.Gameplay || layer == Layers.Ground) return false;
            if (r.GetComponentInParent<ChameleonCharacter>() || r.GetComponent<TMPro.TMP_Text>()) return false;
            // l'esprit plongeant de la map 1 (couleur de menace) est un ennemi, pas un décor : il reste opaque au-dessus de l'équipe
            // (retour de la professeure : « peu visible »)
            var spirit = r.GetComponentInParent<DivingPredator>();
            if (spirit && spirit.threatColor.a > 0f) return false;
            foreach (var m in r.sharedMaterials)
                if (!m || m.renderQueue >= 2900 || !m.HasProperty(BaseColor)) return false;   // déjà transparent, ou shader sans couleur de base
            return true;
        }

        static bool IsSmallDecor(Renderer r)
        {
            var size = r.bounds.size;
            return size.y > SmallMinHeight && size.x < BigSize && size.z < BigSize && !r.name.StartsWith(WallLight) && IsDecor(r);   // l'habit d'une colonne suit sa colonne, jamais seul
        }

        /// <summary>Sol, plateformes : plats et larges, jamais estompés.</summary>
        static bool IsFlat(Bounds b) => b.size.y < 0.3f * Mathf.Max(b.size.x, b.size.z);

        /// <summary>Sol sous ce point (plat, sous ses pieds) : épargné. Un grand décor plat suspendu au-dessus (plafond, stalactites) s'estompe.</summary>
        static bool IsFloorUnder(Bounds b, Vector3 p) => IsFlat(b) && b.max.y < p.y + 1f;

        void LateUpdate()
        {
            if (Time.time >= next)
            {
                next = Time.time + Interval;
                Detect();
            }
            Animate(Time.deltaTime);
        }

        void Detect()
        {
            Vector3 eye = transform.position;
            float now = Time.time;
            var rig = GroupCamera.Main;
            Vector3 focus = rig ? rig.Focus : eye + transform.forward * 20f;
            float foreground = Vector3.Distance(eye, focus) * ForegroundShare;
            int occluders = Layers.Occluder >= 0 ? 1 << Layers.Occluder : 0;

            // 1. entre la caméra et chaque caméléon (centre et pieds)
            hiding.Clear();
            grounds.Clear();
            foreach (var ch in ChameleonCharacter.All)
            {
                var g = ch && ch.Motor != null ? ch.Motor.GroundCollider : null;
                if (!g) continue;
                if (!groundNames.TryGetValue(g, out string n))
                {
                    n = g.name;
                    groundNames[g] = n = n.StartsWith("COL_") ? n.Substring(4) : n;
                }
                grounds.Add(n);   // collision COL_X ↔ décor visible X (convention des exports Blender)
            }
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;                        // caméra à l'intérieur d'un houppier : on touche ses faces vues de dedans
            foreach (var ch in ChameleonCharacter.All)
            {
                if (!ch || ch.IsRespawning) continue;
                targets[0] = ch.Center;
                targets[1] = ch.Feet + Vector3.up * 0.15f;
                foreach (var target in targets)
                {
                    Vector3 to = target - eye;
                    var ray = new Ray(eye, to.normalized);
                    float dist = to.magnitude - 0.5f;
                    foreach (var r in small)
                        if (r && r.enabled && r.bounds.IntersectRay(ray, out float hit) && hit < dist) hiding.Add(r);
                    if (occluders == 0) continue;
                    for (int i = Hits(ray, dist, occluders) - 1; i >= 0; i--)
                        if (hits[i].collider.TryGetComponent<Renderer>(out var big) && !IsFloorUnder(big.bounds, target)) hiding.Add(big);
                }
            }
            // 6. les ennemis visibles près de l'équipe : un arbre ou un rocher qui cache un serpent s'efface aussi
            foreach (var d in Registry<IDanger>.All)
            {
                if (!(d is IMustBeSeen seen) || !seen.ShouldBeSeen || Vector3.Distance(d.DangerPosition, focus) > EnemySight) continue;
                Vector3 to = d.DangerPosition - eye;
                var ray = new Ray(eye, to.normalized);
                float dist = to.magnitude - 0.8f;
                foreach (var r in small)
                    if (r && r.enabled && !r.transform.IsChildOf(((Component)d).transform) && r.bounds.IntersectRay(ray, out float hit) && hit < dist) hiding.Add(r);
                if (occluders == 0) continue;
                for (int i = Hits(ray, dist, occluders) - 1; i >= 0; i--)
                    if (hits[i].collider.TryGetComponent<Renderer>(out var big) && !IsFloorUnder(big.bounds, d.DangerPosition)) hiding.Add(big);
            }
            // 5. les accroches de langue à portée de vue d'un caméléon : un pic ou un pilier qui les cache s'estompe (on voit où viser)
            foreach (var a in TongueAnchor.All)
            {
                if (!a || !a.active || a.Nearest(out _, out _) > AnchorMarkers.SeeDistance) continue;
                Vector3 to = a.AttachPoint - eye;
                var ray = new Ray(eye, to.normalized);
                float dist = to.magnitude - 0.6f;
                foreach (var r in small)
                    if (r && r.enabled && !r.transform.IsChildOf(a.transform) && r.bounds.IntersectRay(ray, out float hit) && hit < dist) hiding.Add(r);
                if (occluders == 0) continue;
                for (int i = Hits(ray, dist, occluders) - 1; i >= 0; i--)
                    if (hits[i].collider.TryGetComponent<Renderer>(out var big) && !IsFloorUnder(big.bounds, a.AttachPoint) && !big.transform.IsChildOf(a.transform)) hiding.Add(big);
            }
            // 4. la sortie du palier en cours : un grand décor qui cache où aller s'efface aussi (le parcours reste lisible)
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            if (zone && zone.exitPoint && occluders != 0)
            {
                Vector3 to = zone.exitPoint.position + Vector3.up * 0.8f - eye;
                if (to.magnitude < ExitSight)
                    for (int i = Hits(new Ray(eye, to.normalized), to.magnitude - 1f, occluders) - 1; i >= 0; i--)
                        if (hits[i].collider.TryGetComponent<Renderer>(out var big) && !IsFloorUnder(big.bounds, zone.exitPoint.position)) Mark(big, now);
            }
            Physics.queriesHitBackfaces = backfaces;
            foreach (var r in hiding)
            {
                if (Supports(r)) continue;                             // pont, plancher, branche où l'on marche : jamais estompé
                Mark(r, now);
                string key = Label(r);
                HiddenSeconds.TryGetValue(key, out float s);
                HiddenSeconds[key] = s + Interval;
            }

            // 2. premier plan encombré et 3. décor autour de la caméra
            GeometryUtility.CalculateFrustumPlanes(cam, frustum);
            foreach (var r in small)
            {
                if (!r || !r.enabled) continue;
                var b = r.bounds;
                float d = Mathf.Sqrt(b.SqrDistance(eye));
                if ((d < CameraClearance || d < foreground && GeometryUtility.TestPlanesAABB(frustum, b)) && !Supports(r)) Mark(r, now);
            }
            if (occluders != 0)
                for (int i = Physics.OverlapSphereNonAlloc(eye, CameraClearance, around, occluders, QueryTriggerInteraction.Ignore) - 1; i >= 0; i--)
                    if (around[i].TryGetComponent<Renderer>(out var big)) Mark(big, now);
        }

        /// <summary>Un caméléon se tient sur ce décor (sa collision de sol porte le même nom) : c'est un support, pas un écran.</summary>
        bool Supports(Renderer r)
        {
            if (!names.TryGetValue(r, out string n)) names[r] = n = r.name;
            return grounds.Contains(n);
        }

        string Label(Renderer r)
        {
            if (labels.TryGetValue(r, out string n)) return n;
            var p = r.bounds.center;
            return labels[r] = $"{r.name} ({p.x:0}, {p.y:0}, {p.z:0})";
        }

        /// <summary>Décors touchés par ce rayon, rangés dans <see cref="hits"/> ; le tableau grandit s'il est plein.</summary>
        int Hits(Ray ray, float distance, int mask)
        {
            int n;
            while ((n = Physics.RaycastNonAlloc(ray, hits, distance, mask, QueryTriggerInteraction.Ignore)) == hits.Length) hits = new RaycastHit[n * 2];
            return n;
        }

        void Mark(Renderer r, float now)
        {
            if (!fades.TryGetValue(r, out var f))
            {
                if (!template) return;
                f = new Fade { original = r.sharedMaterials };
                foreach (Transform child in r.transform)
                    if (child.name.StartsWith(WallLight)) (f.light ??= new List<Renderer>()).Add(child.GetComponent<Renderer>());
                f.Show(false);
                var swapped = new Material[f.original.Length];
                for (int i = 0; i < swapped.Length; i++) swapped[i] = FadeMaterialFor(f.original[i]);
                r.sharedMaterials = swapped;
                fades[r] = f;
            }
            f.until = now + Hold;
        }

        static Material FadeMaterialFor(Material original)
        {
            if (!original) return template;
            if (fadeMaterials.TryGetValue(original, out var m) && m) return m;
            if (original.shader.name == CanopyShader)                  // couleurs par sommet : le shader de la canopée s'estompe lui-même
            {
                m = new Material(original) { name = original.name + " (estompé)" };
                m.EnableKeyword("_ESTOMPE");
                return fadeMaterials[original] = m;
            }
            m = new Material(template) { name = original.name + " (estompé)" };
            if (original.HasProperty(BaseMap)) m.SetTexture(BaseMap, original.GetTexture(BaseMap));
            if (original.HasProperty(BaseColor)) m.SetColor(BaseColor, original.GetColor(BaseColor));
            fadeMaterials[original] = m;
            return m;
        }

        void Animate(float dt)
        {
            if (fades.Count == 0) return;
            float now = Time.time;
            List<Renderer> done = null;
            foreach (var kv in fades)
            {
                var r = kv.Key;
                var f = kv.Value;
                if (!r) { (done ??= new List<Renderer>()).Add(r); continue; }
                float target = f.until > now ? FadedAlpha : 1f;
                f.alpha = Mathf.MoveTowards(f.alpha, target, FadeSpeed * dt);
                if (f.alpha >= 0.999f && target >= 1f)
                {
                    r.sharedMaterials = f.original;                    // de nouveau opaque : matériaux d'origine
                    r.SetPropertyBlock(null);
                    f.Show(true);
                    (done ??= new List<Renderer>()).Add(r);
                    continue;
                }
                for (int i = 0; i < f.original.Length; i++)
                {
                    var o = f.original[i];
                    Color c = o && o.HasProperty(BaseColor) ? o.GetColor(BaseColor) : Color.white;
                    c.a *= f.alpha;
                    block.Clear();
                    block.SetColor(BaseColor, c);
                    r.SetPropertyBlock(block, i);
                }
            }
            if (done != null) foreach (var r in done) fades.Remove(r);
        }

        void OnDisable()
        {
            foreach (var kv in fades)
                if (kv.Key)
                {
                    kv.Key.sharedMaterials = kv.Value.original;
                    kv.Key.SetPropertyBlock(null);
                    kv.Value.Show(true);
                }
            fades.Clear();
        }
    }
}
