using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>Un champignon-tremplin : jaillit quand il est révélé, s'écrase puis repousse quand on rebondit dessus.</summary>
    [Serializable]
    public class Tremplin
    {
        public Transform model;
        public Renderer[] renderers;
        public Vector3 top;
        [NonSerialized] public float squash;
    }

    /// <summary>Trois champignons qui montent la falaise ; <see cref="poison"/> n'est armé que sur la chaîne vénéneuse.</summary>
    [Serializable]
    public class Chaine
    {
        public Tremplin[] caps;
        public Transform foot, landing;
        public HiddenDanger poison;
        public Collider stem;
    }

    /// <summary>
    /// Palier 2, « Le jardin de lune ». Caléane fait surgir des champignons-tremplins invisibles, le temps d'un pouvoir ; l'une des deux
    /// chaînes est vénéneuse, seule la Vigilance de Caléa le montre. En haut, un caméléon tient la feuille de lune : la grande fleur
    /// s'incline, Caléo la frappe, et sa lumière fixe les champignons pour que Caléane monte à son tour.
    /// </summary>
    public class Palier2Lune : PuzzleZone, IStateOwner
    {
        public Chaine[] chains = Array.Empty<Chaine>();
        public RevealPoint veil;
        public TreadFlower leaf;
        public Transform flower, garden, underCliff, caleoStand;
        public ForcePoint bell;
        public Renderer[] flowerGlow = Array.Empty<Renderer>();
        public Light moonLight;
        public float window = 13f, plateauY = 9f;

        const float Reach = 2.15f, Upright = 38f, HopTime = 0.62f, HopArc = 1.9f, LastArc = 2.4f, RefusalGap = 1.2f, Blinking = 3f;

        public bool Lit { get; private set; }
        public int PoisonedChain { get; private set; } = -1;
        public int Bounces { get; private set; }
        public int Refused { get; private set; }
        public bool Visible => Lit || Time.time < shownUntil;
        public override int StepsDone => (Bounces > 0 ? 1 : 0) + (Lit ? 1 : 0);
        public override int StepsTotal => 2;
        public override DemoBeat? Demo
        {
            get
            {
                if (Lit) return null;
                if (!Visible) return Bounces == 0 ? new DemoBeat(CharacterId.Caleane, garden.position, veil.transform.position) : (DemoBeat?)null;
                if (!PoisonKnown) return new DemoBeat(CharacterId.Calea, garden.position + Vector3.right * 1.6f, flower.position);
                return bell.available ? new DemoBeat(CharacterId.Caleo, caleoStand.position, flower.position) : (DemoBeat?)null;
            }
        }
        public override bool WantsReveal => !Lit && !Visible && AnyoneBelow;
        public override bool HoldsVigilance => !Visible || PoisonKnown;

        float shownUntil = -1f, grown, bow, nextRefusal;
        bool tasted;
        Quaternion flowerRest;
        readonly HashSet<ChameleonCharacter> flying = new HashSet<ChameleonCharacter>();

        public bool PoisonKnown => Lit || PoisonedChain >= 0 && (tasted || chains[PoisonedChain].poison.IsKnown);
        bool AnyoneBelow { get { foreach (var c in ChameleonCharacter.All) if (c && !IsUp(c) && c.Id != CharacterId.Caleane) return true; return false; } }
        bool EveryoneUp { get { foreach (var c in ChameleonCharacter.All) if (c && !c.IsRespawning && !IsUp(c)) return false; return true; } }
        bool AnyoneUp { get { foreach (var c in ChameleonCharacter.All) if (c && IsUp(c)) return true; return false; } }
        bool IsUp(ChameleonCharacter c) => c.Feet.y > plateauY - 0.6f;

        void Awake()
        {
            flowerRest = flower.rotation;
            veil.Revealed += (d, by) =>
            {
                shownUntil = Time.time + window;
                AudioManager.Play(Sfx.Reveal, garden.position);
            };
            bell.Struck += (by, d) => { if (!Lit) StartCoroutine(Moonrise(by)); };
            Pose();
        }

        public override void Begin()
        {
            base.Begin();
            if (PoisonedChain < 0) PoisonedChain = UnityEngine.Random.Range(0, chains.Length);
        }

        protected override void Update()
        {
            float dt = Time.deltaTime;
            grown = Mathf.MoveTowards(grown, Visible ? 1f : 0f, dt * (Visible ? 1.5f : 2.5f));
            bow = Mathf.MoveTowards(bow, Lit || leaf.IsPressed ? 1f : 0f, dt * 1.1f);
            bell.available = IsStarted && !Lit && bow > 0.95f;
            leaf.Calls = IsStarted && !Lit;
            if (PoisonedChain >= 0 && chains[PoisonedChain].poison.IsKnown) tasted = true;      // repéré une fois, l'équipe s'en souvient
            Pose();
            if (IsStarted && !IsComplete && grown > 0.9f)
                foreach (var c in ChameleonCharacter.All) TryBounce(c);
            base.Update();
        }

        void Pose()
        {
            flower.rotation = flowerRest * Quaternion.Euler(Upright * (1f - Cue.Smooth(bow)), 0f, 0f);
            Cue.Glow(flowerGlow, new Color(0.65f, 0.8f, 1f) * (Lit ? 1.1f : 0.1f + 0.3f * bow));
            if (moonLight) moonLight.intensity = Mathf.MoveTowards(moonLight.intensity, Lit ? 5.5f : 0.6f + 1.4f * bow, Time.deltaTime * 6f);
            bool fading = !Lit && shownUntil - Time.time < Blinking;
            float fade = fading ? 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.time * 7f)) : 1f;      // il clignote avant de s'effacer
            for (int s = 0; s < chains.Length; s++) PoseChain(chains[s], s == PoisonedChain && !Lit, fade);
        }

        void PoseChain(Chaine chain, bool bad, float fade)
        {
            chain.poison.armed = bad && Visible && IsStarted;
            chain.stem.enabled = grown > 0.9f;
            bool shown = bad && (tasted || chain.poison.IsKnown);
            Color aura = shown ? Cue.Danger * (0.55f + 0.5f * Cue.Breath(6f)) : Cue.Caleane * 0.22f;
            for (int i = 0; i < chain.caps.Length; i++)
            {
                var cap = chain.caps[i];
                float k = Mathf.Clamp01(grown * 1.6f - i * 0.2f), size = Mathf.Max(0.001f, Cue.Pop(k));
                cap.squash = Mathf.MoveTowards(cap.squash, 0f, Time.deltaTime * 2.6f);
                float sq = cap.squash * Mathf.Cos(cap.squash * 14f) * 0.35f;
                cap.model.localScale = new Vector3(size * (1f + sq * 0.5f), size * (1f - sq), size * (1f + sq * 0.5f));
                Cue.Show(cap.renderers, k > 0.01f);
                Cue.Glow(cap.renderers, aura * fade);
            }
        }

        void TryBounce(ChameleonCharacter c)
        {
            if (!c || c.IsRespawning || c.State != CharacterState.Normal || flying.Contains(c) || IsUp(c)) return;
            if (!c.CurrentInput.jumpPressed && c.Motor.IsGrounded) return;
            int side = Array.FindIndex(chains, x => Cue.Flat(c.Feet, x.caps[0].top) < Reach);
            if (side < 0) return;
            if (c.Id != CharacterId.Caleane || Lit) { StartCoroutine(Climb(c, side)); return; }
            // sa vision s'évanouit dès qu'elle quitte le sol : les champignons ne la portent pas encore
            if (Time.time < nextRefusal) return;
            nextRefusal = Time.time + RefusalGap;
            Refused++;
            FxFactory.Burst(FxKind.Sparkle, chains[side].caps[0].top, Cue.Caleane, 1.2f);
            AudioManager.Play(Sfx.Wrong, chains[side].caps[0].top, 0.4f);
        }

        IEnumerator Climb(ChameleonCharacter c, int side)
        {
            if (!c.TrySetState(CharacterState.Scripted, this)) yield break;
            flying.Add(c);
            Bounces++;
            var chain = chains[side];
            bool bad = side == PoisonedChain && !Lit;
            foreach (var cap in chain.caps)
            {
                yield return Hop(c, cap.top, HopArc);
                if (!flying.Contains(c)) yield break;
                cap.squash = 1f;
                AudioManager.Play(Sfx.Launch, cap.top, 0.6f);
                FxFactory.Burst(FxKind.Sparkle, cap.top, Cue.Caleane, 0.9f);
                if (!bad || cap != chain.caps[1]) continue;
                yield return Sneeze(c, chain, cap.top);
                yield break;
            }
            yield return Hop(c, chain.landing.position + Formation(c) * 0.55f, LastArc);
            Land(c);
        }

        /// <summary>La chaîne vénéneuse éternue : retour au jardin sans dommage, et toute l'équipe a vu laquelle c'est.</summary>
        IEnumerator Sneeze(ChameleonCharacter c, Chaine chain, Vector3 at)
        {
            tasted = true;
            FxFactory.Burst(FxKind.Mist, at, new Color(0.75f, 0.25f, 0.7f), 1.6f);
            AudioManager.Play(Sfx.Wrong, at);
            c.Visual.Hurt();
            PhoneFeedback.Send(c, PhoneFeedback.Strength.Medium, "", PhoneFeedback.Danger, true);
            yield return Hop(c, chain.foot.position + Formation(c) * 0.5f, 1.2f);
            Land(c);
        }

        IEnumerator Hop(ChameleonCharacter c, Vector3 to, float arc)
        {
            Vector3 from = c.Feet;
            c.FaceTowards(to);
            for (float t = 0f; t < HopTime; t += Time.deltaTime)
            {
                if (c.StateOwner != (object)this) { flying.Remove(c); yield break; }
                float k = t / HopTime;
                c.MoveExternal(Vector3.Lerp(from, to, k) + Vector3.up * (arc * 4f * k * (1f - k)), false);
                yield return null;
            }
            c.MoveExternal(to, false);
        }

        void Land(ChameleonCharacter c)
        {
            if (!flying.Remove(c) || c.StateOwner != (object)this) return;
            c.ReleaseState(this);
            c.Motor.ResetMotion(c.Feet);
            FxFactory.Burst(FxKind.Dust, c.Feet, new Color(0.6f, 0.7f, 0.9f), 0.8f);
            AudioManager.Play(Sfx.Land, c.Feet);
        }

        public void OnStateInterrupted(ChameleonCharacter c) => flying.Remove(c);

        IEnumerator Moonrise(ChameleonCharacter by)
        {
            Lit = true;
            leaf.Kept = true;
            veil.relevant = false;
            AffectionGauge.Add(4f, by);
            AudioManager.Play(Sfx.Ring, flower.position);
            GroupCamera.Shake(0.08f, 0.3f);
            if (GroupCamera.Main) GroupCamera.Main.Peek(garden.position + Vector3.up * 2f, 1.8f, 0.45f);
            for (int i = 0; i < 4; i++)
            {
                FxFactory.Pulse(flower.position + Vector3.up * 0.2f, 4f + i * 3.5f, new Color(0.7f, 0.85f, 1f));
                FxFactory.Burst(FxKind.Sparkle, flower.position + Vector3.up * (1f + i), new Color(0.8f, 0.9f, 1f), 1.6f);
                yield return new WaitForSeconds(0.22f);
            }
        }

        protected override void OnForceComplete()
        {
            Lit = true;
            leaf.Kept = true;
            veil.relevant = false;
        }

        // ------------------------------------------------------------------ bots et indices

        static readonly CharacterId[] LeafKeepers = { CharacterId.Calea, CharacterId.Caleon };

        ChameleonCharacter LeafKeeper()
        {
            if (leaf.Presser && leaf.Presser.IsHuman) return leaf.Presser;
            foreach (var id in LeafKeepers)
            {
                var c = ChameleonCharacter.Find(id);
                if (c && !c.IsHuman && IsUp(c)) return c;
            }
            return null;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot) => IsUp(bot) ? OrderAbove(bot) : OrderBelow(bot);

        BotOrder OrderAbove(ChameleonCharacter bot)
        {
            if (Lit) return EveryoneUp ? DefaultOrder(bot) : BotOrder.Wait(caleoStand.position + Vector3.forward * 1.5f + Formation(bot) * 0.8f, underCliff.position, "attend Caléane");
            if (bot == LeafKeeper()) return BotOrder.Stay(leaf.transform.position, flower.position, "tient la feuille de lune");
            if (bot.Id == CharacterId.Caleo && bell.available) return BotOrder.Power(caleoStand.position, flower.position, "sonne la fleur");
            return BotOrder.Wait(caleoStand.position + Formation(bot) * 0.6f, flower.position, "attend la fleur");
        }

        BotOrder OrderBelow(ChameleonCharacter bot)
        {
            Vector3 wait = garden.position + Formation(bot) * 1.4f;
            if (bot.Id == CharacterId.Caleane && !Lit)
                return Visible ? BotOrder.Stay(AnyoneUp ? underCliff.position : wait, flower.position, "garde la vision") : BotOrder.Power(garden.position, veil.transform.position, "révèle les champignons");
            if (!Visible) return BotOrder.Wait(wait, flower.position, "attend la vision");
            if (!PoisonKnown)
                return bot.Id == CharacterId.Calea ? BotOrder.Power(garden.position + Vector3.forward, flower.position, "cherche le poison")
                                                   : BotOrder.Wait(wait, flower.position, "attend l'avis de Caléa");
            if (!Lit && shownUntil - Time.time < 1f) return BotOrder.Wait(wait, flower.position, "attend la vision");
            int side = PoisonedChain == 0 && !Lit ? 1 : 0;
            // tout près du chapeau : arrêté au bord de la tolérance habituelle (0,9 m), un bot venu de côté restait hors de portée et sautait sans fin
            Vector3 foot = chains[side].foot.position, toCap = chains[side].caps[0].top - foot;
            toCap.y = 0f;
            var hop = BotOrder.Board(foot + toCap.normalized * 0.3f, "saute sur le champignon");
            hop.tolerance = 0.4f;
            return hop;
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (Lit) return null;
            foreach (var x in ChameleonCharacter.All)
                if (x && IsUp(x)) return "Tenez la feuille bleue, puis Caléo frappe la fleur de lune.";
            return Visible ? "Caléa : lesquels sont vénéneux ? Sautez sur les autres !" : "Caléane : le jardin cache un passage.";
        }
    }
}
