using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level02
{
    /// <summary>
    /// Plaque + anneau + tyrolienne : Caléon sur la plaque allume l'anneau, sa langue tendue vers l'anneau forme la
    /// ligne. Les autres sautent près de lui pour s'y accrocher et traversent un par un. La ligne ne peut pas être
    /// relâchée tant que quelqu'un est dessus ; une fois tout le monde passé, Caléon traverse à son tour.
    /// </summary>
    public class ZiplineStation : MonoBehaviour, ITongueTarget, ITongueReactive, IStateOwner, IBoardable
    {
        public PressurePlate plate;
        public Transform ring, arrival;
        public Renderer ringRenderer;
        [Tooltip("Anneau caché par les embruns tant que Caléane ne l'a pas révélé")] public bool veiled;
        public float rideSpeed = 4.5f, sag = 0.35f, boardRadius = 1.9f, hang = 0.95f;

        TongueAbility holder;
        ChameleonCharacter rider;
        float rideT;
        bool holderCrossing;
        public int RidesCompleted { get; private set; }
        public TongueAbility Holder => holder;
        public ChameleonCharacter Rider => rider;
        public bool LineReady => holder != null && holder.IsAttached && !holderCrossing;
        public bool RingActive => !veiled && (plate && plate.IsPressed) || holderCrossing || holder != null;
        public Vector3 BoardPoint
        {
            get
            {
                if (holder == null) return plate.transform.position;
                Vector3 d = ring.position - holder.Owner.Feet;
                d.y = 0f;
                return holder.Owner.Feet + d.normalized * 0.9f;
            }
        }

        public Transform TargetTransform => ring;
        public Vector3 AttachPoint => ring.position;
        public TongueTargetKind TargetKind => TongueTargetKind.Ring;
        public bool CanBeTargetedBy(ChameleonCharacter c) => !veiled && holder == null && plate && plate.IsPressed && plate.Presser == c;

        PuzzleZone zone;

        void Awake() => zone = GetComponentInParent<PuzzleZone>();
        void OnEnable() => Registry<ITongueTarget>.Add(this);
        void OnDisable() => Registry<ITongueTarget>.Remove(this);

        public void OnTongueAttached(TongueAbility tongue)
        {
            holder = tongue;
            AudioManager.Play(Sfx.Ring, ring.position);
            FxFactory.Burst(FxKind.Sparkle, ring.position, new Color(1f, 0.85f, 0.4f), 1.4f);
            FxFactory.Opened(ring.position, tongue.Owner.Definition.color);
            CaleaGuide.Say("tyrolienne", "Sautez près de Caléon pour vous accrocher !", GuideKind.Tip, null, 90f);
        }

        public void OnTongueReleased(TongueAbility tongue)
        {
            if (tongue != holder) return;
            holder = null;
            holderCrossing = false;
            if (rider) DropRider();
        }

        public bool RequestRelease(TongueAbility tongue)
        {
            if (rider)
            {
                WorldBubble.Say(tongue.Owner, $"Je tiens bon, {rider.DisplayName} !", 2f);
                return false;
            }
            if (holderCrossing) return false;
            var missing = PlayerLeftBehind(tongue.Owner);
            if (missing)
            {
                WorldBubble.Say(tongue.Owner, $"{missing.DisplayName}, viens ! Je traverse en dernier.", 2.5f);
                return true;                                             // il lâche la ligne et reste sur sa plaque : il peut la retendre
            }
            StartCoroutine(HolderCross());
            return false;
        }

        /// <summary>
        /// Un autre joueur n'a pas encore traversé : lui seul peut tendre la ligne, et rien ne le ramène de l'autre rive. S'il passait avant
        /// lui, l'équipe restait coupée en deux sans issue (lu dans le code le 01/01/2027). Les bots, eux, sont ramenés d'un bond par le palier.
        /// </summary>
        ChameleonCharacter PlayerLeftBehind(ChameleonCharacter keeper)
        {
            if (!zone) return null;
            foreach (var c in ChameleonCharacter.All)
                if (c != keeper && c.IsHuman && !zone.IsPastExit(c)) return c;
            return null;
        }

        IEnumerator HolderCross()
        {
            holderCrossing = true;
            var c = holder.Owner;
            Vector3 start = c.Feet, end = arrival.position;
            AudioManager.Play(Sfx.Zip, c.Center);
            float length = Mathf.Max(1f, Vector3.Distance(start, end));
            for (float t = 0f; t < 1f && holder != null; t += rideSpeed * Time.deltaTime / length)
            {
                c.MoveExternal(Vector3.Lerp(start, end, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.6f, false);
                yield return null;
            }
            c.Teleport(end, Quaternion.LookRotation(Flat(end - start)));
            var tongue = holder;
            holderCrossing = false;
            tongue?.Detach();
            AffectionGauge.Add(4f, c);
        }

        void Update()
        {
            if (ringRenderer) MaterialLibrary.SetEmission(ringRenderer, RingActive ? new Color(1f, 0.8f, 0.3f) * (2f + Mathf.Sin(Time.time * 6f)) : Color.black);
            if (holder != null && !holder.IsAttached && !holder.IsExtending) { holder = null; holderCrossing = false; }
            if (rider) { Ride(); return; }
            if (!LineReady) return;
            foreach (var c in ChameleonCharacter.All)
                if (Time.time - c.Motor.LastJumpTime < 0.2f && TryBoard(c)) break;   // un humain s'accroche en sautant près de Caléon
        }

        /// <summary>Accroche un caméléon à la ligne s'il est près de Caléon et que personne n'est déjà dessus.</summary>
        public bool TryBoard(ChameleonCharacter c)
        {
            if (!LineReady || rider || c == holder.Owner || c.IsRespawning || Vector3.Distance(c.Feet, BoardPoint) > boardRadius) return false;
            if (!c.TrySetState(CharacterState.Ziplining, this)) return false;
            rider = c;
            rideT = 0f;
            AudioManager.Play(Sfx.Zip, c.Center);
            return true;
        }

        void Ride()
        {
            if (!LineReady) { DropRider(); return; }
            Vector3 a = holder.Owner.Mouth, b = ring.position;
            rideT += rideSpeed * Time.deltaTime / Mathf.Max(1f, Vector3.Distance(a, b));
            float k = Mathf.Clamp01(rideT);
            Vector3 p = Vector3.Lerp(a, b, k) + Vector3.down * (hang + sag * Mathf.Sin(k * Mathf.PI));
            // l'anneau d'arrivée est sur un poteau : le caméléon suspendu lâche la ligne en arrivant contre le poteau, pas dedans
            bool atPost = k > 0.5f && !BodyPath.Free(rider.Motor.Controller, p);
            if (!atPost)
            {
                rider.MoveExternal(p, false);
                rider.FaceTowards(b);
                if (k < 1f) return;
            }
            var c = rider;
            rider = null;
            c.ReleaseState(this);
            c.Teleport(arrival.position + PuzzleZone.Formation(c) * 0.6f, Quaternion.LookRotation(Flat(b - a)));
            RidesCompleted++;
            AffectionGauge.Add(5f, holder.Owner);
            FxFactory.Burst(FxKind.Sparkle, c.Center, c.Definition.color);
        }

        void DropRider()
        {
            var c = rider;
            rider = null;
            if (c == null) return;
            c.ReleaseState(this);
            c.Motor.Velocity = Vector3.down * 2f;      // tombe dans le bassin : l'eau le ramène au point de contrôle
        }

        public void OnStateInterrupted(ChameleonCharacter character)
        {
            if (character == rider) rider = null;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.0001f ? v : Vector3.forward; }
    }
}
