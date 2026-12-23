using UnityEngine;
using UnityEngine.AI;

namespace Chameleo.Level02
{
    /// <summary>
    /// Pont englouti (palier 1 des chutes, décembre 2026). Il dort sous le courant : quelques bulles seulement. Le prisme de Caléane le
    /// montre par transparence et fait éclore deux fleurs sur la rive, chacune reliée au pont par une racine. Une fleur tenue : sa racine
    /// s'allume, le pont monte à demi et l'autre fleur appelle. Les deux tenues en même temps : il remonte entièrement.
    /// Remonté, il reste en place pour toute la partie.
    /// </summary>
    public class SunkenBridge : MonoBehaviour, IRevealable
    {
        const float Depth = 1.5f, RiseTime = 1.8f, GlowSunk = 1.3f, HalfLift = 0.5f, LiftSpeed = 0.8f, RootSpeed = 2.4f;

        public Transform bridge;
        public PressureFlower[] flowers = new PressureFlower[0];
        [Tooltip("Empêche les bots de tracer un chemin sur le pont tant qu'il dort")] public NavMeshObstacle block;
        [Tooltip("Pied du pont où arrive la racine de chaque fleur")] public Transform[] anchors = new Transform[0];
        public Color color = new Color(0.66f, 0.38f, 0.98f);

        Renderer[] parts = new Renderer[0];
        Collider[] solids = new Collider[0];
        ParticleSystem bubbles;
        Vector3 rest;
        float risenAt = -1f, lift, liftFrom;
        BridgeRoot[] roots = new BridgeRoot[0];

        public bool Found { get; private set; }
        /// <summary>Le pont est en haut et porte les caméléons.</summary>
        public bool Raised { get; private set; }
        public int Held { get { int n = 0; foreach (var f in flowers) if (f && f.IsPressed) n++; return n; } }

        void Awake()
        {
            if (!bridge) return;
            rest = bridge.position;
            parts = bridge.GetComponentsInChildren<Renderer>(true);
            solids = bridge.GetComponentsInChildren<Collider>(true);
            bridge.position = rest + Vector3.down * Depth;
            foreach (var r in parts) r.enabled = false;
            foreach (var c in solids) c.enabled = false;
            foreach (var f in flowers) if (f) f.gameObject.SetActive(false);
        }

        void Start()
        {
            bubbles = FxFactory.CreateLoop(FxKind.Bubbles, transform, new Color(0.85f, 0.9f, 1f), 1.8f);
            bubbles.transform.position = transform.position;
            var shape = bubbles.shape;
            shape.radius = 2f;
            bubbles.Play();
        }

        void OnEnable() => Registry<IRevealable>.Add(this);
        void OnDisable() => Registry<IRevealable>.Remove(this);

        public Vector3 RevealPosition => transform.position;
        public bool IsRevealRelevant => isActiveAndEnabled && !Found;
        public int RevealPriority => 3;

        public void Reveal(float duration, ChameleonCharacter by)
        {
            if (Found) return;
            Found = true;
            foreach (var r in parts) { r.enabled = true; MaterialLibrary.SetEmission(r, color * GlowSunk); }
            foreach (var f in flowers)
            {
                if (!f) continue;
                f.gameObject.SetActive(true);
                FxFactory.Burst(FxKind.Sparkle, f.transform.position + Vector3.up * 0.3f, color, 1.2f);
                FxFactory.Pulse(f.transform.position + Vector3.up * 0.05f, 1.6f, color);
            }
            AudioManager.Play(Sfx.Reveal, transform.position);
            GrowRoots();
        }

        /// <summary>Une racine du sol va de chaque fleur au pied du pont : on voit d'un coup d'œil ce qui commande quoi.</summary>
        void GrowRoots()
        {
            if (roots.Length > 0 || anchors.Length < flowers.Length) return;
            roots = new BridgeRoot[flowers.Length];
            for (int i = 0; i < roots.Length; i++)
                if (flowers[i] && anchors[i]) roots[i] = BridgeRoot.Create(transform, flowers[i].transform.position, anchors[i].position);
        }

        /// <summary>Pont déjà remonté (palier sauté, reprise).</summary>
        public void MarkRaised()
        {
            if (Raised) return;
            Found = true;
            foreach (var f in flowers) if (f) { f.gameObject.SetActive(true); f.Bloom(); }
            GrowRoots();
            foreach (var r in parts) r.enabled = true;
            Land();
        }

        void Update()
        {
            for (int i = 0; i < roots.Length; i++)
                if (roots[i]) roots[i].Lit = Mathf.MoveTowards(roots[i].Lit, Raised || risenAt >= 0f || flowers[i].IsPressed ? 1f : 0f, Time.deltaTime * RootSpeed);
            if (!Found || Raised) return;
            int held = Held;
            foreach (var f in flowers) if (f) f.Calls = held > 0 && risenAt < 0f;
            if (risenAt < 0f)
            {
                if (flowers.Length == 0 || held < flowers.Length)
                {
                    lift = Mathf.MoveTowards(lift, held > 0 ? HalfLift : 0f, Time.deltaTime * LiftSpeed);
                    bridge.position = rest + Vector3.down * (Depth * (1f - Mathf.SmoothStep(0f, 1f, lift)));
                    return;
                }
                risenAt = Time.time;
                liftFrom = Mathf.SmoothStep(0f, 1f, lift);
                foreach (var f in flowers) f.Bloom();
                AudioManager.Play(Sfx.Rumble, transform.position);
                FxFactory.Burst(FxKind.Splash, transform.position, new Color(0.85f, 0.95f, 1f), 2.2f);
                GroupCamera.Shake(0.08f, 0.5f);
            }
            float t = Mathf.Clamp01((Time.time - risenAt) / RiseTime);
            bridge.position = rest + Vector3.down * (Depth * (1f - Mathf.Lerp(liftFrom, 1f, Mathf.SmoothStep(0f, 1f, t))));
            foreach (var r in parts) MaterialLibrary.SetEmission(r, color * (GlowSunk * (1f - t)));
            if (t >= 1f) Land();
        }

        void Land()
        {
            Raised = true;
            bridge.position = rest;
            foreach (var r in parts) MaterialLibrary.SetEmission(r, Color.black);
            foreach (var c in solids) c.enabled = true;
            if (block) block.enabled = false;
            if (bubbles) bubbles.Stop();
            FxFactory.Opened(rest, color);
        }
    }
}
