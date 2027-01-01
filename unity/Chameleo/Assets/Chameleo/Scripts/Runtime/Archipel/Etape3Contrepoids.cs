using System;
using System.Collections;
using System.Collections.Generic;
using Chameleo.Canopee;
using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>Planche à bascule : Caléo frappe un bout, le rocher posé sur l'autre s'envole vers le panier.</summary>
    [Serializable]
    public class Bascule
    {
        public Transform plank, rock, stand;
        public ForcePoint end;
        [NonSerialized] public bool thrown, inBasket;
        [NonSerialized] public Vector3 rockRest, seat;
        [NonSerialized] public Quaternion plankRest;
        [NonSerialized] public float kick;
    }

    /// <summary>
    /// Étape 3, « Le contrepoids ». Un plateau et un panier pendent à la même corde : le plus lourd descend. Trois montent sur le plateau,
    /// Caléo remplit le panier de rochers ; d'en haut, les trois tirent la corde à la langue pour le hisser à son tour.
    /// </summary>
    public class Etape3Contrepoids : EtapeCiel
    {
        public Transform lift, basket, wheel, frame, liftSpot, topSpot, waitSpot;
        public Bascule[] planks = Array.Empty<Bascule>();
        public Poignee[] knots = Array.Empty<Poignee>();
        public float lowY, highY = 7f, radius = 2.2f;

        const float RockWeight = 1.5f, PullWeight = 3f, Speed = 1.7f, EmptyAfter = 1.4f, TakenDown = 1.1f, ThrowTime = 1.15f, WheelTurn = 1.7f, KnotReach = 1.2f, PatienceOnLift = 7f;

        /// <summary>Hauteur du plateau, de 0 (en bas) à 1 (en haut).</summary>
        public float Rise { get; private set; }
        public int Rocks { get { int n = 0; foreach (var p in planks) if (p.inBasket) n++; return n; } }
        public int Riders => Count(OnLift);
        public int Pullers { get { int n = 0; foreach (var k in knots) if (k.IsHeld) n++; return n; } }
        public int Emptied { get; private set; }
        /// <summary>Pour les tests : où en est la balance.</summary>
        public string Report => $"montée {Rise:0.00}, rochers {Rocks}, à bord {Riders}, vidé {Emptied}{(dumping ? " (se vide)" : "")}, lancés {Array.FindAll(planks, p => p.thrown).Length}, commencé {IsStarted}, replié {folded}";
        public override int StepsDone => Rocks + Count(IsUp);
        public override bool WaitingOnUnsafeGroundExpected => true;
        public override bool HoldsForTheOthers(ChameleonCharacter c) => !IsUp(c) && Count(IsUp) > 0;
        public override float CameraExtraZoom => IsStarted && !IsComplete ? 1.15f : 0f;    // deux niveaux à la fois : cadre bien plus haut

        float emptySince = -1f, creak;
        bool folded;
        Vector3 liftRest, basketRest;
        Quaternion frameRest;
        bool dumping;
        float boarded, seated;

        bool OnLift(ChameleonCharacter c) => Cue.Flat(c.Feet, lift.position) < radius + 0.35f && Mathf.Abs(c.Feet.y - lift.position.y) < 1.7f && !IsFlying(c);
        bool IsUp(ChameleonCharacter c) => c.Feet.y > highY - 0.7f && c.Feet.z > liftRest.z + 1.6f && !OnLift(c);
        bool Below(ChameleonCharacter c) => !IsUp(c) && !OnLift(c);

        void Awake()
        {
            liftRest = lift.position;
            basketRest = basket.position;
            frameRest = frame.rotation;
            foreach (var p in planks)
            {
                p.rockRest = p.rock.position;
                p.plankRest = p.plank.rotation;
                var plank = p;
                p.end.Struck += (by, d) => Throw(plank, by);
            }
            foreach (var k in knots) k.available = false;
        }

        protected override void Update()
        {
            bool live = IsStarted && !IsComplete && !folded;
            if (live) Balance();
            Pose();
            bool someoneUp = Count(IsUp) > 0, someoneLeft = Count(c => !IsUp(c)) > 0;
            if (live && someoneUp && !someoneLeft && Count(c => true) == ChameleonCharacter.All.Count)
            {
                foreach (var k in knots) if (k.Holder) k.Holder.Tongue.Detach();                // tous en haut : on lâche les cordes, la roue s'efface
                StartCoroutine(Fold());
                live = false;
            }
            foreach (var k in knots) k.available = live && someoneUp && someoneLeft;
            foreach (var p in planks) p.end.available = live && !p.thrown && !dumping;
            base.Update();
        }

        /// <summary>La balance : le panier (rochers, langues) contre le plateau (caméléons). Jamais coincée : vide en haut, elle redescend seule.</summary>
        void Balance()
        {
            int riders = Riders;
            float push = Rocks * RockWeight + (riders > 0 ? Pullers * PullWeight : 0f);      // à vide, tirer ne sert à rien : le plateau attend celui d'en bas
            float want = push <= 0f ? 0f : Mathf.Clamp01((push - riders + RockWeight) / (2f * RockWeight));
            if (Rise < 0.05f && !Settled(riders)) want = 0f;                        // un Caléo pressé a déjà lancé ses rochers : le plateau attend quand même ses passagers
            float before = Rise;
            Rise = Mathf.MoveTowards(Rise, want, Speed / (highY - lowY) * Time.deltaTime * (Pullers > 1 ? 1.35f : 1f));
            wheel.Rotate(0f, 0f, (Rise - before) * (highY - lowY) / WheelTurn * Mathf.Rad2Deg * 0.5f, Space.World);
            if (Mathf.Abs(Rise - before) > 1e-5f && Time.time > creak)
            {
                creak = Time.time + 0.55f;
                AudioManager.Play(Sfx.LogRoll, wheel.position, 0.25f);
            }
            // tout le monde a débarqué et quelqu'un attend en bas : le panier se vide, le plateau redescend le chercher
            bool waiting = Rise > 0.6f && riders == 0 && Count(Below) > 0 && Rocks > 0;
            if (!waiting) { emptySince = -1f; return; }
            if (emptySince < 0f) emptySince = Time.time;
            if (Time.time - emptySince > EmptyAfter && !dumping) StartCoroutine(Dump());
        }

        /// <summary>Installés pour de bon : tous ceux d'en bas sont à bord (sauf Caléo, aux rochers), ou les premiers attendent depuis assez longtemps.</summary>
        bool Settled(int riders)
        {
            if (riders == 0) { boarded = seated = 0f; return false; }
            boarded += Time.deltaTime;
            bool all = Count(c => Below(c) && !IsThrower(c)) == 0;
            seated = all ? seated + Time.deltaTime : 0f;
            return seated > 0.5f || boarded > PatienceOnLift;
        }

        void Pose()
        {
            float sway = IsComplete ? 0f : Mathf.Sin(Time.time * 1.2f) * 0.03f;
            lift.position = new Vector3(liftRest.x, Mathf.Lerp(lowY, highY, Rise) + sway, liftRest.z);
            basket.position = new Vector3(basketRest.x, Mathf.Lerp(highY, lowY, Rise) - sway, basketRest.z);
            foreach (var p in planks)
            {
                p.kick = Mathf.MoveTowards(p.kick, 0f, Time.deltaTime * 1.6f);
                Vector3 along = Vector3.ProjectOnPlane(p.rockRest - p.plank.position, Vector3.up).normalized;
                p.plank.rotation = Quaternion.AngleAxis((p.thrown ? -9f : 7f) - 14f * Mathf.Sin(p.kick * Mathf.PI), Vector3.Cross(Vector3.up, along)) * p.plankRest;
                if (p.inBasket) p.rock.position = basket.position + p.seat;
            }
        }

        // ------------------------------------------------------------------ rochers

        void Throw(Bascule p, ChameleonCharacter by)
        {
            if (p.thrown || dumping) return;
            p.thrown = true;
            p.kick = 1f;
            AffectionGauge.Add(1f, by);
            AudioManager.Play(Sfx.Launch, p.rock.position);
            StartCoroutine(Fling(p));
        }

        IEnumerator Fling(Bascule p)
        {
            Vector3 from = p.rock.position;
            p.seat = new Vector3((Rocks - 1) * 0.62f, -0.35f + 0.12f * Rocks, 0.3f * (Rocks % 2));
            yield return Cue.Over(ThrowTime, k =>
            {
                Vector3 to = basket.position + p.seat;
                p.rock.position = Vector3.Lerp(from, to, k) + Vector3.up * (4f * k * (1f - k) * (3.2f + Mathf.Max(0f, to.y - from.y) * 0.35f));
                p.rock.Rotate(new Vector3(300f, 130f, 0f) * Time.deltaTime, Space.World);
            });
            p.inBasket = true;
            AudioManager.Play(Sfx.Thud, basket.position);
            GroupCamera.Shake(0.09f, 0.22f);
            FxFactory.Burst(FxKind.Dust, basket.position, new Color(0.8f, 0.7f, 0.75f), 1.3f);
        }

        IEnumerator Dump()
        {
            dumping = true;
            Emptied++;
            AudioManager.Play(Sfx.Crumble, basket.position, 0.7f);
            var back = new List<Bascule>();
            foreach (var p in planks) if (p.inBasket) { p.inBasket = false; back.Add(p); }
            var from = back.ConvertAll(p => p.rock.position);
            yield return Cue.Over(1.3f, k =>
            {
                for (int i = 0; i < back.Count; i++)
                    back[i].rock.position = Vector3.Lerp(from[i], back[i].rockRest, Cue.Smooth(k)) + Vector3.up * (4f * k * (1f - k) * 2.6f);
            });
            foreach (var p in back) p.thrown = false;
            dumping = false;
        }

        // ------------------------------------------------------------------ fin : le portique se replie et libère la vue

        protected override void OnCompleted()
        {
            base.OnCompleted();
            StartCoroutine(Fold());
        }

        IEnumerator Fold()
        {
            if (folded) yield break;
            folded = true;
            foreach (var k in knots) { k.available = false; k.gameObject.SetActive(false); }
            yield return new WaitForSeconds(0.35f);
            AudioManager.Play(Sfx.Rumble, frame.position, 0.5f);
            Vector3 wheelLocal = Quaternion.Inverse(frame.rotation) * (wheel.position - frame.position);
            Vector3 liftFrom = lift.position, basketFrom = basket.position;
            yield return Cue.Over(1.7f, k =>
            {
                frame.rotation = Quaternion.Euler(-112f * k * k, 0f, 0f) * frameRest;
                wheel.position = frame.position + frame.rotation * wheelLocal;
                lift.position = liftFrom + Vector3.down * (26f * k * k);
                basket.position = basketFrom + Vector3.down * (26f * k * k);
                foreach (var p in planks) if (p.inBasket) p.rock.position = basket.position + p.seat;
            });
            foreach (var t in new[] { frame, wheel, lift, basket }) t.gameObject.SetActive(false);
            foreach (var p in planks) if (p.inBasket) p.rock.gameObject.SetActive(false);
        }

        protected override void OnForceComplete() { }

        public override bool TryResume(ChameleonCharacter c, out Vector3 spot)
        {
            bool up = Rise > 0.5f && Count(IsUp) > 0 && c.FallSpot.z > liftRest.z;      // tombé du plateau ou du bord haut : on reprend en haut
            spot = (up || folded ? topSpot.position : waitSpot.position) + Formation(c) * 0.6f;
            return !IsPastExit(c);
        }

        // ------------------------------------------------------------------ bots et indices

        bool IsThrower(ChameleonCharacter c) => c.Id == CharacterId.Caleo;

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (folded) return DefaultOrder(bot);
            if (OnLift(bot)) return OrderOnLift(bot);
            return IsUp(bot) ? OrderAbove(bot) : OrderBelow(bot);
        }

        BotOrder OrderOnLift(ChameleonCharacter bot)
        {
            if (Rise > 0.985f) return BotOrder.MoveTo(topSpot.position + Formation(bot) * 0.7f, 0.5f, false, true, "débarque en haut");
            bool first = Count(IsUp) == 0;
            if (IsThrower(bot) && first) return BotOrder.MoveTo(waitSpot.position, 0.6f, false, true, "retourne aux rochers");
            return BotOrder.MoveTo(lift.position + Seat(bot), 0.35f, false, true, "monte");
        }

        static Vector3 Seat(ChameleonCharacter c) => Quaternion.Euler(0f, 120f * ((int)c.Id % 3), 0f) * Vector3.forward * 1.05f;

        BotOrder OrderAbove(ChameleonCharacter bot)
        {
            if (Count(c => !IsUp(c)) == 0) return DefaultOrder(bot);
            if (Rocks > 0 || Riders == 0) return BotOrder.Wait(topSpot.position + Formation(bot), liftRest, "attend le plateau");
            int rank = 0;
            foreach (var c in ChameleonCharacter.All) if (c && c != bot && !c.IsHuman && IsUp(c) && (int)c.Id < (int)bot.Id) rank++;
            int seen = 0;
            foreach (var k in knots)
            {
                if (k.Holder == bot) return BotOrder.Hold(Under(k), k, "tire la corde");
                if (k.IsHeld) continue;
                if (seen++ == rank) return BotOrder.Hold(Under(k), k, "tire la corde");
            }
            return BotOrder.Wait(topSpot.position + Formation(bot), liftRest, "encourage Caléo");
        }

        Vector3 Under(Poignee k) => new Vector3(k.transform.position.x * 1.25f, highY, k.transform.position.z + KnotReach + 1.1f);

        BotOrder OrderBelow(ChameleonCharacter bot)
        {
            Vector3 wait = waitSpot.position + Formation(bot);
            bool first = Count(IsUp) == 0;
            if (!IsThrower(bot) || !first)
                return Rise < TakenDown / (highY - lowY) * 0.3f && !dumping ? BotOrder.MoveTo(lift.position + Seat(bot), 0.35f, false, PastPlank(bot), "monte sur le plateau")
                                                                           : BotOrder.Wait(wait, lift.position, "attend le plateau");
            // Caléo : il attend que les autres soient installés, puis lance les rochers l'un après l'autre
            int others = Count(c => c != bot && OnLift(c)), expected = Count(c => c != bot && !IsUp(c));
            if (others < expected && Rocks == 0) return BotOrder.Wait(planks[0].stand.position, lift.position, "attend que les autres montent");
            foreach (var p in planks) if (!p.thrown) return BotOrder.Power(p.stand.position, p.end.transform.position, "lance un rocher");
            return BotOrder.Wait(wait, lift.position, "regarde monter les autres");
        }

        bool PastPlank(ChameleonCharacter bot) => Cue.Flat(bot.Feet, liftSpot.position) < 2.4f || bot.Feet.z > liftSpot.position.z;

        public override string HintFor(ChameleonCharacter c)
        {
            if (folded) return null;
            if (Count(IsUp) > 0) return Count(c2 => !IsUp(c2)) > 0 ? "En haut, tirez les cordes avec la langue !" : null;
            return Riders < Mathf.Max(1, ChameleonCharacter.All.Count - 1) && Rocks == 0 ? "Trois sur le plateau. Caléo reste en bas !" : "Caléo : frappe les planches !";
        }
    }
}
