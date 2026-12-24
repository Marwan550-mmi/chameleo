using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.AR
{
    /// <summary>
    /// Un joueur vu par les autres : son caméléon (modèle et animations de l'aventure) posé sur le sol réel, à l'endroit exact du téléphone
    /// adverse, à une taille qui couvre la personne. Position interpolée, jamais de saut.
    /// </summary>
    public class ChameleonAvatar : MonoBehaviour
    {
        const float ClearIn = 2.4f, ClearOut = 2.8f;                  // m : un équipier plus proche ne garde que son contour, sinon il bouche la vue
        const float Delay = 0.13f;                                    // s : on affiche un peu dans le passé, entre deux états reçus

        struct Shot { public float t; public Vector3 p, f; }

        readonly List<Shot> shots = new List<Shot>();
        Transform body, model, rootBone;
        Vector3 rootRest;
        Animation anim;
        Renderer[] skins;
        Material[] normal;
        Material camo, silhouette, outline;
        GameObject shield, held, ring, blob;
        Material shieldMat;
        string clip;
        float oneShotUntil, seenAt = -9f, unit = 1f, height = 1.2f, pop;
        int look = -1;
        Vector3 lastPos;
        float speed;

        public int Id { get; private set; }
        public int CharIndex { get; private set; }
        public PlayerState State { get; private set; }
        public Color Color => Cast.Colors[CharIndex];
        public bool Visible { get; private set; }
        public Vector3 Mouth => transform.position + transform.up * (height * 0.68f) + transform.forward * (0.22f * height);
        public Vector3 Chest => transform.position + transform.up * (height * 0.5f);
        public float Height => height;

        public void Init(int id, int character)
        {
            Id = id;
            CharIndex = character;
            var a = ARAssets.Get;
            body = new GameObject("Corps").transform;
            body.SetParent(transform, false);
            model = Instantiate(a.models[character], body).transform;
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            skins = model.GetComponentsInChildren<Renderer>();
            foreach (var r in skins) r.sharedMaterial = a.skins[character];
            normal = new Material[skins.Length];
            for (int i = 0; i < skins.Length; i++) normal[i] = skins[i].sharedMaterial;
            anim = model.GetComponentInChildren<Animation>();
            Fit();
            foreach (var t in model.GetComponentsInChildren<Transform>()) if (t.name == "Bone_000") rootBone = t;
            if (rootBone) rootRest = body.InverseTransformPoint(rootBone.position);
            if (anim) foreach (AnimationState s in anim) s.wrapMode = s.name == "Idle" || s.name == "Walk" || s.name == "Camouflage" || s.name == "Dance" ? WrapMode.Loop : WrapMode.ClampForever;
            Play("Idle", 0f);

            camo = ArFx.Glow(new Color(0.7f, 1f, 0.9f, 0.28f), 1f);
            silhouette = ArFx.Glow(Color.white, 0.75f, true);
            outline = ArFx.Glow(Ui.A(Color, 0.75f), 1f);
            shieldMat = ArFx.Glow(new Color(0.55f, 1f, 0.75f, 0.85f), 1f);
            shield = ArFx.Shape("Bouclier", ArFx.Sphere, shieldMat, transform);
            held = ArFx.Shape("Entrave", ArFx.Ring(0.8f), ArFx.Glow(new Color(1f, 0.42f, 0.58f, 0.9f)), transform);
            ring = ArFx.Shape("Anneau", ArFx.Ring(0.86f), ArFx.Glow(Color.white), transform);
            blob = ArFx.Shape("Contact", ArFx.Ring(0f), ArFx.Glow(new Color(0f, 0.03f, 0.03f, 0.4f)), transform);
            blob.transform.localPosition = Vector3.up * 0.004f;
            blob.transform.localScale = Vector3.one * 0.3f;
            ring.transform.localPosition = Vector3.up * 0.008f;
            ring.transform.localScale = Vector3.one * 0.46f;
            shield.SetActive(false);
            held.SetActive(false);
        }

        /// <summary>Met le modèle à 1 m de haut, pieds au sol, centré (même méthode que CharacterVisual dans l'aventure).</summary>
        void Fit()
        {
            Bounds Measure()
            {
                bool any = false;
                var b = new Bounds();
                foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var m = new Mesh();
                    s.BakeMesh(m, true);
                    foreach (var v in m.vertices)
                    {
                        var w = body.InverseTransformPoint(s.transform.position + s.transform.rotation * v);
                        if (any) b.Encapsulate(w); else { b = new Bounds(w, Vector3.zero); any = true; }
                    }
                    Destroy(m);
                }
                return b;
            }
            var size = Measure();
            if (size.size.y < 0.01f) return;
            model.localScale *= 1f / size.size.y;
            size = Measure();
            model.localPosition -= new Vector3(size.center.x, size.min.y, size.center.z);
        }

        /// <summary>Un équipier : à moins de quelques mètres, on voit à travers lui.</summary>
        public bool Mate { get; set; }
        public bool SeeThrough { get; private set; }

        public void SetTeam(Color c) => ring.GetComponent<Renderer>().sharedMaterial.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.9f));

        public void Push(PlayerState s, float time)
        {
            State = s;
            if (s.hid) return;
            if (Time.time - seenAt > 0.5f) shots.Clear();                    // il réapparaît de derrière un mur : pas de glissade depuis l'ancien endroit
            seenAt = Time.time;
            shots.Add(new Shot { t = time, p = s.p, f = s.f });
            if (shots.Count > 20) shots.RemoveAt(0);
        }

        /// <summary>Place l'avatar à l'heure serveur donnée. floor : hauteur du sol dans le repère commun.</summary>
        public void Tick(float serverTime, float floor)
        {
            Visible = State != null && shots.Count > 0 && !State.hid && Time.time - seenAt < 1.5f;
            body.gameObject.SetActive(Visible);
            ring.SetActive(Visible);
            blob.SetActive(Visible && State != null && !State.camo);
            shield.SetActive(Visible && State.shield);
            held.SetActive(Visible && State.held);
            if (!Visible) return;

            float t = serverTime - Delay;
            int i = shots.Count - 1;
            while (i > 0 && shots[i - 1].t > t) i--;
            Shot b = shots[i], a = shots[Mathf.Max(0, i - 1)];
            float k = b.t > a.t ? Mathf.Clamp01((t - a.t) / (b.t - a.t)) : 1f;
            Vector3 p = Vector3.Lerp(a.p, b.p, k), f = Vector3.Slerp(a.f, b.f, k);
            height = Mathf.Lerp(height, Mathf.Clamp(p.y - floor + 0.42f, 1.1f, 1.9f), 0.08f);         // le téléphone est tenu devant la poitrine : la tête dépasse d'environ 40 cm
            transform.localPosition = new Vector3(p.x, floor, p.z);
            f.y = 0f;
            if (f.sqrMagnitude > 0.01f) transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.LookRotation(f), 1f - Mathf.Exp(-12f * Time.deltaTime));
            speed = Mathf.Lerp(speed, Vector3.Distance(transform.localPosition, lastPos) / Mathf.Max(Time.deltaTime, 1e-4f), 0.1f);
            lastPos = transform.localPosition;

            pop = Mathf.MoveTowards(pop, 0f, Time.deltaTime * 1.4f);
            float down = State.alive ? 1f : 0.35f;
            unit = Mathf.Lerp(unit, down, 1f - Mathf.Exp(-9f * Time.deltaTime));
            body.localScale = new Vector3(1f - pop * 0.5f, 1f + pop, 1f - pop * 0.5f) * (height * unit);
            shield.transform.localPosition = Vector3.up * (height * 0.5f);
            shield.transform.localScale = Vector3.one * (height * 1.25f + Mathf.Sin(Time.time * 9f) * 0.02f);
            held.transform.localPosition = Vector3.up * (height * (0.45f + 0.25f * Mathf.Sin(Time.time * 6f)));
            held.transform.localScale = Vector3.one * (0.42f + 0.04f * Mathf.Sin(Time.time * 11f));

            bool blink = State.safe && Mathf.Repeat(Time.time * 8f, 1f) < 0.4f;
            var cam = Camera.main;                                            // trop près de l'objectif : il boucherait l'écran
            float away = cam ? new Vector2(cam.transform.position.x - transform.position.x, cam.transform.position.z - transform.position.z).magnitude : 9f;
            bool near = away < 0.7f;
            SeeThrough = Mate && away < (SeeThrough ? ClearOut : ClearIn);                 // deux seuils : pas de clignotement à la limite
            SetLook(State.camo ? 1 : SeeThrough ? 2 : 0);
            foreach (var r in skins) r.enabled = !blink && !near;
            if (Time.time < oneShotUntil) return;
            Play(!State.alive ? "Crouch" : State.camo ? "Camouflage" : speed > 0.2f ? "Walk" : "Idle", 0.18f);
            if (anim && clip == "Walk" && anim["Walk"]) anim["Walk"].speed = Mathf.Clamp(speed / 0.8f, 0.5f, 2.2f);
        }

        void LateUpdate()
        {
            if (!rootBone || !Visible) return;                                // pas de dérive horizontale des clips
            Vector3 c = body.InverseTransformPoint(rootBone.position);
            c.x = rootRest.x; c.z = rootRest.z;
            rootBone.position = body.TransformPoint(c);
        }

        void SetLook(int l)
        {
            if (look == l) return;
            look = l;
            for (int i = 0; i < skins.Length; i++) skins[i].sharedMaterial = l == 1 ? camo : l == 2 ? outline : normal[i];
        }

        bool Has(string c) => anim && anim[c] != null;
        void Play(string c, float fade)
        {
            if (!Has(c)) c = "Idle";
            if (!Has(c) || clip == c) return;
            clip = c;
            if (fade <= 0f) anim.Play(c); else anim.CrossFade(c, fade);
        }

        public void OneShot(string c, float max = 0.8f)
        {
            pop = 0.14f;
            if (!Has(c)) return;
            clip = c;
            anim[c].time = 0f;
            anim.CrossFade(c, 0.07f);
            oneShotUntil = Time.time + Mathf.Min(anim[c].length, max);
        }

        /// <summary>Silhouette visible à travers les murs (scan, Prisme) : une copie figée du corps à la position révélée.</summary>
        public GameObject MakeGhost(Transform parent)
        {
            var root = new GameObject("Silhouette");
            root.transform.SetParent(parent, false);
            foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = new Mesh();
                s.BakeMesh(m, true);
                var c = new Color[m.vertexCount];
                for (int i = 0; i < c.Length; i++) c[i] = Color.white;
                m.colors = c;
                var g = ArFx.Shape("Corps", m, silhouette, root.transform);
                // BakeMesh garde l'échelle : on ne reprend que la place et l'orientation, ramenées à un corps de 1 m
                var rel = Quaternion.Inverse(body.rotation);
                float k = 1f / Mathf.Max(0.01f, body.lossyScale.y);
                g.transform.localPosition = rel * (s.transform.position - body.position) * k;
                g.transform.localRotation = rel * s.transform.rotation;
                g.transform.localScale = Vector3.one * k;
            }
            return root;
        }
        public void TintGhost(Color c) => silhouette.SetColor("_BaseColor", c);
    }
}
