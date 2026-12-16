using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Rythme des bots face aux joueurs humains (tests joueurs de décembre 2026 : en solo, les bots résolvaient tout et la partie
    /// avançait sans que le joueur comprenne). Le joueur humain reste au centre :
    /// 1. découverte : pendant les premières secondes d'un palier, un bot ne déclenche pas le mécanisme (pouvoir, levier, cristal
    ///    à tenir, révélation) ; il accompagne le joueur et le laisse observer et essayer ;
    /// 2. réaction : si le joueur attend près du mécanisme dont le bot s'occupe, le bot comprend qu'on compte sur lui et agit ;
    /// 3. aide progressive : passé le délai de découverte il fait sa part ; la Force de Caléo (que personne d'autre n'a) n'attend
    ///    que quelques secondes, le temps de regarder, et Caléo dit d'abord ce qu'il va faire ;
    /// 4. danger : les réflexes (bouclier, vigilance, sauvetage) ne sont jamais retenus, et les déplacements non plus.
    /// Plus il y a de joueurs humains, plus les bots les laissent faire. Sans joueur humain (démo), rien ne change.
    /// </summary>
    public static class BotPacing
    {
        public const float DiscoverySolo = 25f, DiscoveryGroup = 35f, OwnPowerDelay = 7f, HoldBubbleAfter = 2.5f, EngageTime = 3.5f, EngageRadius = 5f, Companion = 2.8f;

        static PuzzleZone zone;
        static float zoneSince;
        static readonly Dictionary<ChameleonCharacter, float> engagedSince = new Dictionary<ChameleonCharacter, float>();
        static readonly HashSet<PuzzleZone> helpAnnounced = new HashSet<PuzzleZone>();
        static bool holdAnnounced;

        /// <summary>Nombre d'images où un bot a été retenu sur ce palier (tests, journal).</summary>
        public static int HeldBack { get; private set; }

        public static int Humans
        {
            get { int n = 0; foreach (var c in ChameleonCharacter.All) if (c && c.IsHuman) n++; return n; }
        }

        /// <summary>Secondes passées par l'équipe sur le palier en cours.</summary>
        public static float ZoneTime
        {
            get
            {
                var z = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
                if (z != zone) { zone = z; zoneSince = Time.time; engagedSince.Clear(); HeldBack = 0; }
                return Time.time - zoneSince;
            }
        }

        public static void ResetLevel() { zone = null; HeldBack = 0; helpAnnounced.Clear(); holdAnnounced = false; engagedSince.Clear(); }

        /// <summary>L'ordre résout-il l'énigme (à laisser au joueur), ou n'est-ce qu'un déplacement / une protection ?</summary>
        public static bool Solves(ChameleonCharacter bot, BotOrder o)
        {
            switch (o.action)
            {
                case BotAction.HoldTongue: return true;
                case BotAction.Tongue: return !(o.tongueTarget is TongueAnchor);                 // levier, branche ; pas une accroche de passage
                case BotAction.Power:
                    return bot.Id == CharacterId.Caleo || bot.Id == CharacterId.Caleane;           // Force et Révélation résolvent ; bouclier et vigilance protègent
                default: return false;
            }
        }

        /// <summary>
        /// Le bot peut-il exécuter cet ordre maintenant ? Sinon, <paramref name="why"/> dit ce qu'il fait à la place (il accompagne).
        /// La Force de Caléo n'appartient qu'à lui : il laisse quelques secondes pour regarder, dit ce qu'il va faire, puis agit.
        /// Une révélation (un indice) ou un levier que le joueur pourrait tirer lui-même attendent plus longtemps.
        /// </summary>
        public static bool MayAct(ChameleonCharacter bot, BotOrder o, out string why)
        {
            why = null;
            int humans = Humans;
            if (humans == 0 || !Solves(bot, o)) return true;
            float t = ZoneTime;
            bool force = o.action == BotAction.Power && bot.Id == CharacterId.Caleo;
            float wait = force ? OwnPowerDelay : humans >= 2 ? DiscoveryGroup : DiscoverySolo;
            if (t >= wait || SomeoneEngaged(o.point)) { AnnounceHelp(bot, force); return true; }
            HeldBack++;
            why = "laisse chercher";
            if (!holdAnnounced && t > HoldBubbleAfter)
            {
                holdAnnounced = true;
                WorldBubble.Say(bot, force ? "Regarde bien : ici, c'est ma Force qu'il faut !"
                                           : "Je te laisse chercher… attends-moi près du mécanisme si tu as besoin de moi !", 3.6f);
            }
            return false;
        }

        /// <summary>Un joueur humain attend près du point où le bot doit agir depuis assez longtemps : il compte sur lui.</summary>
        static bool SomeoneEngaged(Vector3 point)
        {
            bool any = false;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || !c.IsHuman) continue;
                Vector3 d = c.Feet - point;
                d.y = 0f;
                if (d.magnitude > EngageRadius) { engagedSince.Remove(c); continue; }
                if (!engagedSince.TryGetValue(c, out float since)) engagedSince[c] = since = Time.time;
                if (Time.time - since >= EngageTime) any = true;
            }
            return any;
        }

        static void AnnounceHelp(ChameleonCharacter bot, bool force)
        {
            if (!zone || HeldBack == 0 || helpAnnounced.Contains(zone)) return;
            helpAnnounced.Add(zone);
            WorldBubble.Say(bot, force ? "Ma Force, maintenant !" : "Je m'en occupe !", 2.2f);
        }

        /// <summary>À la place : rester près du joueur humain le plus proche, tourné vers lui (il voit qu'on l'accompagne).</summary>
        public static BotOrder Accompany(ChameleonCharacter bot, string why)
        {
            ChameleonCharacter human = null;
            float best = float.MaxValue;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || !c.IsHuman || c.IsRespawning) continue;
                float d = (c.Feet - bot.Feet).sqrMagnitude;
                if (d < best) { best = d; human = c; }
            }
            if (!human) return BotOrder.Idle(why);
            if ((bot.Feet - human.Feet).magnitude <= Companion + 1.2f) return BotOrder.Stay(bot.Feet, human.Center, why);
            float angle = 150f + 40f * (int)bot.Id;                         // chacun sa place autour du joueur
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * human.transform.forward * Companion;
            return BotOrder.MoveTo(human.Feet + offset, 1.2f, note: why);
        }
    }
}
