using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Chameleo.Level01;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Map 1, 18/12/2026 : l'esprit de la forêt prend le modèle animé de la lucioche (opaque, ailes animées, il plonge toujours), plus de
    /// carte d'étapes à gauche (flèche au-dessus de celui qui doit agir), frise des pouvoirs passagère, nom de la map et du palier
    /// discret sous la progression. Captures dans Logs/Guidage.
    /// </summary>
    public class GuidageMap1Tests
    {
        const string Map1 = "Niveau01_GrandeForet", Captures = "Logs/Guidage/";
        const int Esprit = 3, Leviers = 5;

        static IEnumerator Load()
        {
            TestKit.Setup();
            yield return TestKit.TvScreen();
            SceneManager.LoadScene(Map1);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            Assert.IsNotNull(LevelDirector.Current, "map 1 chargée");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestKit.RestoreScreen();
            Time.timeScale = 1f;
            TestKit.Teardown();
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
        }

        static bool Opaque(Renderer r) => r.enabled && r.gameObject.activeInHierarchy && r.sharedMaterials.All(m => m && m.renderQueue < 2500
            && (!m.HasProperty("_BaseColor") || m.GetColor("_BaseColor").a > 0.99f));

        /// <summary>La bulle de Caléa décompte avec l'esprit : jamais « 3 s » alors qu'il plonge déjà (vu dans Chrome le 24/12).</summary>
        [UnityTest, Timeout(200000)]
        public IEnumerator M1_Calea_decompte_vraiment_le_plongeon()
        {
            yield return Load();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(Esprit, true);
            var spirit = ((ShelterCrossing)dir.zones[Esprit]).predator;
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;            // sinon ils finissent le palier, et l'esprit cesse de chasser avant le plongeon attendu
            yield return TestKit.WaitUntil(() => spirit.IsDangerActive && spirit.TimeToDive > 2.6f && spirit.TimeToDive < 3.4f, 30f);
            var calea = ChameleonCharacter.Find(CharacterId.Calea);
            spirit.Anticipate(6f, calea);
            WorldBubble Bubble() => Object.FindObjectsByType<WorldBubble>(FindObjectsSortMode.None).FirstOrDefault(b => b.Message.StartsWith("Il plonge"));
            Assert.IsNotNull(Bubble(), "Caléa prévient");
            var said = new List<string>();
            string late = null;
            while (!spirit.IsDiving && spirit.IsDangerActive)
            {
                yield return null;
                var b = Bubble();
                if (!b) break;                                               // une autre phrase de Caléa a pris la place
                if (!said.Contains(b.Message)) said.Add(b.Message);
                if (spirit.TimeToDive < 1.4f && b.Message.Contains("3 s")) late = $"{b.Message} à {spirit.TimeToDive:0.0} s du plongeon";
            }
            yield return null; yield return null;                              // la bulle se met à jour en fin d'image
            Debug.Log("M1_DECOMPTE " + string.Join(" | ", said));
            Assert.IsNull(late, late);
            Assert.GreaterOrEqual(said.Count, 3, "le compte descend : " + string.Join(" | ", said));
            var last = Bubble();
            if (last) Assert.AreEqual("Il plonge !", last.Message, "pendant le plongeon");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator M1_Esprit_lucioche_opaque_qui_plonge()
        {
            yield return Load();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(Esprit, true);
            var zone = (ShelterCrossing)dir.zones[Esprit];
            var spirit = zone.predator;
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;            // sinon ils finissent le palier, et l'esprit cesse de chasser avant le plongeon attendu
            yield return TestKit.Wait(1f);
            var look = spirit.body.GetComponent<LuciocheModel>();
            Assert.IsNotNull(look, "l'esprit porte le modèle de la lucioche");
            Assert.IsTrue(look.Loaded, "modèle chargé");
            Assert.IsFalse(look.fallback && look.fallback.activeInHierarchy, "l'ancienne larve n'est plus affichée");
            var renderers = look.Model.GetComponentsInChildren<Renderer>(true);
            Assert.Greater(renderers.Length, 0);
            Assert.IsTrue(renderers.All(Opaque), "modèle opaque");
            var painted = renderers.SelectMany(r => r.sharedMaterials).Where(m => m && m.name.StartsWith("M_Lucioche_")).Select(m => m.name).Distinct().ToList();
            Assert.AreEqual(4, painted.Count, "couleurs simples : corps, abdomen, ailes, pattes — " + string.Join(", ", painted));
            Assert.IsEmpty(Object.FindObjectsByType<Lucioche>(FindObjectsSortMode.None), "une seule lucioche sur la map 1 : celle des buissons");
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            Debug.Log($"M1_ESPRIT_LUCIOCHE taille {b.size} — avant du corps {spirit.body.forward}");
            Film(Camera.main, "1_esprit_en_vol");
            Side(spirit.body, "2_profil_en_vol");
            Time.timeScale = 2f;
            int dives = spirit.Dives;
            bool lostSight = false, filmedLock = false, filmedDive = false;
            var seen = new HashSet<string>();
            float until = Time.time + 30f;
            while (Time.time < until && spirit.Dives == dives)
            {
                lostSight |= !renderers.All(Opaque);
                seen.Add(look.Playing);
                if (!filmedLock && look.Playing == "lock_on") { filmedLock = true; Film(Camera.main, "2b_alerte_lock_on"); }
                if (!filmedDive && look.Playing == "dive") { filmedDive = true; Film(Camera.main, "2c_pique_dive"); Side(spirit.body, "2d_profil_dive"); }
                yield return null;
            }
            Debug.Log("M1_ESPRIT_LUCIOCHE animations vues : " + string.Join(", ", seen));
            Assert.IsTrue(seen.Contains("lock_on"), "animation d'alerte pendant l'avertissement");
            Assert.IsTrue(seen.Contains("dive"), "animation de piqué pendant le piqué");
            Assert.Greater(spirit.Dives, dives, "il plonge toujours sur l'équipe");
            Time.timeScale = 1f;
            Film(Camera.main, "3_pique");
            Side(spirit.body, "4_profil_pique");
            Assert.IsFalse(lostSight, "jamais transparent ni caché pendant son vol");
            Debug.Log($"M1_ESPRIT_LUCIOCHE piqués {spirit.Dives}, touches {spirit.Hits}");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator M1_Leviers_sans_panneau_fleche_au_dessus_de_qui_doit_agir()
        {
            yield return Load();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(Leviers, true);
            var zone = (Palier4Leviers)dir.zones[Leviers];
            foreach (var c in ChameleonCharacter.All) c.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));   // personne ne bouge
            yield return TestKit.Wait(4f);
            var hud = Object.FindAnyObjectByType<HUD>();
            var place = hud ? hud.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault(t => t.name == "Lieu") : null;
            Assert.IsNull(place, "plus de ligne de texte sous la progression");
            Assert.IsNull(zone.Pointed, "pas de flèche tant que l'équipe n'est pas bloquée");
            Time.timeScale = 3f;
            yield return TestKit.WaitUntil(() => zone.Pointed, 40f);
            Time.timeScale = 1f;
            Assert.IsNotNull(zone.Pointed, "bloqués : une flèche montre qui doit agir");
            Assert.AreEqual(CharacterId.Caleane, zone.Pointed.Id, "d'abord Caléane (révéler le symbole)");
            Assert.IsFalse(StepChecklist.Instance && StepChecklist.Instance.isActiveAndEnabled, "plus de carte d'étapes à gauche");
            yield return TestKit.Wait(0.8f);
            Film(Camera.main, "5_leviers_fleche");
            yield return TestKit.WaitUntil(() => !PowerRelay.Instance || !PowerRelay.Instance.Showing(out _, out _), 10f);
            Assert.IsFalse(PowerRelay.Instance && PowerRelay.Instance.Showing(out _, out _), "la frise des pouvoirs s'efface : pas de panneau permanent");
            Film(Camera.main, "6_leviers_hud_leger");
        }

        /// <summary>Vue de profil, à 5 m sur la droite du corps : son avant est à droite de l'image.</summary>
        static void Side(Transform body, string name)
        {
            var go = new GameObject("Camera_Profil", typeof(Camera));
            var cam = go.GetComponent<Camera>();
            go.transform.position = body.position + body.right * 5f + Vector3.up * 0.4f;
            go.transform.LookAt(body.position);
            cam.fieldOfView = 40f;
            Film(cam, name);
            Object.Destroy(go);
        }

        static void Film(Camera cam, string name)
        {
            if (!cam) return;
            var rt = new RenderTexture(1280, 720, 24);
            var previous = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = previous;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            System.IO.Directory.CreateDirectory(Captures);
            System.IO.File.WriteAllBytes(Captures + name + ".png", tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
        }
    }
}
