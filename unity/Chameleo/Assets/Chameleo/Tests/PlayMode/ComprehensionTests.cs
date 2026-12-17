using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Compréhension (tests joueurs de décembre 2026) : l'information utile apparaît près du caméléon concerné (jauges au-dessus de lui),
    /// et une consigne montre à qui elle s'adresse (prénom coloré, pastille « pour », signal au-dessus du caméléon).
    /// </summary>
    public class ComprehensionTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() => TestKit.Teardown();

        /// <summary>Après une map chargée : scène vide, pour que le test suivant ne voie ni sa caméra ni son HUD.</summary>
        [UnityTearDown]
        public IEnumerator UnloadLevel()
        {
            Time.timeScale = 1f;
            if (!LevelDirector.Current) yield break;
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (sc != empty && sc.isLoaded) yield return SceneManager.UnloadSceneAsync(sc);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
        }

        static void Camera()
        {
            var cam = TestKit.Empty("Camera_Test", new Vector3(0f, 6f, -9f));
            cam.tag = "MainCamera";
            cam.AddComponent<Camera>();
            cam.transform.LookAt(Vector3.up);
        }

        [Test]
        public void Les_prenoms_sont_colores_un_par_un_sans_confondre_Caleo_et_Caleon()
        {
            string s = GameText.TintNames("Caléon protège Caléo et Caléane aide Caléa.", true);
            foreach (var name in GameText.Names) StringAssert.Contains(">" + name + "</color></b>", s, name);
            Assert.AreEqual(CharacterId.Caleo, GameText.Addressee("Caléo, pousse le rondin !"));
            Assert.AreEqual(CharacterId.Caleon, GameText.Addressee("Caléon : ton bouclier !"));
            Assert.IsNull(GameText.Addressee("Le pont de Caléo s'ouvre."), "phrase pour tout le monde");
        }

        [UnityTest]
        public IEnumerator Le_camouflage_et_la_recharge_du_pouvoir_s_affichent_au_dessus_du_cameleon()
        {
            TestKit.FlatGround();
            Camera();
            var gauges = CharacterGauges.Ensure();
            var c = TestKit.Spawn(CharacterId.Caleon, Vector3.zero, out var input);
            yield return TestKit.Wait(0.5f);
            Assert.IsFalse(gauges.Showing(c, out _, out _), "rien au-dessus d'un caméléon au repos");

            input.Camouflage = true;
            yield return TestKit.Wait(1.2f);
            Assert.IsTrue(c.IsCamouflaged);
            Assert.IsTrue(gauges.Showing(c, out bool camo, out _) && camo, "jauge du camouflage visible pendant qu'il se vide");
            input.Camouflage = false;

            yield return TestKit.Press(b => input.Power = b);
            yield return TestKit.Wait(0.5f);
            Assert.IsTrue(gauges.Showing(c, out _, out bool power) && power, "anneau du pouvoir visible pendant l'effet et la recharge");
            Object.Destroy(gauges.gameObject);
        }

        [UnityTest]
        public IEnumerator Une_accroche_se_signale_de_loin_puis_s_allume_a_portee_de_langue()
        {
            TestKit.FlatGround();
            Camera();
            var markers = AnchorMarkers.Ensure();
            var anchor = TestKit.Empty("Accroche_Test", new Vector3(0f, 3f, 2f)).AddComponent<TongueAnchor>();
            var c = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0f, -12f), out _);
            yield return TestKit.Wait(0.6f);
            Assert.IsTrue(markers.Shown(anchor, out bool reach), "repère visible de loin");
            Assert.IsFalse(reach, "petit anneau hors de portée");
            c.Teleport(new Vector3(0f, 0f, 0f), Quaternion.identity);
            yield return TestKit.Wait(0.8f);
            Assert.IsTrue(markers.Shown(anchor, out reach) && reach, "grand anneau à portée de langue");
            Object.Destroy(markers.gameObject);
        }

        /// <summary>
        /// Grotte, palier des accroches (map 3, palier 3) joué par les bots : à chaque demi-seconde, ce qui coupe la vue de la caméra
        /// vers un caméléon sans être estompé est relevé (nom, couche, taille). Vues filmées dans Logs/Grotte.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Map3_palier3_aucune_paroi_ne_cache_l_equipe()
        {
            yield return TestKit.TvScreen(1280, 720);
            SceneManager.LoadScene("Niveau03_GrottesLumiere");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(2, true);
            Debug.Log($"GROTTE palier {dir.zones[2].index} « {dir.zones[2].title} »");
            foreach (var name in new[] { "GRO_Stalactites", "INT_Z2_Stalactite" })        // sans collision d'estompage, la caméra ne les voyait pas
            {
                var go = GameObject.Find(name);
                Assert.IsNotNull(go, name);
                Assert.AreEqual(Layers.Occluder, go.layer, $"{name} : testé exactement par la caméra (couche Estompage)");
                Assert.IsNotNull(go.GetComponent<MeshCollider>(), $"{name} : maillage d'estompage");
            }
            yield return TestKit.Wait(1.5f);
            var byName = new Dictionary<string, List<Renderer>>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!byName.TryGetValue(r.name, out var list)) byName[r.name] = list = new List<Renderer>();
                list.Add(r);
            }
            var reported = new HashSet<string>();
            int samples = 0, hidden = 0;
            for (int step = 0; step < 24; step++)
            {
                var cam = UnityEngine.Camera.main;
                if (step % 4 == 0) Film(cam, $"Logs/Grotte/{step:00}.png");
                foreach (var c in ChameleonCharacter.All)
                {
                    if (!c || c.IsRespawning) continue;
                    samples++;
                    if (Hidden(cam.transform.position, c, byName, reported)) hidden++;
                }
                yield return TestKit.Wait(0.5f);
            }
            float share = samples > 0 ? hidden / (float)samples : 0f;
            Debug.Log($"GROTTE caché {hidden}/{samples} ({share:P0})");
            Assert.Less(share, 0.15f, $"l'équipe reste visible au palier des accroches ({hidden}/{samples} vues cachées)");
        }

        /// <summary>Un décor opaque (non estompé) coupe la vue de la caméra vers ce caméléon.</summary>
        static bool Hidden(Vector3 eye, ChameleonCharacter c, Dictionary<string, List<Renderer>> byName, HashSet<string> reported)
        {
            Vector3 to = c.Center - eye;
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            var hits = Physics.RaycastAll(new Ray(eye, to.normalized), to.magnitude - 0.5f, ~(1 << Layers.Character), QueryTriggerInteraction.Ignore);
            Physics.queriesHitBackfaces = backfaces;
            bool blocked = false;
            foreach (var h in hits)
            {
                var visuals = Visuals(h.collider, byName);
                if (visuals.Count == 0 || visuals.TrueForAll(r => !r.enabled || r.sharedMaterial && r.sharedMaterial.name.EndsWith("(estompé)"))) continue;
                blocked = true;
                if (!reported.Add(h.collider.name)) continue;
                var b = visuals[0].bounds;
                Debug.Log($"GROTTE écran : {h.collider.name} → {visuals[0].name} couche {LayerMask.LayerToName(visuals[0].gameObject.layer)}"
                          + $" / collision {LayerMask.LayerToName(h.collider.gameObject.layer)} taille {b.size} plat {b.size.y < 0.3f * Mathf.Max(b.size.x, b.size.z)}"
                          + $" cache {c.DisplayName} à {h.distance:0.0} m (caméra {eye}, caméléon {c.Center})");
            }
            // décors sans collision (grands maillages purement visuels) : test sur leur boîte, hors coque qui contient la caméra ou le caméléon
            var ray = new Ray(eye, to.normalized);
            foreach (var kv in byName)
                foreach (var r in kv.Value)
                {
                    if (!r || !r.enabled || r.gameObject.layer == Layers.Character || r.GetComponent<Collider>()) continue;
                    var b = r.bounds;
                    if (b.size.y < 1f || b.Contains(eye) || b.Contains(c.Center) || !b.IntersectRay(ray, out float d) || d > to.magnitude - 0.5f) continue;
                    if (r.sharedMaterial && r.sharedMaterial.name.EndsWith("(estompé)")) continue;
                    // petit décor (même règle que l'estompeur : plus haut que 1,2 m, moins de 20 m de large) : sa boîte suffit à dire qu'il cache
                    if (b.size.x < 20f && b.size.z < 20f && b.size.y > 1.2f) blocked = true;
                    if (reported.Add("boite:" + r.name + b.center))
                        Debug.Log($"GROTTE boîte : {r.name} ({r.transform.parent?.name}) couche {LayerMask.LayerToName(r.gameObject.layer)} taille {b.size} centre {b.center} cache {c.DisplayName} à {d:0.0} m");
                }
            return blocked;
        }

        /// <summary>Décor visible d'une collision : le même objet, ou celui qui porte son nom sans « COL_ » (exports Blender).</summary>
        static List<Renderer> Visuals(Collider col, Dictionary<string, List<Renderer>> byName)
        {
            var list = new List<Renderer>();
            if (col.TryGetComponent<Renderer>(out var own)) list.Add(own);
            string n = col.name.StartsWith("COL_") ? col.name.Substring(4) : col.name;
            if (byName.TryGetValue(n, out var named))
                foreach (var r in named) if (!list.Contains(r)) list.Add(r);
            return list;
        }

        static void Film(UnityEngine.Camera cam, string path)
        {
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
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
        }

        static Color LeafColor(Renderer r)
        {
            foreach (var m in r.materials)
                if (m && m.name.StartsWith("M_Feuille_") && !m.name.Contains("Dessous")) return m.GetColor("_BaseColor");
            return Color.clear;
        }

        [UnityTest]
        public IEnumerator Map4_les_feuilles_qui_tiennent_sont_vertes_et_les_fanees_cedent()
        {
            SceneManager.LoadScene("Niveau04_Canopee");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            yield return TestKit.Wait(0.3f);
            var zone = Object.FindAnyObjectByType<Level04.Palier1Feuilles>();
            Assert.AreEqual(GameText.Map4LeavesTitle, zone.title);
            foreach (var leaf in zone.solidLeaves)
                Assert.Less(Vector4.Distance(LeafColor(leaf.GetComponent<Renderer>()), Level04.FragileLeaf.Healthy), 0.05f, $"{leaf.name} : vert franc");
            var fragiles = Object.FindObjectsByType<Level04.FragileLeaf>(FindObjectsSortMode.None);
            Assert.Greater(fragiles.Length, 3);
            foreach (var f in fragiles)
                Assert.Less(Vector4.Distance(LeafColor(f.visual.GetComponent<Renderer>()), Level04.FragileLeaf.Withered), 0.05f, $"{f.visual.name} : fanée");
            foreach (var d in zone.GetComponentsInChildren<DangerMarker>(true)) Assert.AreNotEqual("Feuille fragile", d.label);
        }

        [UnityTest]
        public IEnumerator Bots_laissent_le_joueur_decouvrir_puis_aident()
        {
            SceneManager.LoadScene("Niveau02_ChutesEmeraude");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            int index = System.Array.FindIndex(dir.zones, z => z is Level02.Palier2Rondins);
            Assert.GreaterOrEqual(index, 0, "palier des rondins");
            dir.JumpToZone(index, true);                                     // rondins que seul Caléo pousse (Force)
            var human = ChameleonCharacter.Find(CharacterId.Calea);
            var pad = new ProgrammableInputSource(ControllerKind.Scripted);
            human.SetHumanInput(pad);                                        // un joueur humain (Caléa) qui observe
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            Assert.IsFalse(caleo.IsHuman);
            Time.timeScale = 3f;
            float start = Time.time, used = -1f;
            int uses = caleo.Power.UseCount;
            float nextLog = 0f;
            while (Time.time - start < 45f && used < 0f)
            {
                if (caleo.Power.UseCount > uses) used = Time.time - start;
                // le joueur reste là où il arrive et regarde (il ne résout rien lui-même)
                if (Time.time - start > nextLog)
                {
                    nextLog += 3f;
                    Debug.Log($"RYTHME t={Time.time - start:0} Caléo « {caleo.Bot.Status} » {caleo.Bot.CurrentOrder.action} — retenu {BotPacing.HeldBack}, à {Vector3.Distance(caleo.Feet, human.Feet):0.0} m du joueur");
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"RYTHME BOTS : Caléo (bot) pousse le premier rondin à {used:0.0} s, retenu {BotPacing.HeldBack} images");
            Assert.Greater(BotPacing.HeldBack, 0, "le bot a d'abord laissé chercher le joueur");
            Assert.GreaterOrEqual(used, BotPacing.OwnPowerDelay - 1f, "le temps de regarder avant que la Force résolve l'épreuve");
            Assert.Less(used, BotPacing.OwnPowerDelay + 6f, "puis Caléo agit sans lenteur artificielle (la Force n'appartient qu'à lui)");
        }

        [UnityTest]
        public IEnumerator Une_consigne_montre_a_qui_elle_s_adresse()
        {
            TestKit.FlatGround();
            Camera();
            var gauges = CharacterGauges.Ensure();
            var canvas = UIFactory.ScreenCanvas("HUD_Test", 10);
            TestKit.Created.Add(canvas.gameObject);
            var panel = CaleaGuidePanel.Create((RectTransform)canvas.transform);
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(1f, 0f, 0f), out _);
            TestKit.Spawn(CharacterId.Caleane, new Vector3(-1f, 0f, 0f), out _);
            yield return TestKit.Wait(0.3f);
            CaleaGuide.ResetAll();
            CaleaGuide.Enabled = true;
            Assert.IsTrue(CaleaGuide.Say("test_pour", "Caléo : pousse le rondin avec ta Force.", GuideKind.Tip));
            yield return TestKit.Wait(0.4f);
            Assert.AreEqual(CharacterId.Caleo, panel.Target, "pastille « pour » au nom de Caléo");
            Assert.IsTrue(gauges.Calling(caleo), "signal qui rebondit au-dessus de Caléo");
            Assert.IsTrue(gauges.Showing(caleo, out _, out _));
            Object.Destroy(gauges.gameObject);
        }
    }
}
