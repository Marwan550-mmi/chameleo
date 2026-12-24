using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    public enum BotAction { Idle, MoveTo, Stay, Power, Tongue, Jump, Swing, HoldTongue, ReleaseTongue, Board }

    /// <summary>Ordre donné à un bot par le palier en cours (recalculé à chaque image, sans mémoire cachée).</summary>
    public struct BotOrder
    {
        public BotAction action;
        public Vector3 point;
        public float tolerance;
        public Vector3 lookAt;
        public ITongueTarget tongueTarget;
        public Vector3 landing;
        public bool camouflage;
        public bool direct;
        public TongueAnchor[] anchors;
        public string note;
        /// <summary>Attente libre (rien à tenir ni à surveiller) : le bot peut se rapprocher d'un coéquipier retenu au bord de l'image.</summary>
        public bool flexible;

        public static BotOrder Idle(string note = null) => new BotOrder { action = BotAction.Idle, note = note };
        public static BotOrder MoveTo(Vector3 p, float tolerance = 0.6f, bool camouflage = false, bool direct = false, string note = null)
            => new BotOrder { action = BotAction.MoveTo, point = p, tolerance = tolerance, camouflage = camouflage, direct = direct, note = note };
        public static BotOrder Stay(Vector3 p, Vector3 look, string note = null)
            => new BotOrder { action = BotAction.Stay, point = p, tolerance = 0.5f, lookAt = look, note = note };
        /// <summary>Attente souple (voir <see cref="flexible"/>) : à réserver aux attentes où le bot n'a rien à tenir ni à couvrir.</summary>
        public static BotOrder Wait(Vector3 p, Vector3 look, string note = null)
            => new BotOrder { action = BotAction.Stay, point = p, tolerance = 0.5f, lookAt = look, note = note, flexible = true };
        public static BotOrder Power(Vector3 stand, Vector3 look, string note = null)
            => new BotOrder { action = BotAction.Power, point = stand, tolerance = 0.35f, lookAt = look, note = note };
        public static BotOrder Tongue(Vector3 stand, ITongueTarget target, string note = null)
            => new BotOrder { action = BotAction.Tongue, point = stand, tolerance = 0.5f, tongueTarget = target, note = note };
        public static BotOrder Jump(Vector3 takeoff, Vector3 landing, string note = null)
            => new BotOrder { action = BotAction.Jump, point = takeoff, tolerance = 0.3f, landing = landing, note = note };
        public static BotOrder Swing(Vector3 takeoff, TongueAnchor[] anchors, Vector3 landing, string note = null)
            => new BotOrder { action = BotAction.Swing, point = takeoff, tolerance = 0.45f, anchors = anchors, landing = landing, note = note };
        public static BotOrder Hold(Vector3 stand, ITongueTarget target, string note = null)
            => new BotOrder { action = BotAction.HoldTongue, point = stand, tolerance = 0.45f, tongueTarget = target, note = note };
        public static BotOrder Release(string note = null) => new BotOrder { action = BotAction.ReleaseTongue, note = note };
        public static BotOrder Board(Vector3 point, string note = null) => new BotOrder { action = BotAction.Board, point = point, tolerance = 0.9f, note = note };
    }

    /// <summary>
    /// Chef d'orchestre d'une map : fait apparaître les quatre caméléons (humains ou bots selon la session),
    /// enchaîne les paliers, gère les points de contrôle, la victoire et la transition vers la map suivante.
    /// </summary>
    public class LevelDirector : MonoBehaviour
    {
        public static LevelDirector Current { get; private set; }

        public string levelTitle = "Map 2 — Les chutes d'émeraude";
        public string nextScene = "Niveau03_GrottesLumiere";
        public PuzzleZone[] zones = new PuzzleZone[0];
        public SpawnGroup startSpawn;
        [Tooltip("Faux dans les tests qui placent eux-mêmes les caméléons")] public bool spawnParty = true;
        public bool autoTransition = true;
        [Tooltip("Ambiance sonore de la map (forêt, chutes, grotte, canopée)")] public Ambience ambience = Ambience.Water;
        [Tooltip("Maps sombres (grottes) : petite lumière douce portée par chaque caméléon pour qu'il reste lisible ; 0 = aucune")]
        public float characterGlow;
        [Tooltip("Rayon coopératif (m) : au-delà, s'éloigner du groupe est freiné (CoopGroup) ; propre à chaque map")] public float coopSpread = 9f;
        public float victoryDuration = 7f;

        /// <summary>Suite de la campagne (MapCatalog) ; à défaut, la scène réglée dans la map (map hors campagne, tests).</summary>
        public string NextScene => MapCatalog.NextOf(gameObject.scene.name) ?? nextScene;

        public int CurrentIndex { get; private set; }
        public PuzzleZone CurrentZone => CurrentIndex < zones.Length ? zones[CurrentIndex] : null;
        public bool LevelFinished { get; private set; }
        public float StartTime { get; private set; }
        public int Falls { get; private set; }
        public int Rescues { get; private set; }
        public readonly List<ChameleonCharacter> Party = new List<ChameleonCharacter>();

        void Awake()
        {
            Current = this;
            ObjectiveTracker.Reset();                 // nouvelle map : objectifs et anti-doublons repartent de zéro
            NotificationCenter.Reset();
            BotPacing.ResetLevel();
            // la jauge suit la campagne ; une nouvelle partie repart de zéro (rien n'est repris d'une partie précédente)
            if (AffectionGauge.BeginLevel(MapCatalog.IndexOf(gameObject.scene.name), MapCatalog.Maps.Length)) TrialTeaser.ForgetSeen();
            Physics.IgnoreLayerCollision(Layers.Character, Layers.Character, true);   // les caméléons ne se bloquent pas entre eux
            if (Layers.Occluder >= 0) for (int l = 0; l < 32; l++) Physics.IgnoreLayerCollision(Layers.Occluder, l, true);
            ChameleonCharacter.CheckpointProvider = CheckpointFor;
            GameEvents.CharacterFell += OnFell;
            GameEvents.CharacterRescued += OnRescued;
        }

        void OnFell(ChameleonCharacter c) => Falls++;
        void OnRescued(ChameleonCharacter a, ChameleonCharacter b) => Rescues++;

        void OnDestroy()
        {
            GameEvents.CharacterFell -= OnFell;
            GameEvents.CharacterRescued -= OnRescued;
            if (Current != this) return;
            Current = null;
            ChameleonCharacter.CheckpointProvider = null;
        }

        void Start()
        {
            StartTime = Time.time;
            if (!GetComponent<LivingDecor>()) gameObject.AddComponent<LivingDecor>();   // végétation qui ploie, cristaux qui s'illuminent
            var fader = ScreenFader.Instance;
            if (fader.Alpha > 0.01f) fader.StartCoroutine(fader.Fade(0f, 0.8f));   // jamais d'écran noir à l'arrivée
            if (!GetComponent<TrialDemo>()) gameObject.AddComponent<TrialDemo>();       // le geste attendu, montré sans rien retenir
            if (spawnParty) SpawnParty();
            if (zones.Length > 0) zones[0].Begin();
            AudioManager.PlayAmbience(ProceduralAudio.AmbienceFor(ambience), ambience == Ambience.Water ? 0.25f : 0.32f);
        }

        /// <summary>Faux dans les tests « 4 bots » : sinon le clavier contrôle Caléo si personne n'a rejoint.</summary>
        public static bool DefaultHumanWhenAlone = true;

        public void SpawnParty()
        {
            var roster = CharacterRoster.Load();
            var session = GameSession.Ensure();
            if (DefaultHumanWhenAlone) session.EnsureDefaultHuman();
            for (int i = 0; i < 4; i++)
            {
                var def = roster.characters[i];
                if (def == null || ChameleonCharacter.Find(def.id)) continue;
                var c = CreateCharacter(def, roster.stats);
                var pose = startSpawn ? startSpawn.GetPose(i) : new Pose(transform.position + Vector3.right * (i - 1.5f) * 1.5f, Quaternion.identity);
                c.Teleport(pose.position, pose.rotation);
                if (session) c.SetHumanInput(session.SourceFor(def.id));
                if (characterGlow > 0f) AddGlow(c, characterGlow);
                Party.Add(c);
            }
        }

        /// <summary>Lumière d'appoint d'un caméléon dans le noir : blanc chaud teinté de sa couleur, portée courte, sans ombre.</summary>
        static void AddGlow(ChameleonCharacter c, float intensity)
        {
            var go = new GameObject("Lueur_Personnage");
            go.transform.SetParent(c.transform, false);
            go.transform.localPosition = new Vector3(0f, 1.4f, -0.4f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 3.2f;
            light.intensity = intensity;
            light.color = Color.Lerp(new Color(1f, 0.95f, 0.86f), c.Definition.color, 0.3f);
            light.shadows = LightShadows.None;
        }

        public static ChameleonCharacter CreateCharacter(CharacterDefinition def, CharacterStats stats)
        {
            var go = new GameObject(def.displayName, typeof(CharacterController));
            var c = go.AddComponent<ChameleonCharacter>();
            c.Setup(def, stats);
            return c;
        }

        void Update()
        {
            if (LevelFinished) return;
            var zone = CurrentZone;
            if (zone == null) return;
            if (!zone.IsStarted) zone.Begin();
            if (EndsInFusion) AffectionGauge.Follow(Progress);
            if (zone.IsComplete && CurrentIndex < zones.Length - 1)
            {
                CurrentIndex++;
                zones[CurrentIndex].Begin();
            }
        }

        /// <summary>Dernière map de la campagne : la jauge suit la progression, et la fusion l'attend.</summary>
        bool EndsInFusion => zones[zones.Length - 1] is Level02.RainbowFinale f && f.fusion;

        /// <summary>Part des épreuves réussies, finale non comprise (0 à 1).</summary>
        public float Progress
        {
            get
            {
                if (zones.Length < 2) return 1f;
                float done = 0f;
                for (int i = 0; i < zones.Length - 1; i++) done += zones[i].Progress;
                return done / (zones.Length - 1);
            }
        }

        public Pose? CheckpointFor(ChameleonCharacter c)
        {
            var zone = CurrentZone;
            if (zone && zone.checkpoint)
            {
                var pose = zone.checkpoint.GetPose((int)c.Id);
                // reprise au dernier endroit sûr du palier, sauf règle collective ou bot bloqué sans chemin (il doit vraiment repartir)
                if (zone.KeepsProgressOnFall && c.LastFallReason != BotBrain.NoPathReason && c.Trail.TryFind(pose.position, zone, out var spot))
                    pose.position = spot;
                return pose;
            }
            if (startSpawn) return startSpawn.GetPose((int)c.Id);
            return null;
        }

        /// <summary>Reprend directement à un palier (tests, reprise au point de contrôle).</summary>
        public void JumpToZone(int zoneIndex, bool teleport)
        {
            zoneIndex = Mathf.Clamp(zoneIndex, 0, zones.Length - 1);
            for (int i = 0; i < zoneIndex; i++) zones[i].ForceComplete();
            CurrentIndex = zoneIndex;
            zones[CurrentIndex].Begin();
            if (EndsInFusion) AffectionGauge.Follow(Progress);
            foreach (var c in ChameleonCharacter.All) c.Trail.Clear();
            if (!teleport) return;
            foreach (var c in ChameleonCharacter.All)
            {
                var pose = CheckpointFor(c);
                if (pose.HasValue) c.Teleport(pose.Value.position, pose.Value.rotation);
            }
            if (GroupCamera.Main) GroupCamera.Main.Snap();                       // toute l'équipe a changé de lieu : cadrage posé, pas de zoom qui traîne
        }

        public void FinishLevel()
        {
            if (LevelFinished) return;
            LevelFinished = true;
            GameEvents.RaiseLevelCompleted();
            if (autoTransition) StartCoroutine(EndSequence());
        }

        IEnumerator EndSequence()
        {
            yield return new WaitForSeconds(victoryDuration);
            yield return ScreenFader.Instance.Fade(1f, 1.2f);
            string next = NextScene;
            if (!string.IsNullOrEmpty(next) && Application.CanStreamedLevelBeLoaded(next)) SceneManager.LoadScene(next);
            else yield return ScreenFader.Instance.Fade(0f, 0.8f);
        }
    }
}
