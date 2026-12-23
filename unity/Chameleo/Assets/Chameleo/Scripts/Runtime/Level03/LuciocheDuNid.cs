using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level03
{
    /// <summary>
    /// La Lucioche du nid (palier 5). Elle ne fait qu'une chose : foncer au sol. Un cercle rouge, visible de tous dès le début, montre où elle
    /// va tomber ; il suit un instant sa cible, puis se fige assez longtemps pour en sortir. Touché, on est repoussé, rien de plus.
    /// Une fois calmée, elle accompagne l'équipe jusqu'au cœur.
    /// </summary>
    public class LuciocheDuNid : MonoBehaviour, IDanger
    {
        public enum Mood { Asleep, Circling, Aiming, Diving, Landed, Rising, Free }
        const float CircleTime = 2.6f, AimTime = 2.6f, FollowTime = 1f, DiveTime = 0.5f, LandedTime = 1f, RiseTime = 1.1f,
                    Orbit = 4.6f, Height = 4.8f, Knock = 7f, LandHeight = 0.75f, LowestInView = 1.6f;
        static readonly Color Danger = new Color(1f, 0.12f, 0.18f);

        public LuciocheRig rig;
        public float impactRadius = 2.1f;
        public Color light_ = new Color(1f, 0.78f, 0.35f);

        public Mood Now { get; private set; } = Mood.Asleep;
        public Vector3 Impact { get; private set; }
        /// <summary>Piqués terminés, et parmi eux ceux qui n'ont touché personne.</summary>
        public int Dives { get; private set; }
        public int Dodged { get; private set; }
        public int Hits { get; private set; }
        /// <summary>Point autour duquel elle tourne entre deux piqués.</summary>
        public Vector3 Nest { get; set; }
        public float TimeToImpact => Now == Mood.Aiming ? AimTime - since + DiveTime : Now == Mood.Diving ? DiveTime - since : 99f;
        /// <summary>Le cercle rouge est au sol : toute la visée et tout le piqué.</summary>
        public bool MarkVisible => Now == Mood.Aiming || Now == Mood.Diving;
        /// <summary>Le cercle ne bouge plus : c'est là qu'elle tombera.</summary>
        public bool Frozen => Now == Mood.Diving || Now == Mood.Aiming && since >= FollowTime;

        float since, angle;
        Vector3 from, velocity;
        ChameleonCharacter target;
        Transform ring, fill;
        Material ringMaterial, fillMaterial;
        Light glow;

        // ------------------------------------------------------------------ danger (pouvoirs, bots)

        public Vector3 DangerPosition => MarkVisible ? Impact + Vector3.up * 0.2f : transform.position;
        public bool IsDangerActive => isActiveAndEnabled && MarkVisible;
        public string DangerLabel => "Lucioche";
        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);
        public void Anticipate(float duration, ChameleonCharacter by) { }              // rien de caché : tout le monde voit déjà le cercle
        public bool Threatens(Vector3 p, float horizon) => TimeToImpact < horizon && Flat(p - Impact) < impactRadius + 0.6f;

        void Start()
        {
            ring = Disc("Cercle_Rouge", ProceduralMeshes.Ring(0.86f, 1f, 48), out ringMaterial);
            fill = Disc("Cercle_Compte", ProceduralMeshes.Disc(1f, 40), out fillMaterial);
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

        /// <summary>Calmée : elle ne pique plus et suit l'équipe.</summary>
        public void SetFree(bool show)
        {
            Enter(Mood.Free);
            rig.Play(show && rig.Has("freed") ? "freed" : "fly", !show);
            if (!show) return;
            AudioManager.Play(Sfx.Success, transform.position);
            FxFactory.Burst(FxKind.Sparkle, transform.position, light_, 2.4f);
        }

        /// <summary>Chacun son tour : le plus proche du nid, mais jamais deux fois de suite le même.</summary>
        ChameleonCharacter NextTarget()
        {
            ChameleonCharacter best = null;
            float bestD = float.MaxValue;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning) continue;
                float d = Flat(c.Feet - Nest) + (c == target ? 1000f : 0f);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        void Update()
        {
            since += Time.deltaTime;
            switch (Now)
            {
                case Mood.Asleep: Fly(Nest + Vector3.up * Height, 3f); break;
                case Mood.Circling: Circle(); break;
                case Mood.Aiming: Aim(); break;
                case Mood.Diving: Dive(); break;
                case Mood.Landed: if (since >= LandedTime) { rig.Play("take_off", false); Enter(Mood.Rising); } break;
                case Mood.Rising:
                    transform.position = Vector3.Lerp(from, Nest + Vector3.up * Height, Mathf.SmoothStep(0f, 1f, since / RiseTime));
                    if (since >= RiseTime) Enter(Mood.Circling);
                    break;
                case Mood.Free: Accompany(); break;
            }
            Mark();
            if (glow) glow.intensity = Mathf.MoveTowards(glow.intensity, Now == Mood.Free ? 2.6f : 1.4f, Time.deltaTime * 3f);
        }

        void Fly(Vector3 to, float speed)
        {
            transform.position = Vector3.SmoothDamp(transform.position, to, ref velocity, 0.45f, speed * 3f);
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
            target = NextTarget();
            if (!target) return;
            Impact = Aimed(target.Feet);
            Enter(Mood.Aiming);
            rig.Play("lock_on");
            AudioManager.Play(Sfx.Alert, transform.position, 0.8f);
        }

        void Aim()
        {
            if (since < FollowTime && target && !target.IsRespawning) Impact = Aimed(target.Feet);
            Face(Impact - transform.position);
            transform.position = Vector3.Lerp(transform.position, Impact + Vector3.up * (Height + 0.8f) + Vector3.forward * 1.5f, Time.deltaTime * 2f);
            if (since < AimTime) return;
            Enter(Mood.Diving);
            rig.Play("dive", false);
            AudioManager.Play(Sfx.Launch, transform.position);
        }

        /// <summary>Jamais si bas dans l'image que les portraits cacheraient le cercle.</summary>
        static Vector3 Aimed(Vector3 p)
        {
            if (GroupCamera.Main) p.z = Mathf.Max(p.z, GroupCamera.Main.Focus.z - LowestInView);
            return Grounded(p);
        }

        static Vector3 Grounded(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var hit, 4f, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? hit.point : p;

        void Dive()
        {
            float k = Mathf.Clamp01(since / DiveTime);
            transform.position = Vector3.Lerp(from, Impact + Vector3.up * LandHeight, k * k);
            Face(Impact - from);
            if (k >= 1f) Land();
        }

        void Land()
        {
            bool touched = false;
            foreach (var c in ChameleonCharacter.All.ToArray())
            {
                if (!c || c.IsRespawning || Flat(c.Feet - Impact) > impactRadius) continue;
                if (c.ReceiveHit(new HitInfo { origin = Impact, source = "Lucioche", knockback = Knock })) { touched = true; Hits++; }
            }
            Dives++;
            if (!touched) Dodged++;
            GroupCamera.Shake(0.08f, 0.22f);
            AudioManager.Play(Sfx.Thud, Impact);
            FxFactory.Burst(FxKind.Dust, Impact + Vector3.up * 0.3f, new Color(0.7f, 0.6f, 0.5f), 1.8f);
            rig.Play(touched ? "bite" : "stuck", !touched);
            Enter(Mood.Landed);
        }

        void LateUpdate()
        {
            if (Now == Mood.Free && rig.Playing == "freed" && since > rig.Length("freed")) rig.Play("fly");
        }

        void Mark()
        {
            bool on = MarkVisible;
            if (ring.gameObject.activeSelf != on) { ring.gameObject.SetActive(on); fill.gameObject.SetActive(on); }
            if (!on) return;
            ring.position = Impact + Vector3.up * 0.07f;
            fill.position = Impact + Vector3.up * 0.055f;
            // il se remplit jusqu'au choc ; figé, il bat plus vite
            fill.localScale = Vector3.one * impactRadius * Mathf.Clamp01(1f - TimeToImpact / (AimTime + DiveTime));
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * (Frozen ? 16f : 5f));
            ringMaterial.SetColor("_BaseColor", new Color(Danger.r, Danger.g, Danger.b, 0.8f + 0.2f * beat));
            fillMaterial.SetColor("_BaseColor", new Color(Danger.r, Danger.g, Danger.b, Frozen ? 0.5f : 0.38f));
        }

        /// <summary>Calmée : elle vole devant l'équipe, puis tourne autour du cœur pendant la finale.</summary>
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
            if (zone is Palier6PontPierre)                                             // à côté du pont : elle ne cache ni les trous ni l'équipe
            {
                Fly(sum / n + new Vector3(6.2f, 2f + 0.3f * Mathf.Sin(angle * 2f), 1.5f), 5f);
                return;
            }
            Fly(sum / n + new Vector3(Mathf.Sin(angle * 0.8f) * 2.4f, 3.1f + 0.3f * Mathf.Sin(angle * 2f), 3.2f), 5f);
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
