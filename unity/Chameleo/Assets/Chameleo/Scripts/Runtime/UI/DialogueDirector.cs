using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Répliques des caméléons pendant le jeu : rares, naturelles et fidèles à leur personnalité.
    /// Elles réagissent aux événements (découverte d'un palier, chute, sauvetage, danger repéré, réussite) avec un délai
    /// minimal entre deux répliques, un délai par personnage et sans répéter les dernières phrases.
    /// </summary>
    public class DialogueDirector : MonoBehaviour
    {
        public const float GlobalGap = 25f, CharacterGap = 50f, LongPalier = 90f;

        public static DialogueDirector Instance { get; private set; }
        public static int SpokenCount { get; private set; }

        readonly Dictionary<CharacterId, float> lastSpoke = new Dictionary<CharacterId, float>();
        float lastAny = -100f, palierStart;
        bool encouraged;

        void OnEnable()
        {
            Instance = this;
            GameEvents.PalierStarted += OnPalierStarted;
            GameEvents.PalierCompleted += OnPalierCompleted;
            GameEvents.CharacterFell += OnFell;
            GameEvents.CharacterRescued += OnRescued;
            GameEvents.CharacterDetected += OnDetected;
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            GameEvents.PalierStarted -= OnPalierStarted;
            GameEvents.PalierCompleted -= OnPalierCompleted;
            GameEvents.CharacterFell -= OnFell;
            GameEvents.CharacterRescued -= OnRescued;
            GameEvents.CharacterDetected -= OnDetected;
        }

        /// <summary>Demande de réplique (bots qui appellent le groupe, etc.) : ignorée si quelqu'un vient de parler.</summary>
        public static bool Request(ChameleonCharacter c, DialogueMoment moment, string other = null)
        {
            return Instance && Instance.Speak(c, moment, other, false);
        }

        bool Speak(ChameleonCharacter c, DialogueMoment moment, string other, bool urgent)
        {
            if (!c || LevelDirector.Current && LevelDirector.Current.LevelFinished) return false;
            float now = Time.time;
            if (now - lastAny < (urgent ? 2.5f : GlobalGap)) return false;
            if (!urgent && WorldBubble.Speaking(c.transform)) return false; // « Je surveille les alentours. » effaçait « Il plonge dans 3 s »
            if (HudForet.KeepSpots.Count > 0) return false;                // énigme du gardien : une bulle cacherait une pierre
            if (moment != DialogueMoment.Danger && TrailSign.BubbleWouldHide(c)) return false;
            if (HUD.CenterBusy) return false;                              // un message est déjà au milieu de l'écran
            if (lastSpoke.TryGetValue(c.Id, out float t) && now - t < (urgent ? 4f : CharacterGap)) return false;
            string line = GameText.Line(c.Id, moment, other);
            if (string.IsNullOrEmpty(line)) return false;
            lastAny = now;
            lastSpoke[c.Id] = now;
            SpokenCount++;
            WorldBubble.Show(c.transform, line, BubbleKind.Dialogue, c.Definition.color, 2.6f);
            return true;
        }

        void Later(float delay, System.Action act) => StartCoroutine(Run(delay, act));

        static IEnumerator Run(float delay, System.Action act)
        {
            yield return new WaitForSeconds(delay);
            act();
        }

        /// <summary>Plutôt un bot : on ne fait pas parler un joueur à sa place, sauf s'il n'y a que des joueurs.</summary>
        static ChameleonCharacter Someone(ChameleonCharacter except = null)
        {
            var bots = new List<ChameleonCharacter>();
            var all = new List<ChameleonCharacter>();
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c == except || c.State == CharacterState.InWater) continue;
                all.Add(c);
                if (!c.IsHuman) bots.Add(c);
            }
            var pool = bots.Count > 0 ? bots : all;
            return pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : null;
        }

        void OnPalierStarted(int index, string title)
        {
            palierStart = Time.time;
            encouraged = false;
            if (Random.value < 0.25f) Later(5f, () => Speak(Someone(), DialogueMoment.Discovery, null, false));
        }

        void OnPalierCompleted(int index, string title)
        {
            if (Random.value < 0.35f) Later(1.2f, () => Speak(Someone(), DialogueMoment.Success, null, true));
        }

        void OnFell(ChameleonCharacter c)
        {
            if (Random.value < 0.25f) Later(0.8f, () => Speak(Someone(c), DialogueMoment.Encourage, null, false));
        }

        void OnRescued(ChameleonCharacter saved, ChameleonCharacter rescuer)
        {
            // le sauvetage est déjà annoncé au milieu de l'écran (HUD) : pas de remerciement en plus pour le même événement
        }

        void OnDetected(ChameleonCharacter c)
        {
            var calea = ChameleonCharacter.Find(CharacterId.Calea);
            Later(0.4f, () => Speak(calea && calea != c ? calea : Someone(c), DialogueMoment.Danger, null, true));
        }

        void Update()
        {
            if (encouraged || palierStart <= 0f || Time.time - palierStart < LongPalier) return;
            if (Speak(Someone(), DialogueMoment.Encourage, null, false)) encouraged = true;
        }
    }
}
