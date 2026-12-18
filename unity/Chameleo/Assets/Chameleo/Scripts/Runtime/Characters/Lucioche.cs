using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Chameleo
{
    /// <summary>
    /// Lucioche : petit monstre volant. Il patrouille en l'air autour de son point d'ancrage (aller-retour + sinusoïde verticale)
    /// et frôle les caméléons qui passent trop près : un coup léger (recul, sans retour au point de contrôle), puis une pause.
    /// On l'esquive en s'éloignant, en se camouflant, ou grâce au dôme de Caléon.
    /// Le modèle animé est <c>Resources/Chameleo/Lucioche/lucioche_animkit</c> (clips « fly » et « hover », lus en boucle par un
    /// graphe Playables : marche en Generic, en WebGL). S'il manque, une petite lueur provisoire le remplace.
    /// </summary>
    public class Lucioche : MonoBehaviour, IDanger
    {
        public const string ResourcePath = "Chameleo/Lucioche/lucioche_animkit";
        const float ModelHeight = 1.3f;

        [Tooltip("Demi-longueur de la patrouille (m), le long de la direction choisie")] public float patrolRange = 4f;
        public Vector3 patrolDirection = Vector3.right;
        public float speed = 2.2f, bobHeight = 0.35f, bobSpeed = 1.6f, hoverHeight = 2.2f;
        [Tooltip("Distance de contact avec un caméléon")] public float hitRadius = 1.1f;
        public float hitCooldown = 2.5f, knockback = 4f;

        Vector3 anchor;
        float phase, nextHit;
        Transform visual;
        PlayableGraph graph;
        AnimationClipPlayable clipPlayable;
        AnimationClip clip;
        bool animated;

        /// <summary>Crée une lucioche qui patrouille autour de <paramref name="position"/> (au sol : elle monte de hoverHeight).</summary>
        public static Lucioche Spawn(Transform parent, Vector3 position, Vector3 direction, float range = 4f)
        {
            var go = new GameObject("Lucioche");
            if (parent) go.transform.SetParent(parent, false);
            go.transform.position = position;
            var l = go.AddComponent<Lucioche>();
            l.patrolDirection = direction.sqrMagnitude > 0.01f ? direction : Vector3.right;
            l.patrolRange = range;
            return l;
        }

        public Vector3 DangerPosition => transform.position;
        public bool IsDangerActive => isActiveAndEnabled;
        public string DangerLabel => "Lucioche";
        public void Anticipate(float duration, ChameleonCharacter by) { }
        public bool Threatens(Vector3 position, float horizon) => (position - transform.position).sqrMagnitude < (hitRadius + speed * horizon) * (hitRadius + speed * horizon);

        void OnEnable() { Registry<IDanger>.Add(this); }
        void OnDisable() { Registry<IDanger>.Remove(this); }

        void Start()
        {
            patrolDirection = new Vector3(patrolDirection.x, 0f, patrolDirection.z).normalized;
            if (patrolDirection.sqrMagnitude < 0.01f) patrolDirection = Vector3.right;
            anchor = transform.position + Vector3.up * hoverHeight;
            phase = Random.value * 6.28f;
            BuildVisual();
        }

        void BuildVisual()
        {
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab)
            {
                var model = Instantiate(prefab, transform);
                model.name = "Modele_Lucioche";
                LuciochePaint.Apply(model);                                          // couleurs simples (le modèle s'affichait blanc)
                visual = model.transform;
                FitHeight(model);
                foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);   // il ne bloque personne
                StartAnimation(model);
                return;
            }
            // visuel provisoire : une lueur jaune-vert
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "Lueur_Provisoire";
            Destroy(orb.GetComponent<Collider>());
            orb.transform.SetParent(transform, false);
            orb.transform.localScale = Vector3.one * 0.5f;
            var r = orb.GetComponent<Renderer>();
            r.material.color = new Color(0.8f, 1f, 0.35f);
            visual = orb.transform;
        }

        void FitHeight(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            if (b.size.y > 0.001f) model.transform.localScale *= ModelHeight / b.size.y;
            b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            model.transform.position += transform.position - b.center;               // centré sur le point de vol
        }

        void StartAnimation(GameObject model)
        {
            var clips = Resources.LoadAll<AnimationClip>(ResourcePath);
            foreach (var c in clips)
            {
                if (c.name.StartsWith("__preview__")) continue;
                if (c.name.ToLowerInvariant().Contains("fly")) { clip = c; break; }
                if (!clip) clip = c;                                                  // à défaut, le premier clip (ex. hover)
            }
            if (!clip) return;
            var animator = model.GetComponentInChildren<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            graph = PlayableGraph.Create("Lucioche");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(graph, "Anim", animator);
            clipPlayable = AnimationClipPlayable.Create(graph, clip);
            clipPlayable.SetDuration(double.MaxValue);
            output.SetSourcePlayable(clipPlayable);
            graph.Play();
            animated = true;
        }

        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }

        void Update()
        {
            float t = Time.time * speed / Mathf.Max(0.5f, patrolRange);
            float along = Mathf.Sin(t + phase) * patrolRange;                         // aller-retour
            float bob = Mathf.Sin(Time.time * bobSpeed + phase * 1.7f) * bobHeight;
            Vector3 prev = transform.position;
            transform.position = anchor + patrolDirection * along + Vector3.up * bob;
            Vector3 move = transform.position - prev;
            move.y = 0f;
            if (move.sqrMagnitude > 1e-8f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(move), 6f * Time.deltaTime);

            if (animated && clip && clip.length > 0.01f)                              // lecture en boucle
                clipPlayable.SetTime(Time.time % clip.length);

            if (Time.time < nextHit) return;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning || c.IsCamouflaged) continue;
                if ((c.Center - transform.position).sqrMagnitude > hitRadius * hitRadius) continue;
                if (c.ReceiveHit(new HitInfo { origin = transform.position, source = "lucioche", sendToCheckpoint = false, knockback = knockback }))
                    nextHit = Time.time + hitCooldown;
                else
                    nextHit = Time.time + 0.5f;                                        // bouclier : il rebondit, petite pause
                break;
            }
        }
    }
}
