using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Règle absolue de décembre 2026 : toutes les indications (tutoriels, objectifs, conseils, alertes, indices, rappels) sont données
    /// par Caléa et par elle seule ; jamais deux fois de suite, plus du tout une fois la notion comprise.
    /// </summary>
    public class CaleaGuideTests
    {
        [SetUp]
        public void SetUp()
        {
            TestKit.Setup();
            CaleaGuide.ResetAll();
            WorldBubble.History.Clear();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            CaleaGuide.ResetAll();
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

        [Test]
        public void Calea_s_adresse_aux_freres_par_leur_prenom()
        {
            Assert.AreEqual("Caléo, utilise ta Force sur le cristal !", CaleaGuide.Address(null, "Caléo : utilise ta Force sur le cristal !"));
            Assert.AreEqual("Repère le danger avec ton pouvoir.", CaleaGuide.Address(null, "Caléa : repère le danger avec ton pouvoir."),
                            "Caléa ne se nomme pas elle-même");
            Assert.AreEqual("Révéler montre la pierre solide.", CaleaGuide.Address(null, "Révéler montre la pierre solide."));
        }

        [Test]
        public void Pas_de_repetition_ni_d_indication_deja_comprise()
        {
            Assert.IsTrue(CaleaGuide.Say("a", "Bleu, puis orange !", GuideKind.Hint));
            Assert.IsFalse(CaleaGuide.Say("a", "Bleu, puis orange !", GuideKind.Hint), "même indication, aussitôt : refusée");
            Assert.IsFalse(CaleaGuide.Say("b", "Bleu, puis orange !", GuideKind.Hint), "même phrase sous une autre clé : refusée");
            CaleaGuide.MarkUnderstood("saut:Caleo");
            Assert.IsFalse(CaleaGuide.Say("tuto-saut", "Saute avec le bouton Saut.", GuideKind.Tutorial, null, 30f, "saut:Caleo"),
                           "geste déjà fait : Caléa ne l'explique plus");
            Assert.AreEqual(1, CaleaGuide.Count, "une seule intervention prononcée");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Seule_Calea_guide_un_joueur_humain_dans_la_grande_foret()
        {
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
            var portrait = hud.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Portrait_Calea" && t.parent && t.parent.name == "Pastille");
            Assert.IsNotNull(portrait, "portrait de Caléa sur l'objectif");
            Assert.IsTrue(portrait.gameObject.activeInHierarchy, "l'objectif est présenté par Caléa");
            Assert.IsNotNull(CaleaGuidePanel.Instance, "zone de Caléa dans le HUD");
        }
    }
}
