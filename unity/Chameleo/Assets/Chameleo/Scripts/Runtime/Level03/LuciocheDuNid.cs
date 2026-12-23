using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level03
{
    /// <summary>
    /// La Lucioche du nid (palier 5) : on lui a pris sa lumière, elle attaque tout ce qui bouge. Ronde, visée, piqué. Son ombre ne
    /// se dessine qu'au dernier instant, sauf si Caléa l'a vue venir. Si le dôme de Caléon l'arrête, elle reste longtemps sonnée ; si elle
    /// ne touche que le sol, un court instant. Un caméléon camouflé, ou dans la niche de sa couleur, lui échappe.
    /// Une fois sa lumière rendue, elle se calme et accompagne l'équipe jusqu'au cœur.
    /// </summary>
    public class LuciocheDuNid : MonoBehaviour, IDanger
    {
        public enum Mood { Asleep, Circling, Aiming, Diving, Stunned, Rising, Free }
        const float CircleTime = 4.2f, AimTime = 2.3f, AimFollow = 1.4f, DiveTime = 0.5f, LateMark = 0.95f, RiseTime = 1.1f, LongStun = 7f, ShortStun = 3.4f,
                    Orbit = 4.6f, Height = 4.8f, Knock = 8f, NicheRadius = 1.9f, FallDownHeight = 0.75f;

        public LuciocheRig rig;
        public Transform[] niches = new Transform[4];
        public float impactRadius = 2.1f;
        public Color light_ = new Color(1f, 0.78f, 0.35f);

        public Mood Now { get; private set; } = Mood.Asleep;
        public bool Stunned => Now == Mood.Stunned;
        public bool Foreseen { get; private set; }
        public Vector3 Impact { get; private set; }
        public int Hits { get; private set; }
        public int Blocks { get; private set; }
        public Vector3 Nest { get; set; }
        public float TimeToImpact => Now == Mood.Aiming ? AimTime - since + DiveTime : Now == Mood.Diving ? DiveTime - since : 99f;
        public bool MarkVisible => (Now == Mood.Aiming || Now == Mood.Diving) && (Foreseen || TimeToImpact < LateMark);
        public event Action WokeUp;

        float since, stunFor, angle, foreseenUntil;
        Vector3 from, velocity;
        ChameleonCharacter target;
        Transform ring, fill;
        Material ringMaterial, fillMaterial;
        Light glow;

        // ------------------------------------------------------------------ danger (Caléa, bots)

        public Vector3 DangerPosition => Now == Mood.Aiming || Now == Mood.Diving ? Impact + Vector3.up * 0.2f : transform.position;
        public bool IsDangerActive => isActiveAndEnabled && (Now == Mood.Circling || Now == Mood.Aiming || Now == Mood.Diving);
        public string DangerLabel => "Lucioche";
        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);
        public void Anticipate(float duration, ChameleonCharacter by) { Foreseen = true; foreseenUntil = Time.time + duration; }
        public bool Threatens(Vector3 p, float horizon) => TimeToImpact < horizon && Flat(p - Impact) < impactRadius + 0.6f;

        void Start()
        {
            ring = Disc("Ombre_Cercle", ProceduralMeshes.Ring(0.88f, 1f, 48), out ringMaterial);
            fill = Disc("Ombre_Pleine", ProceduralMeshes.Disc(1f, 40), out fillMaterial);
            glow = new GameObject("Lueur").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.type = LightType.Point;
            glow.range = 7f;
            glow.color = light_;
            glow.shadows = LightShadows.None;
            glow.intensity = 1.2f;
        }

        Transform Disc(string name, Mesh mesh, out Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform.parent, false);
            go.transform.localScale = Vector3.one * impactRadius;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(MaterialLibrary.Unlit(Color.white));
            MaterialLibrary.MakeTransparent(material, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        void OnDestroy()
        {
            if (ringMaterial) Destroy(ringMaterial);
            if (fillMaterial) Destroy(fillMaterial);
        }

        void Enter(Mood m)
        {
            Now = m;
            since = 0f;
            from = transform.position;
        }

        public void Wake() { if (Now == Mood.Asleep) { Enter(Mood.Circling); AudioManager.Play(Sfx.Hiss, transform.position); } }

        /// <summary>Elle se relève (cocon ouvert, bon ou mauvais) sans attendre la fin de son étourdissement.</summary>
        public void Rouse() { if (Now == Mood.Stunned) { rig.Play("take_off", false); Enter(Mood.Rising); WokeUp?.Invoke(); } }

        public void SetFree(bool show)
        {
            Enter(Mood.Free);
            rig.Play(show && rig.Has("freed") ? "freed" : "fly", !show);
            if (!show) return;
            AudioManager.Play(Sfx.Success, transform.position);
            FxFactory.Burst(FxKind.Sparkle, transform.position, light_, 2.4f);
        }

        /// <summary>Camouflé, ou blotti dans la niche de sa couleur : elle ne le voit pas.</summary>
        public bool Hidden(ChameleonCharacter c)
        {
            int i = (int)c.Id;
            return c.IsCamouflaged || i < niches.Length && niches[i] && Flat(c.Feet - niches[i].position) < NicheRadius;
        }

        ChameleonCharacter Prey()
        {
            ChameleonCharacter best = null;
            float bestD = float.MaxValue;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning || c.State != CharacterState.Normal || Hidden(c)) continue;
                float d = Flat(c.Feet - Nest);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        void Update()
        {
            since += Time.deltaTime;
            if (Foreseen && Time.time > foreseenUntil && Now != Mood.Aiming && Now != Mood.Diving) Foreseen = false;
            switch (Now)
            {
                case Mood.Asleep: Fly(Nest + Vector3.up * Height, 3f); break;
                case Mood.Circling: Circle(); break;
                case Mood.Aiming: Aim(); break;
                case Mood.Diving: Dive(); break;
                case Mood.Stunned: if (since >= stunFor) Rouse(); break;
                case Mood.Rising:
                    transform.position = Vector3.Lerp(from, Nest + Vector3.up * Height, Mathf.SmoothStep(0f, 1f, since / RiseTime));
                    if (since >= RiseTime) Enter(Mood.Circling);
                    break;
                case Mood.Free: Accompany(); break;
            }
            Mark();
            if (glow) glow.intensity = Mathf.MoveTowards(glow.intensity, Now == Mood.Free ? 2.6f : Now == Mood.Stunned ? 0.6f : 1.4f, Time.deltaTime * 3f);
        }

        void Fly(Vector3 to, float speed)
        {
            Vector3 before = transform.position;
            transform.position = Vector3.SmoothDamp(before, to, ref velocity, 0.45f, speed * 3f);
            Face(velocity);
        }

        void Face(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.05f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 6f);
        }

        void Circle()
        {
            rig.Play("fly");
            angle += Time.deltaTime * 1.5f;
            Fly(Nest + new Vector3(Mathf.Cos(angle) * Orbit, Height + 0.4f * Mathf.Sin(angle * 2f), Mathf.Sin(angle) * Orbit), 4f);
            if (since < CircleTime) return;
            target = Prey();
            if (!target) { since = CircleTime - 0.6f; return; }                     // personne en vue : elle cherche encore
            Impact = target.Feet;
            Enter(Mood.Aiming);
            rig.Play("lock_on");
            AudioManager.Play(Sfx.Alert, transform.position, 0.8f);
        }

        void Aim()
        {
            if (since < AimFollow && target && !target.IsRespawning && !Hidden(target)) Impact = Grounded(target.Feet);
            Face(Impact - transform.position);
            transform.position = Vector3.Lerp(transform.position, Impact + Vector3.up * (Height + 0.8f) - Flattened(Impact - Nest).normalized * 1.5f, Time.deltaTime * 2f);
            if (since < AimTime) return;
            Enter(Mood.Diving);
            rig.Play("dive", false);
            AudioManager.Play(Sfx.Launch, transform.position);
        }

        static Vector3 Grounded(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var hit, 4f, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? hit.point : p;

        void Dive()
        {
            float k = Mathf.Clamp01(since / DiveTime);
            transform.position = Vector3.Lerp(from, Impact + Vector3.up * FallDownHeight, k * k);
            Face(Impact - from);
            if (k >= 1f) Land();
        }

        void Land()
        {
            bool blocked = false, bitten = false;
            foreach (var pool in ShieldPool.Live.ToArray())
                if (pool != null && pool.Covers(Impact)) { pool.Absorb(Impact); blocked = true; break; }
            if (!blocked)
                foreach (var c in ChameleonCharacter.All.ToArray())
                {
                    if (!c || c.IsRespawning || Flat(c.Feet - Impact) > impactRadius || Hidden(c)) continue;
                    if (c.ReceiveHit(new HitInfo { origin = Impact, source = "Lucioche", knockback = Knock })) { bitten = true; Hits++; } else blocked = true;
                }
            GroupCamera.Shake(0.1f, 0.25f);
            if (bitten && !blocked)
            {
                rig.Play("bite", false);
                Enter(Mood.Rising);
                return;
            }
            // arrêtée net par le dôme, ou plantée dans le sol : à l'équipe de jouer
            if (blocked) Blocks++;
            stunFor = blocked ? LongStun : ShortStun;
            AudioManager.Play(blocked ? Sfx.ShieldBlock : Sfx.Thud, Impact);
            FxFactory.Burst(blocked ? FxKind.ShieldPop : FxKind.Dust, Impact + Vector3.up * 0.5f, blocked ? Level01.PowerColors.Vert : new Color(0.8f, 0.7f, 0.55f), 1.8f);
            rig.Play(blocked ? "hit" : "stuck", !blocked);
            stuckLoopAt = blocked ? rig.Length("hit") : -1f;
            Enter(Mood.Stunned);
        }

        float stuckLoopAt = -1f;

        void LateUpdate()
        {
            if (Now == Mood.Stunned && stuckLoopAt >= 0f && since >= stuckLoopAt) { stuckLoopAt = -1f; rig.Play("stuck"); }
            if (Now == Mood.Free && rig.Playing == "freed" && since > rig.Length("freed")) rig.Play("fly");
        }

        void Mark()
        {
            bool on = MarkVisible;
            if (ring.gameObject.activeSelf != on) { ring.gameObject.SetActive(on); fill.gameObject.SetActive(on); }
            if (!on) return;
            bool now = TimeToImpact < LateMark;
            Color c = now ? new Color(1f, 0.16f, 0.24f) : Level01.PowerColors.Bleu;
            ring.position = Impact + Vector3.up * 0.06f;
            fill.position = Impact + Vector3.up * 0.05f;
            fill.localScale = Vector3.one * impactRadius * Mathf.Clamp01(1f - TimeToImpact / (AimTime + DiveTime));
            ringMaterial.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.7f + 0.25f * Mathf.Sin(Time.time * (now ? 20f : 6f))));
            fillMaterial.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.3f));
        }

        /// <summary>Libre : elle vole devant l'équipe, puis tourne autour du cœur pendant la finale.</summary>
        void Accompany()
        {
            if (since < 1.2f) return;
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            if (zone is Level02.RainbowFinale finale && finale.FinaleStarted && finale.source)
            {
                angle += Time.deltaTime * 1.3f;
                Fly(finale.source.position + new Vector3(Mathf.Cos(angle) * 4.2f, 3.4f + Mathf.Sin(angle * 1.7f) * 0.6f, Mathf.Sin(angle) * 4.2f), 7f);
                return;
            }
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var c in ChameleonCharacter.All) if (c && !c.IsRespawning) { sum += c.Feet; n++; }
            if (n == 0) return;
            angle += Time.deltaTime;
            Fly(sum / n + new Vector3(Mathf.Sin(angle * 0.8f) * 2.4f, 3.1f + 0.3f * Mathf.Sin(angle * 2f), 3.2f), 5f);
        }

        static Vector3 Flattened(Vector3 v) { v.y = 0f; return v; }
        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
