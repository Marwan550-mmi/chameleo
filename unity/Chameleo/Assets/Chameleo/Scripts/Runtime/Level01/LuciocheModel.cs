using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Chameleo.Level01
{
    /// <summary>
    /// Habille l'esprit de la forêt (map 1, la créature qui plonge sur les buissons) avec le modèle animé de la lucioche
    /// (<c>Resources/Chameleo/Lucioche/lucioche_animkit</c>, décembre 2026), en couleurs simples (<see cref="LuciochePaint"/>).
    /// Ses propres animations suivent le <see cref="DivingPredator"/> qui déplace et oriente le corps : « fly » en ronde,
    /// « lock_on » pendant l'alerte, « dive » pendant le piqué, « bite » quand il touche un caméléon (fondus courts, graphe
    /// Playables évalué à la main : marche en WebGL). En plus : léger flottement et inclinaison dans les virages.
    /// Sans le modèle, l'ancien visuel (<see cref="fallback"/>, maillage Blender conservé) reste affiché.
    /// </summary>
    public class LuciocheModel : MonoBehaviour
    {
        const float Blend = 0.15f, MinBite = 0.35f, MaxBite = 0.9f;
        static readonly string[] States = { "fly", "lock_on", "dive", "bite" };
        const int Fly = 0, LockOn = 1, Dive = 2, Bite = 3;

        [Tooltip("Plus grande longueur du modèle à plat (m, avant l'échelle du corps)")] public float size = 1.3f;
        [Tooltip("Ancien visuel, affiché seulement si le modèle manque")] public GameObject fallback;
        public float bob = 0.12f, maxBank = 28f;

        Transform model;
        Quaternion baseRotation = Quaternion.identity;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly AnimationClip[] clips = new AnimationClip[States.Length];
        readonly AnimationClipPlayable[] players = new AnimationClipPlayable[States.Length];
        readonly double[] times = new double[States.Length];
        readonly float[] weights = new float[States.Length];
        DivingPredator predator;
        Vector3 lastPosition, restPosition;
        float lastYaw, roll, phase, diveSpeed = 1f, biteUntil;
        int lastHits;
        bool wasDiving;

        public bool Loaded => model;
        public Transform Model => model;
        /// <summary>Animation qui domine en ce moment (« fly », « lock_on », « dive », « bite ») ; tests.</summary>
        public string Playing { get; private set; } = "";

        void Awake()
        {
            phase = Random.value * 6.28f;
            predator = GetComponentInParent<DivingPredator>();
            var prefab = Resources.Load<GameObject>(Lucioche.ResourcePath);
            if (!prefab) { if (fallback) fallback.SetActive(true); return; }
            var go = Instantiate(prefab, transform);
            go.name = "Modele_Lucioche";
            model = go.transform;
            baseRotation = model.localRotation;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            bool painted = LuciochePaint.Apply(go);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;                   // l'esprit a déjà son ombre au sol
                if (!painted) foreach (var m in r.materials) MakeOpaque(m);
            }
            if (fallback) fallback.SetActive(false);
            StartAnimation(go);
            if (graph.IsValid()) graph.Evaluate(0f);                           // mesuré dans sa pose de vol, pas dans la pose de repos
            Fit(go);
            restPosition = model.localPosition;
            lastPosition = transform.position;
            lastYaw = transform.eulerAngles.y;
            if (predator) lastHits = predator.Hits;
        }

        void Fit(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            float scale = transform.lossyScale.y > 1e-4f ? transform.lossyScale.y : 1f;
            float longest = Mathf.Max(b.size.x, b.size.z);
            if (longest > 1e-4f) model.localScale *= size * scale / longest;
            b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            model.position += transform.position - b.center;                    // centré sur le point de vol
        }

        /// <summary>Repli si les couleurs simples n'ont pas pu être posées : surface opaque, alpha plein.</summary>
        static void MakeOpaque(Material m)
        {
            if (!m) return;
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 0f);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
            m.SetOverrideTag("RenderType", "Opaque");
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Geometry;
            if (m.HasProperty("_BaseColor")) { var c = m.GetColor("_BaseColor"); c.a = 1f; m.SetColor("_BaseColor", c); }
        }

        static string Short(string clip)
        {
            int bar = clip.LastIndexOf('|');
            return (bar >= 0 ? clip.Substring(bar + 1) : clip).ToLowerInvariant();
        }

        void StartAnimation(GameObject go)
        {
            AnimationClip first = null;
            foreach (var c in Resources.LoadAll<AnimationClip>(Lucioche.ResourcePath))
            {
                if (c.name.StartsWith("__preview__")) continue;
                if (!first) first = c;
                int i = System.Array.IndexOf(States, Short(c.name));
                if (i >= 0) clips[i] = c;
            }
            if (!clips[Fly]) clips[Fly] = first;
            if (!clips[Fly]) return;
            var animator = go.GetComponentInChildren<Animator>();
            if (!animator) animator = go.AddComponent<Animator>();
            animator.applyRootMotion = false;
            graph = PlayableGraph.Create("Esprit_Lucioche");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "Vol", animator);
            mixer = AnimationMixerPlayable.Create(graph, States.Length);
            for (int i = 0; i < States.Length; i++)
            {
                if (!clips[i]) continue;
                players[i] = AnimationClipPlayable.Create(graph, clips[i]);
                players[i].SetDuration(double.MaxValue);
                graph.Connect(players[i], 0, mixer, i);
            }
            weights[Fly] = 1f;
            mixer.SetInputWeight(Fly, 1f);
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        int Wanted()
        {
            if (!predator) return Fly;
            if (predator.Hits > lastHits)                                       // il vient de toucher : petite morsure
            {
                lastHits = predator.Hits;
                if (clips[Bite]) { times[Bite] = 0; biteUntil = Time.time + Mathf.Clamp(clips[Bite].length, MinBite, MaxBite); }
            }
            bool diving = predator.IsDiving;
            if (diving && !wasDiving && clips[Dive])                            // le piqué joue son animation en entier, à sa durée
            {
                times[Dive] = 0;
                diveSpeed = Mathf.Clamp(clips[Dive].length / Mathf.Max(0.2f, predator.diveTime), 0.5f, 3f);
            }
            wasDiving = diving;
            if (Time.time < biteUntil && clips[Bite]) return Bite;
            if (diving && clips[Dive]) return Dive;
            if (predator.IsWarning && clips[LockOn]) return LockOn;
            return Fly;
        }

        void Animate(float dt, float speed)
        {
            int want = Wanted();
            int top = Fly;
            for (int i = 0; i < States.Length; i++)
            {
                if (!clips[i]) continue;
                weights[i] = Mathf.MoveTowards(weights[i], i == want ? 1f : 0f, dt / Blend);
                double rate = i == Fly ? Mathf.Lerp(1f, 1.8f, Mathf.Clamp01(speed / 9f)) : i == Dive ? diveSpeed : 1f;
                times[i] += dt * rate;
                double t = i == Dive || i == Bite ? System.Math.Min(times[i], clips[i].length - 0.001) : times[i] % clips[i].length;
                players[i].SetTime(t);
                mixer.SetInputWeight(i, weights[i]);
                if (weights[i] > weights[top]) top = i;
            }
            Playing = States[top];
            graph.Evaluate(0f);
        }

        void LateUpdate()
        {
            if (!model) return;
            float dt = Time.deltaTime;
            float speed = dt > 1e-5f ? (transform.position - lastPosition).magnitude / dt : 0f;
            lastPosition = transform.position;
            if (graph.IsValid()) Animate(dt, speed);
            float yaw = transform.eulerAngles.y;
            float turn = dt > 1e-5f ? Mathf.DeltaAngle(lastYaw, yaw) / dt : 0f;
            lastYaw = yaw;
            roll = Mathf.Lerp(roll, Mathf.Clamp(-turn * 0.25f, -maxBank, maxBank), dt * 4f);
            model.localRotation = Quaternion.AngleAxis(roll, Vector3.forward) * baseRotation;
            float scale = transform.lossyScale.y > 1e-4f ? 1f / transform.lossyScale.y : 1f;
            model.localPosition = restPosition + Vector3.up * (Mathf.Sin(Time.time * 2.1f + phase) * bob * scale);
        }

        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
    }
}
