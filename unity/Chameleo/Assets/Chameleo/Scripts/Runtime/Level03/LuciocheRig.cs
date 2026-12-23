using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Chameleo.Level03
{
    /// <summary>
    /// Le modèle animé de la Lucioche avec sa vraie texture (corps violet, abdomen rayé d'ambre, ailes crème) : opaque, jamais blanche ni
    /// translucide. Toutes ses animations se demandent par leur nom (<see cref="Play"/>), avec un fondu court ; graphe Playables évalué
    /// à la main, comme sur la map 1 (<see cref="Level01.LuciocheModel"/>), pour rester sûr en WebGL.
    /// </summary>
    public class LuciocheRig : MonoBehaviour
    {
        const string TexturePath = "Chameleo/Lucioche/lucioche_basecolor";
        const float Blend = 0.16f, SelfLight = 0.45f;
        [Tooltip("Plus grande longueur du modèle (m)")] public float size = 2.6f;

        class Clip { public AnimationClip clip; public AnimationClipPlayable player; public int port; public float weight; public double time; public bool loop = true; }
        readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>();
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        Material skin;
        Clip current;

        public Transform Model { get; private set; }
        public Material Skin => skin;
        public string Playing { get; private set; } = "";
        public bool Has(string name) => clips.ContainsKey(name);

        void Awake()
        {
            var prefab = Resources.Load<GameObject>(Lucioche.ResourcePath);
            if (!prefab) { Debug.LogError("Lucioche : modèle introuvable (" + Lucioche.ResourcePath + ")"); return; }
            var go = Instantiate(prefab, transform);
            go.name = "Modele_Lucioche";
            Model = go.transform;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            Dress(go);
            Animate(go);
            Play("fly");
            if (graph.IsValid()) { current.weight = 1f; Evaluate(0f); }
            Fit(go);
        }

        void Dress(GameObject go)
        {
            var texture = Resources.Load<Texture2D>(TexturePath);
            if (!texture) Debug.LogError("Lucioche : texture introuvable (" + TexturePath + ")");
            skin = new Material(MaterialLibrary.Lit(Color.white, 0.3f)) { name = "M_Lucioche_Texturee" };
            skin.SetTexture("_BaseMap", texture);
            skin.EnableKeyword("_EMISSION");                              // un peu de sa propre lumière : ses couleurs restent lisibles dans le noir
            skin.SetTexture("_EmissionMap", texture);
            skin.SetColor("_EmissionColor", Color.white * SelfLight);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var all = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < all.Length; i++) all[i] = skin;
                r.sharedMaterials = all;
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
            }
        }

        public void Shine(float level) { if (skin) skin.SetColor("_EmissionColor", Color.white * level); }

        void Fit(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            float longest = Mathf.Max(b.size.x, b.size.z);
            if (longest > 1e-4f) Model.localScale *= size / longest;
            b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            Model.position += transform.position - b.center;
        }

        void Animate(GameObject go)
        {
            var found = new List<AnimationClip>();
            foreach (var c in Resources.LoadAll<AnimationClip>(Lucioche.ResourcePath)) if (!c.name.StartsWith("__preview__")) found.Add(c);
            if (found.Count == 0) return;
            var animator = go.GetComponentInChildren<Animator>();
            if (!animator) animator = go.AddComponent<Animator>();
            animator.applyRootMotion = false;
            graph = PlayableGraph.Create("Lucioche_Du_Nid");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, found.Count);
            for (int i = 0; i < found.Count; i++)
            {
                string n = found[i].name;
                n = n.Substring(n.LastIndexOf('|') + 1).ToLowerInvariant();
                if (clips.ContainsKey(n)) continue;
                var player = AnimationClipPlayable.Create(graph, found[i]);
                player.SetDuration(double.MaxValue);
                graph.Connect(player, 0, mixer, i);
                clips[n] = new Clip { clip = found[i], player = player, port = i };
            }
            AnimationPlayableOutput.Create(graph, "Vol", animator).SetSourcePlayable(mixer);
            graph.Play();
        }

        public float Length(string name) => clips.TryGetValue(name, out var c) ? c.clip.length : 0f;

        public void Play(string name, bool loop = true)
        {
            if (Playing == name && loop) return;
            if (!clips.TryGetValue(name, out var c)) return;
            c.loop = loop;
            c.time = 0;
            current = c;
            Playing = name;
        }

        void LateUpdate() { if (graph.IsValid()) Evaluate(Time.deltaTime); }

        void Evaluate(float dt)
        {
            foreach (var c in clips.Values)
            {
                c.weight = Mathf.MoveTowards(c.weight, c == current ? 1f : 0f, dt / Blend);
                c.time += dt;
                c.player.SetTime(c.loop ? c.time % c.clip.length : System.Math.Min(c.time, c.clip.length - 0.001));
                mixer.SetInputWeight(c.port, c.weight);
            }
            graph.Evaluate(0f);
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (skin) Destroy(skin);
        }
    }
}
