using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Chardon-canon du palier 3 : il gonfle (avertissement), crache un éventail d'épines en travers de la grande branche, puis se repose.
    /// Une coquille arrête les épines ; le dôme de Caléon aussi, au prix d'un seul coup par salve. Repéré par la Vigilance de Caléa, il
    /// hésite : l'accalmie en cours dure plus longtemps, et un anneau bleu à sa gueule se vide jusqu'à la prochaine salve.
    /// </summary>
    public class Chardon : MonoBehaviour, IDanger, ISelfAnnounced
    {
        public enum Phase { Rest, Charge, Fire }
        public Transform thorn, muzzle;
        public Transform[] shelters = Array.Empty<Transform>();
        public Renderer[] glow = Array.Empty<Renderer>();
        [Tooltip("Tronçon de branche balayé (z du monde)")] public float fromZ, toZ;
        [Tooltip("Repères de la branche, pour viser à hauteur de caméléon")] public Transform[] bough = Array.Empty<Transform>();
        public float rest = 3.4f, charge = 1.7f, fire = 1.3f, delay;

        const int Thorns = 9;
        const float Speed = 17f, HitRadius = 0.6f, ShelterHalf = 2.1f, ShelterFront = 2.4f, ShelterTop = 2.6f, Aim = 0.75f, Knock = 6.5f, Life = 1.6f;

        /// <summary>Quelqu'un est à sa portée : il tire. Sinon il dort.</summary>
        public bool Alert { get; set; }
        public bool Bloomed { get; private set; }
        public Phase Current { get; private set; }
        public float PhaseLeft => phaseEnd - Time.time;
        public Vector3 DangerPosition => muzzle.position;
        public bool IsDangerActive => Alert && !Bloomed && isActiveAndEnabled;
        public string DangerLabel => "Chardon";

        class Shot { public Transform t; public Vector3 v; public float dies; public bool live; }
        readonly List<Shot> shots = new List<Shot>();
        readonly HashSet<ShieldPool> spent = new HashSet<ShieldPool>();
        readonly HashSet<ChameleonCharacter> struck = new HashSet<ChameleonCharacter>();
        float phaseEnd;
        int fired;
        Vector3 size;

        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);

        void Awake()
        {
            size = transform.localScale;
            for (int i = 0; i < Thorns; i++)
            {
                var t = Instantiate(thorn, transform.parent);
                t.name = "Epine";
                t.gameObject.SetActive(false);
                shots.Add(new Shot { t = t });
            }
        }

        const float Hesitation = 1.8f, RingSize = 1.5f;
        float foreseenUntil = -1f;
        bool hesitated;
        Transform clock;
        Material clockSkin;
        /// <summary>L'équipe lit son rythme (Vigilance en cours).</summary>
        public bool Foreseen => Time.time < foreseenUntil;

        public void Anticipate(float duration, ChameleonCharacter by)
        {
            foreseenUntil = Time.time + duration;
            if (Current == Phase.Fire || hesitated) return;                 // une seule hésitation par salve : la Vigilance ne l'endort pas
            hesitated = true;
            phaseEnd += Hesitation;
        }

        /// <summary>L'anneau se referme sur la gueule : plein, on court ; vide, il tire.</summary>
        void ShowClock()
        {
            bool on = Foreseen && Alert && !Bloomed && Current != Phase.Fire;
            if (!on && !clock) return;
            if (!clock)
            {
                clock = new GameObject("Rythme_Vu", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                clock.SetParent(transform.parent, false);
                clock.GetComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.82f, 1f, 48);
                clockSkin = new Material(MaterialLibrary.Unlit(Cue.Calea));
                MaterialLibrary.MakeTransparent(clockSkin, false);
                var r = clock.GetComponent<MeshRenderer>();
                r.sharedMaterial = clockSkin;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            clock.gameObject.SetActive(on);
            var cam = Camera.main;
            if (!on || !cam) return;
            float left = Mathf.Clamp01((PhaseLeft + (Current == Phase.Rest ? charge : 0f)) / (rest + charge + Hesitation));
            Vector3 toEye = (cam.transform.position - muzzle.position).normalized;
            clock.SetPositionAndRotation(muzzle.position + toEye * 1.2f, Quaternion.FromToRotation(Vector3.up, toEye));
            clock.localScale = Vector3.one * Mathf.Lerp(0.25f, RingSize, left);
            clockSkin.SetColor("_BaseColor", Color.Lerp(Cue.Danger, Cue.Calea, Mathf.InverseLerp(0.1f, 0.35f, left)));
        }

        void OnDestroy() { if (clockSkin) Destroy(clockSkin); }

        public bool Threatens(Vector3 p, float horizon)
        {
            if (!IsDangerActive || Current == Phase.Rest || p.z < fromZ - 1f || p.z > toZ + 1f || Sheltered(p)) return false;
            return Current == Phase.Fire || PhaseLeft < horizon * 0.6f;
        }

        public bool Sheltered(Vector3 p)
        {
            foreach (var s in shelters) if (Mathf.Abs(p.z - s.position.z) < ShelterHalf && p.x < s.position.x + ShelterFront) return true;
            return false;
        }

        public void Bloom()
        {
            Bloomed = true;
            foreach (var s in shots) Kill(s);
        }

        void Update()
        {
            foreach (var s in shots) Fly(s);
            ShowClock();
            if (Bloomed) return;
            if (!Alert) { phaseEnd = Time.time + delay; Current = Phase.Rest; return; }
            if (Time.time >= phaseEnd) Next();
            float swell = Current == Phase.Charge ? 1f - Mathf.Clamp01(PhaseLeft / charge) : 0f;
            transform.localScale = size * (1f + 0.16f * swell + (Current == Phase.Fire ? 0.05f * Mathf.Sin(Time.time * 40f) : 0f));
            Cue.Glow(glow, Cue.Danger * (0.85f * swell * (0.6f + 0.4f * Mathf.Sin(Time.time * 18f))));
            if (Current != Phase.Fire) return;
            while (fired < Thorns && 1f - PhaseLeft / fire > fired / (float)Thorns) Shoot(fired++);
        }

        void Next()
        {
            Current = Current == Phase.Rest ? Phase.Charge : Current == Phase.Charge ? Phase.Fire : Phase.Rest;
            phaseEnd = Time.time + (Current == Phase.Rest ? rest : Current == Phase.Charge ? charge : fire);
            if (Current == Phase.Charge) AudioManager.Play(Sfx.Charge, muzzle.position, 0.6f);
            if (Current != Phase.Fire) return;
            hesitated = false;
            fired = 0;
            spent.Clear();
            struck.Clear();
            AudioManager.Play(Sfx.Hiss, muzzle.position, 0.7f);
        }

        Vector3 BoughAt(float z)
        {
            for (int i = 0; i < bough.Length - 1; i++)
            {
                Vector3 a = bough[i].position, b = bough[i + 1].position;
                if (z >= a.z && z <= b.z) return Vector3.Lerp(a, b, Mathf.InverseLerp(a.z, b.z, z));
            }
            return z < bough[0].position.z ? bough[0].position : bough[bough.Length - 1].position;
        }

        /// <summary>Balayage entrelacé de tout le tronçon : aucun trou à deviner, il faut un abri ou le dôme.</summary>
        void Shoot(int i)
        {
            float z = Mathf.Lerp(fromZ + 0.5f, toZ - 0.5f, (i * 4 % Thorns) / (Thorns - 1f));
            Vector3 aim = BoughAt(z) + Vector3.up * Aim;
            aim.z = z;
            var s = shots[i];
            s.t.position = muzzle.position;
            s.v = (aim - muzzle.position).normalized * Speed;
            s.t.rotation = Quaternion.FromToRotation(Vector3.left, s.v.normalized) * thorn.rotation;
            s.dies = Time.time + Life;
            s.live = true;
            s.t.gameObject.SetActive(true);
        }

        void Fly(Shot s)
        {
            if (!s.live) return;
            Vector3 p = s.t.position += s.v * Time.deltaTime;
            if (Time.time > s.dies) { Kill(s); return; }
            foreach (var sh in shelters)
                if (Mathf.Abs(p.z - sh.position.z) < ShelterHalf && p.x < sh.position.x + ShelterFront && p.y < sh.position.y + ShelterTop)
                { FxFactory.Burst(FxKind.Leaves, p, new Color(0.8f, 0.7f, 0.3f), 0.5f); Kill(s); return; }
            foreach (var pool in ShieldPool.Live)
            {
                if (pool == null || !pool.Covers(p)) continue;
                FxFactory.Burst(FxKind.ShieldPop, p, Cue.Caleon, 0.4f);
                Kill(s);
                if (spent.Add(pool)) pool.Absorb(p);
                return;
            }
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning || (c.Center - p).sqrMagnitude > HitRadius * HitRadius || !struck.Add(c)) continue;
                c.ReceiveHit(new HitInfo { origin = c.Feet + Vector3.forward, source = "épines", knockback = Knock });     // repoussé vers l'abri, jamais dans le vide
                Kill(s);
                return;
            }
        }

        static void Kill(Shot s)
        {
            s.live = false;
            if (s.t) s.t.gameObject.SetActive(false);
        }
    }
}
