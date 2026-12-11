using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Le caméléon arc-en-ciel né de la fusion (modèle chameleon_animkit préparé dans Blender : dégradé tête → queue dans les couleurs
    /// des sommets, yeux protégés, écailles en relief). Animations « legacy » du modèle, matériau « Chameleo/Arc-en-ciel/Peau »
    /// piloté ici (apparition, lumière pure, onde de couleurs) et regard vivant : la tête suit la caméra, avec de petits mouvements.
    /// Caché jusqu'à la naissance (aucun coût de rendu ni d'animation pendant la partie).
    /// </summary>
    public class RainbowChameleon : MonoBehaviour
    {
        const float MaxLook = 38f;
        static readonly int RevealId = Shader.PropertyToID("_Reveal"), RevealCenterId = Shader.PropertyToID("_RevealCenter"),
                            RevealRadiusId = Shader.PropertyToID("_RevealRadius"), GlowId = Shader.PropertyToID("_Glow"),
                            WaveId = Shader.PropertyToID("_Wave"), HueId = Shader.PropertyToID("_HueShift"), FlowId = Shader.PropertyToID("_FlowStrength");

        [Tooltip("Hauteur affichée (m)")] public float height = 1.5f;
        [Tooltip("Matériau de peau (Chameleo/Arc-en-ciel/Peau) ; une copie par instance")] public Material skinMaterial;
        public Transform model;

        Animation anim;
        SkinnedMeshRenderer[] skins;
        Material skin;
        Transform head;
        Vector3 headAxis, glance, lookPoint;
        Quaternion lookDelta = Quaternion.identity;
        Vector3 warmFrom;
        bool warming;
        float lookWeight, nextGlance, flowBase = 0.45f;
        bool prepared;

        public bool Visible { get; private set; }
        public Material Skin => skin;
        public string CurrentClip { get; private set; }
        public float Height { get; private set; }

        /// <summary>Mise à l'échelle, orientation (la tête vers +Z du parent) et matériau ; corps caché.</summary>
        public void Prepare()
        {
            if (prepared) return;
            prepared = true;
            if (!model && transform.childCount > 0) model = transform.GetChild(0);
            anim = GetComponentInChildren<Animation>();
            skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (anim)
            {
                anim.playAutomatically = false;
                anim.Stop();
                foreach (AnimationState s in anim) s.wrapMode = Loops(s.name) ? WrapMode.Loop : WrapMode.ClampForever;
            }
            if (skinMaterial)
            {
                skin = new Material(skinMaterial) { name = skinMaterial.name + "_Instance" };
                foreach (var r in skins) r.sharedMaterial = skin;
            }
            foreach (var r in skins) r.enabled = true;            // mesure du modèle (pose de repos)
            head = FindHead(transform);
            if (model)
            {
                var b = Measure();
                Vector3 facing = head ? head.position - b.center : model.forward;
                facing.y = 0f;
                if (facing.sqrMagnitude > 1e-6f)
                    model.rotation = Quaternion.FromToRotation(facing.normalized, transform.forward) * model.rotation;   // la tête regarde vers l'avant du caméléon
                b = Measure();
                if (b.size.y > 1e-4f) model.localScale *= height / b.size.y;
                b = Measure();
                model.position += transform.position - new Vector3(b.center.x, b.min.y, b.center.z);
                Height = Measure().size.y;
            }
            if (head) headAxis = Quaternion.Inverse(head.rotation) * transform.forward;
            foreach (var r in skins) r.enabled = false;
            Visible = false;
        }

        static bool Loops(string clip) => clip == "idle" || clip == "walk" || clip == "run" || clip == "crouch" || clip == "camouflage";

        static Transform FindHead(Transform t)
        {
            string n = t.name.ToLowerInvariant();
            if (n == "head" || n.EndsWith("_head") || n.EndsWith(":head") || n.EndsWith(".head")) return t;
            foreach (Transform c in t)
            {
                var f = FindHead(c);
                if (f) return f;
            }
            return null;
        }

        Bounds Measure()
        {
            bool any = false;
            var bounds = new Bounds(transform.position, Vector3.zero);
            var mesh = new Mesh();
            foreach (var smr in skins)
            {
                smr.BakeMesh(mesh, false);                       // sans l'échelle de l'objet : sommets en mètres autour de son pivot
                foreach (var v in mesh.vertices)
                {
                    Vector3 w = smr.transform.position + smr.transform.rotation * v;
                    if (!any) { bounds = new Bounds(w, Vector3.zero); any = true; }
                    else bounds.Encapsulate(w);
                }
            }
            Destroy(mesh);
            return bounds;
        }

        /// <summary>Naissance : le caméléon apparaît à cet endroit, encore pure lumière, invisible tant que <c>_Reveal</c> vaut 0.</summary>
        public void Appear(Vector3 position, Quaternion facing)
        {
            Prepare();
            warming = false;
            transform.SetPositionAndRotation(position, facing);
            foreach (var r in skins) r.enabled = true;
            Visible = true;
            SetReveal(0f, 1f);
            SetWave(0f);
            if (skin)
            {
                skin.SetVector(RevealCenterId, transform.position + Vector3.up * Height * 0.45f);
                skin.SetFloat(RevealRadiusId, Mathf.Max(0.3f, Height * 1.05f));
            }
            lookPoint = position + facing * Vector3.forward * 4f + Vector3.up * Height;
        }

        /// <summary>
        /// Préchauffage : affiché une fois à cet endroit, entièrement découpé (rien de visible), pour que le navigateur compile son
        /// shader au chargement plutôt qu'à la naissance.
        /// </summary>
        public void Warm(Vector3 at)
        {
            Prepare();
            if (Visible || warming) return;
            warming = true;
            warmFrom = transform.position;
            transform.position = at;
            if (skin)
            {
                skin.SetVector(RevealCenterId, at + Vector3.up * 1000f);        // bord d'apparition très loin : tout est découpé
                skin.SetFloat(RevealRadiusId, 1f);
            }
            SetReveal(0f, 1f);
            foreach (var r in skins) r.enabled = true;
        }

        public void EndWarm()
        {
            if (!warming) return;
            warming = false;
            if (Visible) return;
            foreach (var r in skins) r.enabled = false;
            transform.position = warmFrom;
        }

        public void SetReveal(float reveal, float glow)
        {
            if (!skin) return;
            skin.SetFloat(RevealId, Mathf.Clamp01(reveal));
            skin.SetFloat(GlowId, Mathf.Clamp01(glow));
        }

        public void SetWave(float wave)
        {
            if (skin) skin.SetFloat(WaveId, Mathf.Clamp01(wave));
        }

        /// <summary>Lumière qui parcourt le corps (renforcée pendant la récompense) et léger glissement des teintes.</summary>
        public void SetEnergy(float flow, float hueShift)
        {
            if (!skin) return;
            skin.SetFloat(FlowId, flowBase * flow);
            skin.SetFloat(HueId, hueShift);
        }

        /// <summary>État lisible pour le journal des tests (taille, rendu, clip, matériau).</summary>
        public string Describe()
        {
            var b = skins != null && skins.Length > 0 ? skins[0].bounds : new Bounds();
            string shader = skin ? skin.shader.name + (skin.shader.isSupported ? "" : " (non pris en charge)") : "aucun";
            return $"hauteur={Height:0.00} rendus={(skins == null ? 0 : skins.Length)} actifs={(skins != null && skins.Length > 0 && skins[0].enabled)} " +
                   $"boite={b.center} taille={b.size} clip={CurrentClip} shader={shader} tete={(head ? head.name : "absente")}" +
                   (skin ? $" glow={skin.GetFloat("_Glow"):0.00} intensite={skin.GetFloat("_GlowIntensity"):0.00} reveal={skin.GetFloat("_Reveal"):0.00} rayon={skin.GetFloat("_RevealRadius"):0.00} centre={skin.GetVector("_RevealCenter")}" : "") +
                   $" materiau_rendu={(skins != null && skins.Length > 0 ? skins[0].sharedMaterial?.name : "-")}";
        }

        public bool Has(string clip) => anim && anim[clip] != null;

        /// <summary>Joue un clip (fondu), puis enchaîne éventuellement sur un autre.</summary>
        public void Play(string clip, float fade = 0.25f, string then = null)
        {
            if (!Has(clip)) clip = "idle";
            if (!Has(clip)) return;
            anim[clip].time = 0f;
            if (fade <= 0f) anim.Play(clip); else anim.CrossFade(clip, fade);
            CurrentClip = clip;
            if (!string.IsNullOrEmpty(then) && Has(then)) anim.CrossFadeQueued(then, 0.35f, QueueMode.CompleteOthers);
        }

        public float Length(string clip) => Has(clip) ? anim[clip].length : 0f;

        /// <summary>Se tourne (en douceur) vers un point.</summary>
        public void Face(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) turnTo = Quaternion.LookRotation(d);
        }

        Quaternion? turnTo;

        /// <summary>Poids du regard vers la caméra (0 : la tête suit seulement l'animation).</summary>
        public void Look(float weight) => lookWeight = Mathf.Clamp01(weight);

        void Update()
        {
            if (Visible && turnTo.HasValue) transform.rotation = Quaternion.Slerp(transform.rotation, turnTo.Value, 1f - Mathf.Exp(-Time.deltaTime * 3.5f));
            if (!Visible || !anim) return;
            foreach (AnimationState s in anim)
                if (anim.IsPlaying(s.name) && s.weight > 0.5f) CurrentClip = s.name;
        }

        void LateUpdate()
        {
            if (!Visible || !head) return;
            var cam = Camera.main;
            if (cam && Time.time > nextGlance)
            {
                // regard vivant : petits déplacements de l'œil, parfois un coup d'œil vers le ciel ou sur le côté
                bool aside = Random.value < 0.22f;
                glance = aside ? new Vector3(Random.Range(-2.5f, 2.5f), Random.Range(0.8f, 2.2f), 0f) : Random.insideUnitSphere * 0.25f;
                nextGlance = Time.time + (aside ? Random.Range(0.6f, 1.0f) : Random.Range(0.9f, 2.0f));
            }
            if (cam) lookPoint = Vector3.Lerp(lookPoint, cam.transform.position + cam.transform.rotation * glance, 1f - Mathf.Exp(-Time.deltaTime * 7f));
            Vector3 fwd = head.rotation * headAxis;
            Vector3 want = lookPoint - head.position;
            Quaternion target = Quaternion.identity;
            if (want.sqrMagnitude > 1e-4f && lookWeight > 0.001f)
            {
                Quaternion.FromToRotation(fwd, want.normalized).ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                target = Quaternion.AngleAxis(Mathf.Clamp(angle, -MaxLook, MaxLook) * lookWeight, axis);
            }
            lookDelta = Quaternion.Slerp(lookDelta, target, 1f - Mathf.Exp(-Time.deltaTime * 6f));
            head.rotation = lookDelta * head.rotation;
        }

        void OnDestroy()
        {
            if (skin) Destroy(skin);
        }
    }
}
