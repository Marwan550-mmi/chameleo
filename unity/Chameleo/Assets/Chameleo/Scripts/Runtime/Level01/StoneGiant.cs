using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Gardien de pierre géant du palier 7 (map 1, décembre 2026) : endormi, il ferme le passage vers le pont (tas de pierre sombre,
    /// fissures rouges qui respirent, « z » qui montent de sa tête). Réveillé par le mécanisme, il s'anime en un peu plus de deux
    /// secondes sans jamais figer les commandes : fissures qui s'embrasent de bas en haut, yeux qui s'ouvrent, il se redresse en
    /// lâchant poussière et mousse, frappe le sol. Éveillé, il lance des rochers (tir de <see cref="StoneGuardian"/>, bras armé
    /// derrière la tête pendant la charge). Apaisé, ses yeux passent du rouge à l'or, il se lève, s'écarte en deux pas lourds et
    /// s'agenouille au bord du chemin : le passage est libre.
    /// </summary>
    public partial class StoneGiant : MonoBehaviour
    {
        public enum Mood { Asleep, Waking, Awake, Calming, Calm }

        const float WakeTime = 2.4f, StandTime = 1.1f, WalkTime = 2.2f, BowTime = 1.1f, SnoreEvery = 1.5f, SnoreLife = 2.6f, SwingTime = 0.7f;
        const float MaxLookYaw = 55f, CameraBias = 0.35f;
        static readonly Color Red = new Color(1f, 0.16f, 0.07f), Gold = new Color(1f, 0.74f, 0.3f), Dust = new Color(0.62f, 0.58f, 0.55f);

        [Tooltip("Tir de rochers (réduit au silence tant qu'il dort ou une fois apaisé)")] public StoneGuardian guardian;
        [Tooltip("Mur qui ferme le passage tant qu'il dort ou se bat")] public Collider blockWall;
        [Tooltip("Son corps, solide, une fois écarté")] public Collider calmBody;
        [Tooltip("Où il s'agenouille une fois apaisé (au sol)")] public Vector3 calmSpot;
        [Tooltip("Direction qu'il regarde une fois apaisé")] public Vector3 calmFacing = Vector3.right;
        public float size = 1f;
        [Tooltip("Plus de « z » (la combinaison est affichée au-dessus de lui)")] public bool quietSnores;

        public Mood State { get; private set; } = Mood.Asleep;
        public event Action WokeUp, Calmed;
        public Transform Core => parts != null ? parts[(int)P.Torso] : transform;
        public Transform Muzzle => parts != null ? parts[(int)P.FistR] : transform;
        public Vector3 HeadPosition => parts != null ? parts[(int)P.Head].position : transform.position + Vector3.up * 3f;
        /// <summary>Le passage n'est plus fermé (il s'écarte ou s'est écarté).</summary>
        public bool PassageOpen => State == Mood.Calm || State == Mood.Calming && blockWall && !blockWall.enabled;
        /// <summary>0 : yeux fermés ; 1 : grands ouverts (tests).</summary>
        public float EyesOpen => eyesOpen;

        readonly List<Material> owned = new List<Material>();
        Pose sleepPose, awakePose, standPose, bowPose, target;
        readonly Pose from = new Pose(), cur = new Pose(), arm = new Pose();
        float blend = 1f, blendTime = 1f, moodAt, eyesOpen, calm, lookYaw, swingAt = -9f, nextSnore;
        readonly float[] crackLevel = new float[3];
        readonly float[] snoreAt = { -9f, -9f, -9f };
        int snoreIndex, wakeBeat, walkBeat;
        Vector3 sleepSpot, eyeScale;
        Quaternion sleepRot;

        void Awake()
        {
            BuildBody();
            sleepPose = Solve(SleepSkeleton);
            awakePose = Solve(AwakeSkeleton);
            standPose = Solve(StandSkeleton);
            bowPose = Solve(BowSkeleton);
            Copy(sleepPose, cur);
            target = sleepPose;
            sleepSpot = transform.position;
            sleepRot = transform.rotation;
            eyeScale = eyes[0].localScale;
            if (calmBody) calmBody.enabled = false;
            if (guardian)
            {
                guardian.muzzle = Muzzle;
                guardian.Silenced = true;
                guardian.Fired += () => swingAt = Time.time;
            }
            Apply(0f);
        }

        void OnDestroy()
        {
            foreach (var m in owned) if (m) Destroy(m);
        }

        /// <summary>Le mécanisme l'a réveillé : il se dresse puis attaque.</summary>
        public void Wake()
        {
            if (State != Mood.Asleep) return;
            Enter(Mood.Waking);
            wakeBeat = 0;
        }

        /// <summary>Le dôme a arrêté ses rochers : il s'apaise et s'écarte.</summary>
        public void Calm()
        {
            if (State != Mood.Awake && State != Mood.Waking) return;
            if (guardian) guardian.Silenced = true;
            Enter(Mood.Calming);
            walkBeat = 0;
            SetTarget(standPose, StandTime);
            FxFactory.Burst(FxKind.Sparkle, Core.position + transform.forward * size, Gold, 1.6f);
            AudioManager.Play(Sfx.Ring, Core.position);
        }

        /// <summary>Reprise directe (fin de palier forcée, point de contrôle) : déjà écarté et agenouillé.</summary>
        public void SnapCalm()
        {
            if (guardian) guardian.Silenced = true;
            transform.SetPositionAndRotation(calmSpot, Quaternion.LookRotation(Flat(calmFacing)));
            Copy(bowPose, cur);
            target = bowPose;
            blend = 1f;
            eyesOpen = calm = 1f;
            if (blockWall) blockWall.enabled = false;
            if (calmBody) calmBody.enabled = true;
            State = Mood.Calm;
            moodAt = Time.time;
        }

        void Enter(Mood m)
        {
            State = m;
            moodAt = Time.time;
        }

        void SetTarget(Pose p, float time)
        {
            Copy(cur, from);
            target = p;
            blend = 0f;
            blendTime = Mathf.Max(0.05f, time);
        }

        static void Copy(Pose a, Pose b)
        {
            Array.Copy(a.pos, b.pos, PartCount);
            Array.Copy(a.rot, b.rot, PartCount);
            Array.Copy(a.len, b.len, PartCount);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        void Update()
        {
            float t = Time.time - moodAt, dt = Time.deltaTime;
            switch (State)
            {
                case Mood.Asleep: Sleeping(); break;
                case Mood.Waking: Waking(t); break;
                case Mood.Awake: Awakened(); break;
                case Mood.Calming: Calming(t); break;
                case Mood.Calm: Lights(0.55f, 1f); break;
            }
            blend = Mathf.Min(1f, blend + dt / blendTime);
            float k = Mathf.SmoothStep(0f, 1f, blend);
            for (int i = 0; i < PartCount; i++)
            {
                cur.pos[i] = Vector3.Lerp(from.pos[i], target.pos[i], k);
                cur.rot[i] = Quaternion.Slerp(from.rot[i], target.rot[i], k);
                cur.len[i] = Mathf.Lerp(from.len[i], target.len[i], k);
            }
            Apply(t);
        }

        void Sleeping()
        {
            eyesOpen = Mathf.MoveTowards(eyesOpen, 0f, Time.deltaTime * 2f);
            float breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.3f);
            Lights(0.28f + 0.2f * breathe, 0f);
            if (Time.time >= nextSnore)
            {
                nextSnore = Time.time + SnoreEvery;
                snoreAt[snoreIndex] = Time.time;
                snoreIndex = (snoreIndex + 1) % snoreAt.Length;
            }
        }

        /// <summary>Réveil : fissures qui s'embrasent de bas en haut, yeux, redressement, coup au sol. Les commandes restent libres.</summary>
        void Waking(float t)
        {
            if (wakeBeat == 0)
            {
                wakeBeat++;
                AudioManager.Play(Sfx.Rumble, Core.position);
                GroupCamera.Shake(0.1f, WakeTime);
            }
            if (wakeBeat == 1 && t >= 0.6f)
            {
                wakeBeat++;
                foreach (var e in eyes) FxFactory.Burst(FxKind.Sparkle, e.position, Red, 1.1f);
                AudioManager.Play(Sfx.Alert, HeadPosition);
            }
            if (wakeBeat == 2 && t >= 0.8f)
            {
                wakeBeat++;
                SetTarget(awakePose, 1.4f);
                FxFactory.Burst(FxKind.Leaves, parts[(int)P.ShoulderR].position + Vector3.up * 0.6f * size, Moss, 1.3f);
                FxFactory.Burst(FxKind.Leaves, parts[(int)P.ShoulderL].position + Vector3.up * 0.6f * size, Moss, 1.3f);
                FxFactory.Burst(FxKind.Dust, Core.position, Dust, 1.8f);
                AudioManager.Play(Sfx.Crumble, Core.position);
            }
            if (wakeBeat == 3 && t >= 1.6f)
            {
                wakeBeat++;
                Vector3 ground = transform.position + transform.forward * 1.6f * size;
                FxFactory.Burst(FxKind.Dust, ground, Dust, 2.8f);
                FxFactory.Pulse(ground, 5f * size, Dust);
                GroupCamera.Shake(0.3f, 0.45f);
                AudioManager.Play(Sfx.Thud, ground);
            }
            eyesOpen = Mathf.Clamp01((t - 0.6f) / 0.3f);
            for (int i = 0; i < 3; i++) crackLevel[i] = Mathf.Lerp(0.3f, 3.2f, Mathf.Clamp01((t - 0.2f - 0.25f * i) / 0.3f));
            Lights(-1f, 0f);
            if (t < WakeTime) return;
            Enter(Mood.Awake);
            if (guardian) guardian.Silenced = false;
            WokeUp?.Invoke();
        }

        void Awakened()
        {
            eyesOpen = 1f;
            for (int i = 0; i < 3; i++) crackLevel[i] = 2.6f + 0.6f * Mathf.Sin(Time.time * 9f + i * 1.7f);
            Lights(-1f, 0f);
        }

        /// <summary>Apaisé : se lève (or), deux pas lourds vers le bord du chemin, puis s'agenouille et incline la tête.</summary>
        void Calming(float t)
        {
            calm = Mathf.Clamp01(t / 0.8f);
            Lights(Mathf.Lerp(2.6f, 0.55f, calm), calm);
            float u = Mathf.Clamp01((t - StandTime) / WalkTime);
            if (t >= StandTime && u < 1f)
            {
                if (blockWall && blockWall.enabled) blockWall.enabled = false;
                var ease = Mathf.SmoothStep(0f, 1f, u);
                transform.position = Vector3.Lerp(sleepSpot, calmSpot, ease) + Vector3.up * (0.18f * size * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f)));
                transform.rotation = Quaternion.Slerp(sleepRot, Quaternion.LookRotation(Flat(calmFacing)), ease);
                if (walkBeat < 2 && u >= 0.5f * (walkBeat + 1) - 0.02f) Stomp(walkBeat++ == 0 ? P.FootR : P.FootL);
                return;
            }
            if (u < 1f) return;
            if (walkBeat < 3)
            {
                walkBeat = 3;
                transform.SetPositionAndRotation(calmSpot, Quaternion.LookRotation(Flat(calmFacing)));
                if (calmBody) calmBody.enabled = true;
                SetTarget(bowPose, BowTime);
            }
            if (t < StandTime + WalkTime + BowTime) return;
            Enter(Mood.Calm);
            Calmed?.Invoke();
        }

        void Stomp(P foot)
        {
            Vector3 at = parts[(int)foot].position;
            at.y = calmSpot.y;
            FxFactory.Burst(FxKind.Dust, at, Dust, 1.6f);
            GroupCamera.Shake(0.12f, 0.25f);
            AudioManager.Play(Sfx.Thud, at);
        }

        /// <summary>Yeux, fissures, cœur et lueur. <paramref name="level"/> &lt; 0 : niveaux par étage déjà fixés.</summary>
        void Lights(float level, float toGold)
        {
            if (level >= 0f) for (int i = 0; i < 3; i++) crackLevel[i] = level;
            Color tint = Color.Lerp(Red, Gold, toGold);
            for (int i = 0; i < 3; i++) crackMats[i].SetColor("_EmissionColor", tint * crackLevel[i]);
            coreMat.SetColor("_EmissionColor", tint * (crackLevel[1] * 1.3f));
            float eyeGlow = State == Mood.Awake ? 3.2f + 0.8f * Mathf.Sin(Time.time * 23f) : Mathf.Lerp(0.5f, 3f, eyesOpen);
            eyeMat.SetColor("_EmissionColor", tint * (eyeGlow * Mathf.Lerp(0.25f, 1f, eyesOpen)));
            coreLight.color = tint;
            coreLight.intensity = 0.35f + 0.55f * crackLevel[1];
        }

        // ------------------------------------------------------------------ application de la pose

        void Apply(float t)
        {
            bool asleep = State == Mood.Asleep;
            float breathe = asleep ? 0.05f * Mathf.Sin(Time.time * 1.3f) : State == Mood.Calm ? 0.025f * Mathf.Sin(Time.time * 1.1f) : 0f;
            ThrowArm();
            float lift = 0f;
            P lifted = P.FootR;
            if (State == Mood.Calming && t >= StandTime && t < StandTime + WalkTime)
            {
                float u = (t - StandTime) / WalkTime;
                lifted = u < 0.5f ? P.FootR : P.FootL;
                lift = 0.55f * Mathf.Sin(Mathf.Repeat(u, 0.5f) * 2f * Mathf.PI);
            }
            for (int i = 0; i < PartCount; i++)
            {
                var part = (P)i;
                Vector3 p = cur.pos[i];
                bool leg = part >= P.ThighR;
                if (!leg) p.y += breathe;
                if (lift > 0f && PartSide[i] == PartSide[(int)lifted] && (part == P.FootR || part == P.FootL || part == P.ShinR || part == P.ShinL || part == P.KneeR || part == P.KneeL))
                    p.y += lift * (part == P.KneeR || part == P.KneeL ? 0.6f : 1f);
                parts[i].localPosition = p * size;
                parts[i].localRotation = part == P.Head ? Quaternion.Euler(0f, lookYaw, 0f) * cur.rot[i] : cur.rot[i];
                if (Array.IndexOf(Bones, part) >= 0)
                {
                    var d = shellSize[i];
                    shells[i].localScale = new Vector3(d.x, d.y * cur.len[i], d.z) * size;
                }
            }
            Look();
            Face();
            Snores();
        }

        /// <summary>Côté de chaque rocher (1 : droite, -1 : gauche, 0 : axe), calculé une fois.</summary>
        static readonly int[] PartSide = BuildSides();

        static int[] BuildSides()
        {
            var sides = new int[PartCount];
            for (int i = 0; i < PartCount; i++)
            {
                string n = ((P)i).ToString();
                sides[i] = n.EndsWith("R") ? 1 : n.EndsWith("L") ? -1 : 0;
            }
            return sides;
        }

        /// <summary>Bras droit : armé derrière la tête pendant la charge du tir, lancé vers l'avant au tir.</summary>
        void ThrowArm()
        {
            if (State != Mood.Awake || !guardian) return;
            float charge = guardian.State == StoneGuardian.Phase.Charging ? Mathf.Clamp01(1f - guardian.TimeToShot / Mathf.Max(0.1f, guardian.chargeTime)) : 0f;
            float u = (Time.time - swingAt) / SwingTime, swing = u < 0f || u >= 1f ? 0f : u < 0.25f ? u / 0.25f : 1f - (u - 0.25f) / 0.75f;
            if (charge <= 0f && swing <= 0f) return;
            var s = AwakeSkeleton;
            Vector3 elbow = Vector3.Lerp(Vector3.Lerp(s.elbowR, ThrowElbow, charge), SwingElbow, swing);
            Vector3 fist = Vector3.Lerp(Vector3.Lerp(s.fistR, ThrowFist, charge), SwingFist, swing);
            Limb(arm, BoneRot(s.neck - s.pelvis), s.shoulderR, elbow, fist, P.ShoulderR, P.ArmR, P.ElbowR, P.ForearmR, P.FistR);
            foreach (var part in new[] { P.ArmR, P.ElbowR, P.ForearmR, P.FistR })
            {
                int i = (int)part;
                cur.pos[i] = arm.pos[i];
                cur.rot[i] = arm.rot[i];
                cur.len[i] = arm.len[i];
            }
        }

        /// <summary>Éveillé ou apaisé, il tourne la tête vers l'équipe (un peu vers la caméra : on voit ses yeux).</summary>
        void Look()
        {
            float goal = 0f;
            if (State == Mood.Awake || State == Mood.Calm || State == Mood.Waking && eyesOpen > 0.5f)
            {
                Vector3 sum = Vector3.zero;
                int n = 0;
                foreach (var c in ChameleonCharacter.All) if (c && !c.IsRespawning) { sum += c.Feet; n++; }
                if (n > 0)
                {
                    Vector3 aim = sum / n;
                    var cam = Camera.main;
                    if (cam) aim = Vector3.Lerp(aim, cam.transform.position, CameraBias);
                    Vector3 local = transform.InverseTransformPoint(aim) / Mathf.Max(0.1f, size) - cur.pos[(int)P.Head];
                    goal = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -MaxLookYaw, MaxLookYaw);
                }
            }
            lookYaw = Mathf.MoveTowardsAngle(lookYaw, goal, Time.deltaTime * 90f);
        }

        /// <summary>Paupières et sourcils : froncés (ennemi) tant qu'il n'est pas apaisé.</summary>
        void Face()
        {
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                eyes[i].localScale = new Vector3(eyeScale.x, eyeScale.y * Mathf.Lerp(0.12f, 1f, eyesOpen), eyeScale.z);
                brows[i].localRotation = Quaternion.Euler(0f, 0f, side * Mathf.Lerp(24f, -6f, calm));
            }
        }

        /// <summary>Ronflements : des « z » qui montent de sa tête et s'effacent (il dort, on le voit d'un coup d'œil).</summary>
        void Snores()
        {
            var cam = Camera.main;
            Vector3 top = HeadPosition + Vector3.up * 0.9f * size;
            for (int i = 0; i < snores.Count; i++)
            {
                float age = (Time.time - snoreAt[i]) / SnoreLife;
                bool on = State == Mood.Asleep && !quietSnores && age >= 0f && age < 1f;
                if (snores[i].gameObject.activeSelf != on) snores[i].gameObject.SetActive(on);
                if (!on) continue;
                var tr = snores[i].transform;
                tr.position = top + new Vector3(0f, 1.3f * age, 0f) * size + (cam ? cam.transform.right : Vector3.right) * (0.5f * age * size);
                tr.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.25f, age) * size;
                if (cam) tr.rotation = Quaternion.LookRotation(tr.position - cam.transform.position, Vector3.up);
                snores[i].alpha = Mathf.Clamp01(Mathf.Min(age * 5f, (1f - age) * 3f));
            }
        }
    }
}
