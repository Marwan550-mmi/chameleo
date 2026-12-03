using System.Collections.Generic;
using Chameleo.Level01;
using Chameleo.Level02;
using Chameleo.Level03;
using Chameleo.Level04;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Ce que disent les deux voix qui guident (Caléa : dangers ; Caléane : pistes), et quand. Les mots sont dans GameText,
    /// l'affichage dans CaleaGuidePanel :
    /// - Caléa prévient un joueur qui s'approche d'un danger actif (une fois par danger et par palier, sans révéler la solution) ;
    /// - Caléane donne des indices de plus en plus précis si l'équipe bloque : l'indication (début), une lueur sur la bonne piste
    ///   (45 s), puis l'objectif détaillé (90 s) — jamais la solution jouée à leur place ;
    /// - accueil de la grande forêt, puis premières explications (se déplacer, sauter, la langue, le camouflage, chaque pouvoir)
    ///   au moment où le palier en a besoin, une seule fois par joueur et jamais après que le geste a été fait ;
    /// - l'indication du palier pour chaque joueur humain (PuzzleZone.HintFor), redite seulement s'il reste bloqué ;
    /// - un rappel après deux chutes au même endroit.
    /// Les bots n'ont pas besoin d'indications : Caléa ne parle qu'aux joueurs humains (ou à tout le groupe).
    /// </summary>
    public class CaleaTutor : MonoBehaviour
    {
        const float CheckEvery = 0.4f, FirstHintDelay = 2.4f, StuckAgain = 45f, TutorialDelay = 3f;

        readonly HashSet<ChameleonCharacter> hooked = new HashSet<ChameleonCharacter>();
        readonly Dictionary<CharacterId, Vector3> origin = new Dictionary<CharacterId, Vector3>();
        readonly Dictionary<CharacterId, string> lastHint = new Dictionary<CharacterId, string>();
        readonly Dictionary<CharacterId, float> lastHintAt = new Dictionary<CharacterId, float>();
        readonly Dictionary<CharacterId, int> falls = new Dictionary<CharacterId, int>();
        int zoneIndex = -1, stuckLevel;
        readonly HashSet<string> warned = new HashSet<string>();
        float zoneStart, levelStart, next;
        string scene;

        void OnEnable()
        {
            CaleaGuide.ResetLevel();
            levelStart = Time.time;
            scene = gameObject.scene.name;
            GameEvents.CharacterFell += OnFell;
            GameEvents.PowerUsed += OnPower;
        }

        void OnDisable()
        {
            GameEvents.CharacterFell -= OnFell;
            GameEvents.PowerUsed -= OnPower;
        }

        static string Id(string concept, ChameleonCharacter c) => concept + ":" + c.Id;

        void Hook(ChameleonCharacter c)
        {
            if (!c || !hooked.Add(c)) return;
            c.Motor.Jumped += () => { if (c.IsHuman) CaleaGuide.MarkUnderstood(Id("saut", c)); };
            if (c.Tongue) c.Tongue.Attached += _ => { if (c.IsHuman) CaleaGuide.MarkUnderstood(Id("langue", c)); };
        }

        void OnPower(ChameleonCharacter c, PowerType p)
        {
            if (c && c.IsHuman) CaleaGuide.MarkUnderstood(Id("pouvoir", c));
        }

        void OnFell(ChameleonCharacter c)
        {
            if (!c || !c.IsHuman) return;
            falls.TryGetValue(c.Id, out int n);
            falls[c.Id] = ++n;
            if (n != 2) return;
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            string hint = zone ? zone.HintFor(c) : null;
            CaleaGuide.Say($"chute:{scene}:{zoneIndex}:{c.Id}", string.IsNullOrEmpty(hint) ? GameText.FallTip : hint, GuideKind.Reminder, c, 40f);
        }

        void Update()
        {
            if (Time.time < next) return;
            next = Time.time + CheckEvery;
            var dir = LevelDirector.Current;
            var zone = dir ? dir.CurrentZone : null;
            if (!zone || dir.LevelFinished || PauseMenu.Paused) return;
            if (zone.index != zoneIndex)
            {
                zoneIndex = zone.index;
                zoneStart = Time.time;
                lastHint.Clear();
                lastHintAt.Clear();
                falls.Clear();
                warned.Clear();
                stuckLevel = 0;
            }
            ProgressiveHints(zone);
            if (scene == "Niveau01_GrandeForet" && Time.time - levelStart > 2.6f)
                CaleaGuide.Say("bienvenue", GameText.Welcome, GuideKind.Tutorial, null, 9999f, "bienvenue");
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c) continue;
                Hook(c);
                if (!c.IsHuman || c.IsRespawning) continue;
                Learn(c);
                Tutorials(c, zone);
                ZoneHint(c, zone);
                DangerAhead(c);
                FarFromGroup(c);
            }
        }

        /// <summary>Gestes déjà faits : Caléa ne les explique plus.</summary>
        void Learn(ChameleonCharacter c)
        {
            if (!origin.TryGetValue(c.Id, out var o)) origin[c.Id] = o = c.Feet;
            if ((c.Feet - o).sqrMagnitude > 9f) CaleaGuide.MarkUnderstood(Id("bouger", c));
            if (c.IsCamouflaged) CaleaGuide.MarkUnderstood(Id("camouflage", c));
            if (c.State == CharacterState.Swinging) CaleaGuide.MarkUnderstood(Id("langue", c));
        }

        void Tutorials(ChameleonCharacter c, PuzzleZone zone)
        {
            float inZone = Time.time - zoneStart;
            if (Time.time - levelStart > 6f && !CaleaGuide.IsUnderstood(Id("bouger", c)))
                CaleaGuide.Say(Id("tuto-bouger", c), GameText.TutoMove(c), GuideKind.Tutorial, c, 20f, Id("bouger", c));
            if (inZone < TutorialDelay) return;
            if (NeedsJump(zone)) CaleaGuide.Say(Id("tuto-saut", c), GameText.TutoJump(c), GuideKind.Tutorial, c, 40f, Id("saut", c));
            if (NeedsTongue(zone, c)) CaleaGuide.Say(Id("tuto-langue", c), GameText.TutoTongue(c), GuideKind.Tutorial, c, 40f, Id("langue", c));
            if (NeedsCamouflage(zone)) CaleaGuide.Say(Id("tuto-camouflage", c), GameText.TutoCamouflage(c), GuideKind.Tutorial, c, 40f, Id("camouflage", c));
            if (NeedsPower(zone, c)) CaleaGuide.Say(Id("tuto-pouvoir", c), GameText.TutoPower(c), GuideKind.Tutorial, c, 40f, Id("pouvoir", c));
        }

        /// <summary>Indication du palier pour ce joueur : dite au début, quand elle change, puis seulement s'il reste bloqué.</summary>
        void ZoneHint(ChameleonCharacter c, PuzzleZone zone)
        {
            if (Time.time - zoneStart < FirstHintDelay || zone.IsComplete || zone.IsPastExit(c)) return;
            string hint = zone.HintFor(c);
            if (string.IsNullOrEmpty(hint)) return;
            lastHint.TryGetValue(c.Id, out var previous);
            lastHintAt.TryGetValue(c.Id, out float at);
            bool changed = hint != previous;
            if (!changed && Time.time - at < StuckAgain) return;
            if (CaleaGuide.Say($"indice:{scene}:{zone.index}:{c.Id}:{hint}", hint, changed ? GuideKind.Hint : GuideKind.Reminder, c, changed ? 20f : StuckAgain))
            {
                lastHint[c.Id] = hint;
                lastHintAt[c.Id] = Time.time;
            }
        }

        /// <summary>Caléa avertit avant que le danger soit rencontré : danger actif à moins de 6 m d'un joueur.</summary>
        void DangerAhead(ChameleonCharacter c)
        {
            foreach (var d in Registry<IDanger>.All)
            {
                if (d == null || !d.IsDangerActive) continue;
                Vector3 to = d.DangerPosition - c.Feet;
                to.y = 0f;
                if (to.magnitude > 6f) continue;
                string label = string.IsNullOrEmpty(d.DangerLabel) ? "danger" : d.DangerLabel;
                if (!warned.Add(label + ":" + c.Id)) continue;
                CaleaGuide.Say($"danger:{scene}:{zoneIndex}:{label}", GameText.DangerNear(label), GuideKind.Warning, null, 25f);
                return;
            }
        }

        /// <summary>Un joueur humain loin du groupe depuis quelques secondes : rappel discret (la caméra ne le suit plus).</summary>
        void FarFromGroup(ChameleonCharacter c)
        {
            var cam = GroupCamera.Main;
            if (!cam || cam.FarFor(c) < GameplayTuning.StragglerNotice) return;
            CaleaGuide.Say("loin:" + c.Id, GameText.FarFromGroup, GuideKind.Tip, c, 30f);
        }

        /// <summary>Indices de Caléane de plus en plus précis quand l'équipe reste bloquée sur un palier.</summary>
        void ProgressiveHints(PuzzleZone zone)
        {
            if (zone.IsComplete) return;
            float stuck = Time.time - zoneStart;
            bool humans = false;
            foreach (var c in ChameleonCharacter.All) if (c && c.IsHuman && !zone.IsPastExit(c)) humans = true;
            if (!humans) return;
            if (stuckLevel < 1 && stuck > 45f)
            {
                stuckLevel = 1;
                var caleane = ChameleonCharacter.Find(CharacterId.Caleane);
                int shown = 0;
                foreach (var r in zone.GetComponentsInChildren<RevealHint>())
                    if (r.IsRevealRelevant) { r.Reveal(5f, caleane); shown++; }
                if (shown > 0) CaleaGuide.Say($"piste:{scene}:{zone.index}", GameText.LookAtGlow, GuideKind.Hint, null, 60f);
            }
            else if (stuckLevel < 2 && stuck > 90f)
            {
                stuckLevel = 2;
                if (!string.IsNullOrEmpty(zone.objective)) CaleaGuide.Say($"precis:{scene}:{zone.index}", zone.objective, GuideKind.Hint, null, 90f);
            }
        }

        // ------------------------------------------------------------------ ce dont chaque palier a besoin

        static bool NeedsJump(PuzzleZone z) => z is Palier1Couleurs || z is Palier1Feuilles || z is Palier1Nenuphars || z is Palier7Poissons
                                               || z is Palier6NenupharCirculaire;

        static bool NeedsTongue(PuzzleZone z, ChameleonCharacter c) =>
            z is CrossingCourse && !(z is Palier4Leviers && c.Id != CharacterId.Caleo) || z is Palier3Langues;

        static bool NeedsCamouflage(PuzzleZone z) => z is ShelterCrossing || z is Palier4Serpents;

        static bool NeedsPower(PuzzleZone z, ChameleonCharacter c)
        {
            switch (c.Id)
            {
                case CharacterId.Caleo:
                    return z is Palier2CristalBloquant || z is Palier6PontPierre || z is Palier4Leviers || z is Palier2Rondins || z is Palier4PontVent;
                case CharacterId.Caleane:
                    return z.WantsReveal;
                case CharacterId.Calea:
                    return z is ShelterCrossing || z is Palier1Couleurs || z is Palier1Feuilles || z is Palier4Serpents;
                default:
                    return z is ShelterCrossing || z is Palier4Serpents;
            }
        }
    }
}
