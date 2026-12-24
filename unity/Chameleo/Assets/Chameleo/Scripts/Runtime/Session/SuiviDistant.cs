using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>
    /// Lien avec le tableau de bord de l'équipe (chameleo-avis.vercel.app/dashboard) :
    /// - reçoit les réglages (niveau imposé, couleurs, recharge des pouvoirs, volumes, message) et les ordres immédiats ;
    /// - envoie le résultat de chaque niveau joué (durée, chutes, sauvetages…), sans aucune donnée personnelle.
    /// Couleurs et recharge s'appliquent au chargement d'une scène, jamais au milieu d'un niveau. Sans réseau, le jeu continue avec les
    /// derniers réglages reçus. Inactif dans l'éditeur, en démo, en tournage et sur localhost. Adresse : window.CHAMELEO_DASHBOARD
    /// dans config.js (« off » pour couper).
    /// </summary>
    public class SuiviDistant : MonoBehaviour
    {
        const string DefaultUrl = "https://chameleo-avis.vercel.app", SavedConfig = "chameleo.suivi.reglages";
        const float PollDelay = 10f, SnapshotDelay = 2f;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string ChameleoSuiviAdresse();
        [DllImport("__Internal")] static extern void ChameleoSuiviDepart(string url, string text);
#else
        static string ChameleoSuiviAdresse() => "";
        static void ChameleoSuiviDepart(string url, string text) { }
#endif

        // ------------------------------------------------------------------ messages (mêmes noms que l'API)

        [Serializable] public class Couleurs
        {
            public string caleo = "", calea = "", caleon = "", caleane = "";
            public string Of(CharacterId id) => id == CharacterId.Caleo ? caleo : id == CharacterId.Calea ? calea : id == CharacterId.Caleon ? caleon : caleane;
        }

        [Serializable] public class Reglages
        {
            public int niveau = -1;
            public Couleurs couleurs = new Couleurs();
            public string recharge = "normale";
            public int musique = -1, effets = -1;
            public string message = "";
        }

        [Serializable] public class Commande { public string id = "", action = ""; public int niveau = -1; }
        [Serializable] public class Config { public string maj = ""; public Reglages reglages = new Reglages(); public Commande commande = new Commande(); }

        [Serializable] public class Partie
        {
            public string id, statut, niveau;
            public List<string> persos = new List<string>();
            public int duree, ecoule, paliers, paliersTotal, chutes, sauvetages, eclats;
        }

        // ------------------------------------------------------------------ état

        string url;
        Config config = new Config();
        bool received;                       // première réponse du serveur : son ordre immédiat est ancien, on ne l'exécute pas
        string lastCommand = "", pendingMessage = "", appliedLook = "";
        readonly Color[] baseColor = new Color[4];
        readonly float[] baseCooldown = new float[4];
        CharacterRoster roster;

        LevelDirector level;
        Partie game;
        float gameStart, nextSnapshot;
        int shardsAtStart;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Application.isEditor) return;
            string address = ChameleoSuiviAdresse();
            string page = Application.absoluteURL ?? "";
            bool local = page.Contains("//localhost") || page.Contains("//127.0.0.1");
            if (address == "off" || (string.IsNullOrEmpty(address) && local)) return;
            var go = new GameObject("SuiviDistant");
            DontDestroyOnLoad(go);
            go.AddComponent<SuiviDistant>().Init((string.IsNullOrEmpty(address) ? DefaultUrl : address).TrimEnd('/'));
        }

        void Init(string address)
        {
            url = address;
            try { Receive(PlayerPrefs.GetString(SavedConfig, ""), false); }
            catch (Exception e) { Debug.LogWarning("[Chaméléo] Réglages enregistrés illisibles : " + e.Message); }
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameEvents.LevelCompleted += OnLevelCompleted;
        }

        void Start()
        {
            // démonstration, captures et tournage : pas de vrais joueurs
            if (!GameSession.NetworkEnabled || !LevelDirector.DefaultHumanWhenAlone || FindFirstObjectByType<DemoMode>()) { Destroy(gameObject); return; }
            StartCoroutine(Poll());
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameEvents.LevelCompleted -= OnLevelCompleted;
        }

        // ------------------------------------------------------------------ réglages reçus

        IEnumerator Poll()
        {
            while (true)
            {
                using (var r = UnityWebRequest.Get(url + "/api/jeu"))
                {
                    r.timeout = 8;
                    yield return r.SendWebRequest();
                    if (r.result == UnityWebRequest.Result.Success)
                    {
                        try { Receive(r.downloadHandler.text, true); }
                        catch (Exception e) { Debug.LogWarning("[Chaméléo] Réglages à distance illisibles : " + e.Message); }
                    }
                }
                yield return new WaitForSecondsRealtime(PollDelay);
            }
        }

        void Receive(string json, bool live)
        {
            if (string.IsNullOrEmpty(json)) return;
            var next = JsonUtility.FromJson<Config>(json);
            if (next == null || next.reglages == null || next.commande == null) return;
            bool changed = next.maj != config.maj;
            var before = config.reglages;
            config = next;
            var s = next.reglages;
            if (changed)
            {
                MapCatalog.Impose(s.niveau);
                if (s.musique >= 0 && s.musique != before.musique) UISettings.MusicVolume = s.musique / 100f;
                if (s.effets >= 0 && s.effets != before.effets) UISettings.SfxVolume = s.effets / 100f;
            }
            if (!live) return;

            if (changed)
            {
                if (s.message != before.message) pendingMessage = s.message;
                PlayerPrefs.SetString(SavedConfig, json);
                PlayerPrefs.Save();
                RefreshHome();
            }
            bool order = received && !string.IsNullOrEmpty(next.commande.id) && next.commande.id != lastCommand;
            received = true;
            lastCommand = next.commande.id;
            if (order) StartCoroutine(Execute(next.commande));
        }

        /// <summary>Accueil au repos : on le recharge pour montrer tout de suite les nouvelles couleurs.</summary>
        void RefreshHome()
        {
            if (Look(config.reglages) == appliedLook) return;
            var title = FindFirstObjectByType<TitleScreen>();
            var session = GameSession.Instance;
            if (title && title.Current == TitleScreen.Page.Home && (!session || session.HumanCount == 0)) SceneManager.LoadScene(MapCatalog.Home);
        }

        IEnumerator Execute(Commande c)
        {
            string scene = c.action == "accueil" ? MapCatalog.Home
                : c.action == "lancer" && c.niveau >= 0 && c.niveau < MapCatalog.Maps.Length ? MapCatalog.Maps[c.niveau].scene : null;
            if (scene == null || !Application.CanStreamedLevelBeLoaded(scene)) yield break;
            if (c.action == "lancer")
            {
                MapCatalog.Select(c.niveau);
                var title = FindFirstObjectByType<TitleScreen>();
                if (title) { title.Launch(scene); yield break; }   // à l'accueil : même départ que le bouton « Jouer », histoire comprise
            }
            yield return ScreenFader.Instance.Fade(1f, 0.5f);
            Time.timeScale = 1f;                                   // le jeu était peut-être en pause
            AudioListener.pause = false;
            UIBlur.Set(0f, 0f);
            SceneManager.LoadScene(scene);
            yield return null;
            yield return ScreenFader.Instance.Fade(0f, 0.8f);
        }

        // ------------------------------------------------------------------ couleurs et pouvoirs (au chargement d'une scène)

        static string Look(Reglages s) => s.recharge + s.couleurs.caleo + "/" + s.couleurs.calea + "/" + s.couleurs.caleon + "/" + s.couleurs.caleane;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            string look = Look(config.reglages);
            if (look == appliedLook) return;
            if (!roster)
            {
                roster = CharacterRoster.UseRuntimeCopy();
                foreach (var d in roster.characters)
                    if (d) { baseColor[(int)d.id] = d.color; baseCooldown[(int)d.id] = d.power.cooldown; }
            }
            float pace = config.reglages.recharge == "rapide" ? 0.6f : config.reglages.recharge == "lente" ? 1.5f : 1f;
            foreach (var d in roster.characters)
            {
                if (!d) continue;
                d.power.cooldown = baseCooldown[(int)d.id] * pace;
                bool custom = ColorUtility.TryParseHtmlString(config.reglages.couleurs.Of(d.id), out var color);
                var target = custom ? color : baseColor[(int)d.id];
                if (custom || target != d.color) CharacterTint.Apply(d, custom ? color : (Color?)null);
                d.color = target;
            }
            appliedLook = look;
        }

        // ------------------------------------------------------------------ partie en cours

        void Update()
        {
            var current = LevelDirector.Current;
            if (!ReferenceEquals(current, level))                  // références : un niveau détruit « vaut » null pour Unity
            {
                if (game != null) Send("abandon");                // niveau quitté ou recommencé avant la victoire
                level = current;
                if (level) Begin();
            }
            if (!level) return;
            if (pendingMessage.Length > 0 && Time.timeSinceLevelLoad > 3f)
            {
                NotificationCenter.Post(NoticeKind.Info, pendingMessage, UITheme.Sun);
                pendingMessage = "";
            }
            if (game == null || Time.unscaledTime < nextSnapshot) return;
            nextSnapshot = Time.unscaledTime + SnapshotDelay;
            Snapshot();
            ChameleoSuiviDepart(url + "/api/parties", Json("abandon"));
        }

        void Begin()
        {
            game = new Partie { id = Guid.NewGuid().ToString("N"), niveau = level.gameObject.scene.name };
            gameStart = Time.realtimeSinceStartup;
            nextSnapshot = Time.unscaledTime + SnapshotDelay;
            shardsAtStart = ColorShard.FoundIn(game.niveau);
            Snapshot();
            StartCoroutine(Post(Json("debut")));
        }

        void Snapshot()
        {
            if (!level) return;
            game.duree = Mathf.Max(0, Mathf.RoundToInt(Time.time - level.StartTime));
            game.paliersTotal = level.zones.Length;
            game.paliers = level.LevelFinished ? level.zones.Length : level.CurrentIndex;
            game.chutes = level.Falls;
            game.sauvetages = level.Rescues;
            game.eclats = Mathf.Max(0, ColorShard.FoundIn(game.niveau) - shardsAtStart);   // seulement ceux trouvés dans cette partie
            var session = GameSession.Instance;
            if (!session) return;
            foreach (var slot in session.Slots)                     // un joueur peut arriver en cours de partie
            {
                string key = slot.id.ToString().ToLowerInvariant();
                if (slot.IsReserved && !game.persos.Contains(key)) game.persos.Add(key);
            }
        }

        void OnLevelCompleted()
        {
            if (game == null) return;
            Snapshot();
            Send("fin");
        }

        void Send(string status)
        {
            StartCoroutine(Post(Json(status)));
            ChameleoSuiviDepart("", "");
            game = null;
        }

        string Json(string status)
        {
            game.statut = status;
            game.ecoule = Mathf.RoundToInt(Time.realtimeSinceStartup - gameStart);
            return JsonUtility.ToJson(game);
        }

        IEnumerator Post(string json)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                using (var r = new UnityWebRequest(url + "/api/parties", UnityWebRequest.kHttpVerbPOST))
                {
                    r.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)) { contentType = "text/plain" };   // pas de pré-requête CORS
                    r.downloadHandler = new DownloadHandlerBuffer();
                    r.timeout = 10;
                    yield return r.SendWebRequest();
                    if (r.result == UnityWebRequest.Result.Success || (r.responseCode >= 400 && r.responseCode < 500)) yield break;
                }
                yield return new WaitForSecondsRealtime(5f);
            }
        }
    }
}
