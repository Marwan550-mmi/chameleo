using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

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
    /// 4. danger : les réflexes (bouclier, sauvetage) ne sont jamais retenus, et les déplacements non plus ;
    /// 5. chaque étape franchie rend un peu de temps au joueur pour la suivante : sur une épreuve longue, le délai de découverte était
    ///    écoulé dès la deuxième étape et les bots enchaînaient tout le reste ;
    /// 6. Caléa sent le danger mais ne le montre pas d'elle-même : elle appelle (gemme bleue au-dessus d'elle) et n'agit que si un joueur
    ///    vient près d'elle, ou si personne ne répond.
    /// Plus il y a de joueurs humains, plus les bots les laissent faire. Sans joueur humain (démo), rien ne change.
    /// </summary>
    public static class BotPacing
    {
        public const float DiscoverySolo = 25f, DiscoveryGroup = 35f, OwnPowerDelay = 7f, EngageTime = 3.5f, EngageRadius = 5f, Companion = 2.8f,
                           NextStepSolo = 12f, NextStepGroup = 18f, NextOwnPower = 4f, AskRadius = 3f, AskTime = 1f, WarnPatience = 6f, StillSensing = 1.5f;

        static PuzzleZone zone;
        static float zoneSince;
        static readonly Dictionary<ChameleonCharacter, float> engagedSince = new Dictionary<ChameleonCharacter, float>();
        static readonly HashSet<PuzzleZone> helpAnnounced = new HashSet<PuzzleZone>();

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

        public static void ResetLevel()
        {
            zone = null; HeldBack = 0; steps = 0; sensedAt = sensedSince = askedSince = -99f;
            helpAnnounced.Clear(); engagedSince.Clear(); reach.Clear();
        }

        static int steps;
        static float stepSince;

        /// <summary>Secondes passées sur l'étape en cours de l'épreuve ; <paramref name="later"/> : ce n'est plus la première.</summary>
        static float StepTime(out bool later)
        {
            var before = zone;
            float t = ZoneTime;
            int done = zone ? zone.StepsDone : 0;
            if (before != zone) { steps = done; stepSince = zoneSince; }
            if (done != steps) { if (done > steps) stepSince = Time.time; steps = done; }
            later = stepSince > zoneSince;
            return later ? Time.time - stepSince : t;
        }

        static float sensedSince = -99f, sensedAt = -99f, askedSince = -99f;

        /// <summary>
        /// Caléa (bot) sent un danger : montre-t-elle déjà ce qu'elle voit ? Oui dès qu'un joueur reste une seconde à côté d'elle, ou si
        /// personne ne vient ; sinon la Vigilance, son seul rôle dans l'énigme, se déclencherait sans que personne ne l'ait voulue.
        /// </summary>
        public static bool MayWarn(ChameleonCharacter calea)
        {
            if (Humans == 0) return true;
            float now = Time.time;
            if (now - sensedAt > StillSensing) { sensedSince = now; askedSince = -99f; }
            sensedAt = now;
            bool near = false;
            foreach (var c in ChameleonCharacter.All)
                if (c && c.IsHuman && !c.IsRespawning && (c.Feet - calea.Feet).sqrMagnitude < AskRadius * AskRadius) near = true;
            if (!near) askedSince = -99f;
            else if (askedSince < 0f) askedSince = now;
            return near && now - askedSince >= AskTime || now - sensedSince >= WarnPatience;
        }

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
            float t = StepTime(out bool later);
            bool force = o.action == BotAction.Power && bot.Id == CharacterId.Caleo;
            float wait = force ? later ? NextOwnPower : OwnPowerDelay
                       : later ? humans >= 2 ? NextStepGroup : NextStepSolo
                       : humans >= 2 ? DiscoveryGroup : DiscoverySolo;
            if (t >= wait || SomeoneEngaged(o.point)) { AnnounceHelp(bot, force); return true; }
            HeldBack++;
            why = "laisse chercher";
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
            // joueur hors d'atteinte (de l'autre côté d'un ravin, pont levé) : le bot l'attend sur place, tourné vers lui ; sinon il
            // marchait jusqu'au bord, s'y croyait bloqué et sautait pour se dégager (test M1_Palier6_apres_une_longue_attente…)
            if (!Reachable(bot, human)) return BotOrder.Stay(bot.Feet, human.Center, why);
            float angle = 150f + 40f * (int)bot.Id;                         // chacun sa place autour du joueur
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * human.transform.forward * Companion;
            return BotOrder.MoveTo(human.Feet + offset, 1.2f, note: why);
        }

        const float ReachCheckEvery = 1f;
        /// <summary>Écart toléré entre un caméléon et le NavMesh le plus proche ; pas d'échantillonnage du sol le long du chemin ;
        /// marche plus haute qu'un pas (au-delà, c'est un vide ou un mur) ; profondeur cherchée sous le chemin.</summary>
        const float SnapTolerance = 1.2f, GroundStep = 0.5f, MaxStepHeight = 0.8f, GroundProbe = 1.6f;
        static readonly Dictionary<ChameleonCharacter, (float until, bool ok)> reach = new Dictionary<ChameleonCharacter, (float, bool)>();
        static NavMeshPath reachPath;

        /// <summary>
        /// Le bot peut-il marcher jusqu'au joueur ? Un chemin complet du NavMesh ne suffit pas : le NavMesh garde le passage d'un
        /// pont levé (ou se raccroche de l'autre côté d'un ravin). Le sol doit exister tout du long, sans marche plus haute qu'un pas.
        /// Recalculé au plus une fois par seconde et par bot.
        /// </summary>
        static bool Reachable(ChameleonCharacter bot, ChameleonCharacter human)
        {
            if (reach.TryGetValue(bot, out var known) && Time.time < known.until) return known.ok;
            reachPath ??= new NavMeshPath();
            bool ok = NavMesh.SamplePosition(bot.Feet, out var a, SnapTolerance, NavMesh.AllAreas)
                      && NavMesh.SamplePosition(human.Feet, out var b, SnapTolerance, NavMesh.AllAreas)
                      && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, reachPath)
                      && reachPath.status == NavMeshPathStatus.PathComplete
                      && GroundAlong(reachPath.corners);
            reach[bot] = (Time.time + ReachCheckEvery, ok);
            return ok;
        }

        /// <summary>Sol solide sous chaque point du chemin (tous les 50 cm), sans saut de hauteur d'un point au suivant.</summary>
        static bool GroundAlong(Vector3[] corners)
        {
            float? previous = null;
            for (int i = 1; i < corners.Length; i++)
            {
                float length = Vector3.Distance(corners[i - 1], corners[i]);
                for (float d = 0f; d <= length; d += GroundStep)
                {
                    Vector3 p = Vector3.Lerp(corners[i - 1], corners[i], length > 0f ? d / length : 0f);
                    if (!Physics.Raycast(p + Vector3.up * MaxStepHeight, Vector3.down, out var hit, MaxStepHeight + GroundProbe,
                                         Layers.SolidMask, QueryTriggerInteraction.Ignore)) return false;
                    if (previous.HasValue && Mathf.Abs(hit.point.y - previous.Value) > MaxStepHeight) return false;
                    previous = hit.point.y;
                }
            }
            return true;
        }
    }
}
