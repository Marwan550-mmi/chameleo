using System.Collections;
using System.Linq;
using Chameleo.Level02;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Maps intégrées en décembre 2026 depuis les reprises Blender : map 1 « La grande forêt » (niveau_01.blend) et nouvelle map 3
    /// « Les grottes de cristal » (niveau_03.blend). Chaque palier joué par quatre bots dans la vraie scène, puis la finale.
    /// </summary>
    public class NouvellesMapsTests
    {
        const string Map1 = "Niveau01_GrandeForet", Map3 = "Niveau03_GrottesLumiere";

        [SetUp] public void SetUp() => TestKit.Setup();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
        }

        static IEnumerator Load(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            Assert.IsNotNull(LevelDirector.Current, $"scène {scene} chargée");
        }

        static IEnumerator Scene(string scene, int zones)
        {
            yield return Load(scene);
            yield return TestKit.Wait(0.6f);
            Assert.AreEqual(zones, LevelDirector.Current.zones.Length, "paliers et finale");
            foreach (var c in ChameleonCharacter.All)
            {
                Assert.IsTrue(c.Motor.IsGrounded, $"{c.DisplayName} posé au sol au départ ({c.Feet})");
                Assert.IsFalse(c.Visual.IsPlaceholder, $"{c.DisplayName} : modèle définitif");
            }
        }

        static IEnumerator PlayZone(string scene, int index, float timeout)
        {
            yield return Load(scene);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(index, true);
            Time.timeScale = 3f;
            var zone = dir.zones[index];
            float start = Time.time;
            yield return TestKit.WaitUntil(() => zone.IsComplete, timeout);
            Time.timeScale = 1f;
            string status = string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.State} {c.Feet} « {c.Bot.Status} »"));
            Debug.Log($"{scene} PALIER {zone.index} ({zone.title}) : {(zone.IsComplete ? "réussi" : "ÉCHEC")} en {Time.time - start:0} s de jeu — chutes {dir.Falls} — {status}");
            Assert.IsTrue(zone.IsComplete, $"{scene}, palier {zone.index} « {zone.title} » non terminé par les bots. État : {status}");
        }

        static IEnumerator Finale(string scene, int index)
        {
            yield return Load(scene);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(index, true);
            Time.timeScale = 3f;
            var finale = (RainbowFinale)dir.zones[index];
            yield return TestKit.WaitUntil(() => dir.LevelFinished, 150f);
            Time.timeScale = 1f;
            Assert.IsTrue(finale.FinaleStarted && dir.LevelFinished, "les quatre bots rejoignent leurs socles et la map se termine");
            Assert.That(finale.RainbowProgress, Is.EqualTo(1f).Within(0.01f), "arc-en-ciel complet");
        }

        // ------------------------------------------------------------------ voix qui guident (Caléa : dangers ; Caléane : pistes)

        [UnityTest, Timeout(600000)]
        public IEnumerator Guide_Calea_dangers_Caleane_pistes_avec_un_joueur_dans_la_grande_foret()
        {
            CaleaGuide.ResetAll();
            WorldBubble.History.Clear();
            SceneManager.LoadScene("Niveau01_GrandeForet");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            var input = new ProgrammableInputSource(ControllerKind.Phone);
            caleo.SetHumanInput(input);                                   // un joueur sur téléphone qui ne fait rien : il a besoin d'aide
            var spoken = new System.Collections.Generic.List<CaleaGuide.Line>();
            CaleaGuide.Spoken += spoken.Add;
            try
            {
                yield return TestKit.Wait(30f);
            }
            finally { CaleaGuide.Spoken -= spoken.Add; }

            string all = string.Join(" | ", spoken.Select(l => $"{l.kind}:{l.text}"));
            Debug.Log("CALEA_GUIDE " + all);
            Assert.GreaterOrEqual(spoken.Count, 3, "Caléa accueille, explique et guide le joueur : " + all);
            Assert.IsTrue(spoken.Any(l => l.kind == GuideKind.Tutorial), "premières explications données par Caléa");
            Assert.IsTrue(spoken.Any(l => l.text.StartsWith("Caléo, ")), "Caléa s'adresse au joueur par le prénom de son caméléon");
            for (int i = 1; i < spoken.Count; i++)
                Assert.AreNotEqual(spoken[i - 1].text, spoken[i].text, "jamais deux fois la même indication de suite");

            // aucune autre source d'indication : pas de bulle « indice » dans le décor, pas de consigne dans les répliques des autres
            Assert.IsFalse(WorldBubble.History.Any(b => b.kind == BubbleKind.Hint), "plus aucune bulle d'indice anonyme : " +
                           string.Join(" | ", WorldBubble.History.Where(b => b.kind == BubbleKind.Hint).Select(b => b.anchor + ":" + b.text)));
            string[] orders = { "Par ici", "Suivez", "Lance", "Utilise", "Mettez-vous", "Attention", "Restez", "Sautez", "Camoufle" };
            var others = WorldBubble.History.Where(b => b.kind == BubbleKind.Dialogue && b.anchor != "Caléa").ToList();
            foreach (var b in others)
                Assert.IsFalse(orders.Any(o => b.text.Contains(o)), $"{b.anchor} ne guide pas : « {b.text} »");

            // l'objectif affiché porte le portrait de Caléa
            var hud = Object.FindFirstObjectByType<HUD>();
            var portrait = hud.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Portrait_Caleane" && t.parent && t.parent.name == "Pastille");
            Assert.IsNotNull(portrait, "portrait de Caléane (pistes) sur l'objectif");
            Assert.IsTrue(portrait.gameObject.activeInHierarchy, "l'objectif est présenté par Caléane");
            Assert.IsNotNull(CaleaGuidePanel.Instance, "zone de Caléa dans le HUD");
        }

        // ------------------------------------------------------------------ map 1 — La grande forêt

        [UnityTest] public IEnumerator M1_Scene_six_paliers_et_cameleons_au_sol() { yield return Scene(Map1, 6); }
        [UnityTest] public IEnumerator M1_Palier1_pierres_de_couleur_Caleo_stabilise_l_orange() { yield return PlayZone(Map1, 0, 160f); }
        [UnityTest] public IEnumerator M1_Palier2_branche_levier_et_pont_levis() { yield return PlayZone(Map1, 1, 160f); }
        [UnityTest] public IEnumerator M1_Palier3_esprit_et_buissons() { yield return PlayZone(Map1, 2, 200f); }
        [UnityTest] public IEnumerator M1_Palier4_Caleo_traverse_et_tire_le_bon_levier() { yield return PlayZone(Map1, 3, 200f); }
        [UnityTest, Timeout(600000)] public IEnumerator M1_Palier5_gardien_du_pont_chaque_pouvoir_compte() { yield return GuardianBridge(); }
        [UnityTest] public IEnumerator M1_Finale_coeur_de_la_foret() { yield return Finale(Map1, 5); }

        /// <summary>
        /// Gardien du pont joué par les quatre bots : Caléa le repère, Caléon déploie le dôme, Caléane révèle la rune, Caléo la brise ;
        /// le gardien s'endort et tout le monde passe. Sans la rune révélée, la Force de Caléo ne doit rien briser.
        /// </summary>
        static IEnumerator GuardianBridge()
        {
            yield return Load(Map1);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(4, true);
            var zone = (Chameleo.Level01.Palier5Gardien)dir.zones[4];
            Assert.IsNotNull(zone.guardian, "gardien posé sur le menhir");
            Assert.IsTrue(zone.barrier && zone.barrier.locked, "barrage verrouillé tant que la rune est cachée");
            var used = new System.Collections.Generic.List<string>();
            System.Action<ChameleonCharacter, PowerType, int> log = (c, p, n) => { if (zone.IsStarted && !zone.IsComplete) used.Add($"{p}@{Time.time:0.0}"); };
            GameEvents.PowerHit += log;
            int volleysBlocked = 0;
            Time.timeScale = 3f;
            float start = Time.time;
            try
            {
                yield return TestKit.WaitUntil(() => zone.IsComplete, 200f);
                volleysBlocked = zone.guardian.Volleys;
            }
            finally { GameEvents.PowerHit -= log; Time.timeScale = 1f; }
            string order = string.Join(", ", used);
            Debug.Log($"M1_GARDIEN {(zone.IsComplete ? "réussi" : "ÉCHEC")} en {Time.time - start:0} s de jeu — salves {volleysBlocked} — chutes {dir.Falls} — pouvoirs : {order}");
            Assert.IsTrue(zone.IsComplete, "les bots franchissent le pont du gardien : " + order);
            Assert.IsTrue(zone.guardian.Silenced, "la rune brisée endort le gardien");
            Assert.IsTrue(zone.rune.Found, "la rune a été révélée");
            Assert.GreaterOrEqual(ObjectiveTracker.RefineCount.TryGetValue("Niveau01_GrandeForet/5", out int refined) ? refined : 0, 1, "l'objectif se précise quand la rune est trouvée");
            Assert.IsTrue(TrialTeaser.History.Any(t => t && t.zone == zone && t.featured == CharacterId.Caleon), "teaser de l'épreuve joué sur la télé");
            foreach (var p in new[] { "Anticipation", "Bouclier", "Revelation", "Force" })
                Assert.IsTrue(used.Any(u => u.StartsWith(p)), $"pouvoir {p} utilisé pendant l'épreuve : {order}");
        }

        // ------------------------------------------------------------------ map 3 — Les grottes de cristal (reprise Blender)

        [UnityTest] public IEnumerator M3L_Scene_sept_paliers_et_cameleons_au_sol() { yield return Scene(Map3, 7); }
        [UnityTest] public IEnumerator M3L_Palier1_pont_de_cristal() { yield return PlayZone(Map3, 0, 160f); }
        [UnityTest] public IEnumerator M3L_Palier2_Caleo_brise_le_cristal() { yield return PlayZone(Map3, 1, 120f); }
        [UnityTest] public IEnumerator M3L_Palier3_stalactites_et_corniche() { yield return PlayZone(Map3, 2, 220f); }
        [UnityTest] public IEnumerator M3L_Palier4_sentier_obscur() { yield return PlayZone(Map3, 3, 160f); }
        [UnityTest] public IEnumerator M3L_Palier5_chose_du_noir() { yield return PlayZone(Map3, 4, 240f); }
        [UnityTest] public IEnumerator M3L_Palier6_pont_vivant() { yield return PlayZone(Map3, 5, 200f); }
        [UnityTest] public IEnumerator M3L_Finale_fusion_de_lumiere() { yield return Finale(Map3, 6); }
    }
}
