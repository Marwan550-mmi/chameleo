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
    /// Map 1, palier 7 « Le réveil du gardien », version jeu de mémoire (18/12/2026), joué par quatre joueurs simulés : à l'arrivée
    /// le géant remue et les pierres sortent de la mousse ; il montre une suite de signes ; une erreur fait rejouer la manche ; rester
    /// sur une pierre ne compte qu'un pas ; trois manches (2, 3, 4 signes) réveillent le géant apaisé, qui s'écarte sans jamais
    /// tirer. Un second test vérifie qu'avec un joueur humain, les bots ne jouent pas à sa place. Captures dans Logs/Palier7.
    /// </summary>
    public class ReveilGardienTests
    {
        const string Map1 = "Niveau01_GrandeForet", Captures = "Logs/Palier7/";
        const int Gardien = 6;
        static readonly CharacterId[] DialOrder = { CharacterId.Calea, CharacterId.Caleane, CharacterId.Caleo, CharacterId.Caleon };

        readonly Dictionary<CharacterId, ProgrammableInputSource> inputs = new Dictionary<CharacterId, ProgrammableInputSource>();

        static IEnumerator Load(int width = 1280, int height = 720)
        {
            TestKit.Setup();
            yield return TestKit.TvScreen(width, height);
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

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward; }

        static void Put(ChameleonCharacter c, Vector3 at, Vector3 look) => c.Teleport(at + Vector3.up * 0.05f, Quaternion.LookRotation(Flat(look - at)));

        IEnumerator Power(CharacterId id) => TestKit.Press(b => inputs[id].Power = b);

        IEnumerator Arrive(bool humans, int width = 1280, int height = 720)
        {
            yield return Load(width, height);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(Gardien, true);
            var zone = (Palier5Gardien)dir.zones[Gardien];
            foreach (var id in DialOrder)                                   // la main aux joueurs tout de suite : sinon les bots jouent déjà
            {
                if (!humans && id != CharacterId.Calea) continue;
                var input = new ProgrammableInputSource(ControllerKind.Phone);
                ChameleonCharacter.Find(id).SetHumanInput(input);
                inputs[id] = input;
            }
            yield return TestKit.Wait(0.5f);
            var points = zone.checkpoint.points;
            for (int i = 0; i < 4; i++)
                Put(ChameleonCharacter.Find(DialOrder[i]), points[i].position, zone.giant.HeadPosition);
        }

        /// <summary>Marche sur une pierre : on se place à côté (côté caméra), puis dessus.</summary>
        IEnumerator Step(ChameleonCharacter c, RuneDial stone, Vector3 look)
        {
            Put(c, stone.transform.position + Vector3.right * 1.6f, look);
            yield return TestKit.Wait(0.2f);
            Put(c, stone.transform.position, look);
            yield return TestKit.Wait(0.25f);
            Put(c, stone.transform.position + Vector3.right * 1.6f, look);
            yield return TestKit.Wait(0.1f);
        }

        /// <summary>
        /// Première démonstration (vu dans Chrome le 22/12/2026) : la consigne du milieu (« Retenez les signes du gardien… ») se posait
        /// sur les cases du géant. Les messages sont depuis sur le côté droit (un message d'essai est tenu à l'écran) : pendant toute la première
        /// démonstration, aucune case ni gemme n'est sous un message. Les cases sont agrandies (télé vue de loin).
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator M1_Palier7_la_consigne_ne_cache_pas_les_cases()
        {
            yield return Arrive(false);
            var memory = ((Palier5Gardien)LevelDirector.Current.zones[Gardien]).Memory;
            var board = memory.transform.Find("Memoire_Du_Gardien");
            Assert.IsNotNull(board, "tableau des cases");
            Assert.AreEqual(1.25f, board.localScale.x, 0.01f, "cases agrandies");
            var cam = Camera.main;
            int toastFrames = 0;
            var hidden = new List<string>();
            float end = Time.time + 15f, listening = -1f;
            while (Time.time < end && (listening < 0f || Time.time < listening + 1f))
            {
                if (listening < 0f && memory.State == GuardianMemory.Phase.Listening) listening = Time.time;
                NotificationCenter.Post(NoticeKind.Info, "Message d'essai pendant la démonstration", null, "essai", 2.5f);
                var toast = HUD.ToastArea;
                if (toast.width > 0f)
                {
                    toastFrames++;
                    foreach (Transform child in board)
                    {
                        if (!child.gameObject.activeInHierarchy) continue;
                        var p = cam.WorldToViewportPoint(child.position);
                        if (p.z > 0f && toast.Contains(new Vector2(p.x, p.y)) && hidden.Count < 8) hidden.Add($"{child.name} ({memory.State}, {p.x:0.00} {p.y:0.00})");
                    }
                }
                yield return null;
            }
            Debug.Log($"M1_PALIER7_CONSIGNE message à l'écran {toastFrames} images pendant la démonstration, cases cachées {hidden.Count} : {string.Join(" | ", hidden)}");
            Assert.Greater(listening, 0f, "la première démonstration se termine");
            Assert.Greater(toastFrames, 0, "la consigne s'affiche pendant la démonstration (sinon le test ne prouve rien)");
            Assert.IsEmpty(hidden, "aucune case ni gemme sous la consigne");
        }

        /// <summary>
        /// Lisibles depuis le canapé (vu le 25/12 sur des photos 1920×1080) : les « ? » étaient gris foncé sur une case sombre, et les signes
        /// des pierres d'une couleur pâle sur du gris. Contraste d'au moins 4,5 pour les cases et 3 pour les grands signes au sol.
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator M1_Palier7_signes_bien_contrastes()
        {
            yield return Arrive(false);
            var memory = ((Palier5Gardien)LevelDirector.Current.zones[Gardien]).Memory;
            yield return TestKit.WaitUntil(() => memory.State == GuardianMemory.Phase.Listening, 20f);
            var bad = new List<string>();
            foreach (var s in memory.stones)
            {
                float k = Contrast(s.transform.Find("Symbole").GetComponent<TMPro.TMP_Text>().color, s.transform.Find("Dalle").GetComponent<Renderer>().sharedMaterial.color);
                Debug.Log($"M1_PALIER7_CONTRASTE pierre {s.name} {k:0.0}");
                if (k < 3f) bad.Add($"{s.name} {k:0.0}");
            }
            foreach (var t in memory.GetComponentsInChildren<TMPro.TMP_Text>().Where(t => t.name == "Signe" && t.text == "?"))
            {
                var back = t.transform.parent.Find("Fond").GetComponent<Renderer>().sharedMaterial.color;
                float k = Contrast(t.color, Color.Lerp(new Color(0.75f, 0.75f, 0.75f), new Color(back.r, back.g, back.b), back.a));   // devant la cascade, le plus clair du décor
                Debug.Log($"M1_PALIER7_CONTRASTE case {t.transform.parent.name} {k:0.0}");
                if (k < 4.5f) bad.Add($"{t.transform.parent.name} {k:0.0}");
            }
            TestKit.Photo("Niveau01_palier7_signes_" + (bad.Count > 0 ? "avant" : "apres"));
            Assert.IsEmpty(bad, "signes trop pâles : " + string.Join(", ", bad));

            float Light(Color c) { c = c.linear; return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; }
            float Contrast(Color a, Color b) { float x = Light(a), y = Light(b); return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f); }
        }

        /// <summary>
        /// Équipe bloquée (vu le 24/12) : l'indice écrit se posait sur les pierres où il dit de marcher, en petit. Il laisse maintenant les
        /// quatre pierres et les cases libres, à la taille « corps » du cahier des charges.
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator M1_Palier7_l_indice_ne_cache_ni_les_pierres_ni_les_cases([Values(1080, 1440)] int height)
        {
            yield return Arrive(false, height * 16 / 9, height);
            var memory = ((Palier5Gardien)LevelDirector.Current.zones[Gardien]).Memory;
            yield return TestKit.WaitUntil(() => memory.State == GuardianMemory.Phase.Listening, 20f);
            yield return TestKit.Wait(3f);                                                  // la caméra revient sur l'équipe
            yield return TestKit.WaitUntil(() => HUD.Current.ShowHint("Retenez les signes, puis marchez sur les pierres dans le même ordre !"), 10f);
            yield return TestKit.Wait(1.2f);                                                // entrée de la carte, puis descente si besoin
            Assert.IsTrue(HUD.Current.HintShown, "l'indice est à l'écran");
            Assert.AreEqual(4, memory.stones.Length, "quatre pierres regardées");
            var cam = Camera.main;
            var hidden = new List<string>();
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                var toast = HUD.ToastArea;
                var card = Rect.MinMaxRect(toast.xMin * Screen.width, toast.yMin * Screen.height, toast.xMax * Screen.width, toast.yMax * Screen.height);
                foreach (var s in memory.stones)
                    if (HudForet.SpotOnScreen(cam, s.transform.position, s.radius, out var disc) && card.Overlaps(disc) && !hidden.Contains(s.name)) hidden.Add(s.name);
                if (HudForet.KeptBehind(card) && !hidden.Contains("cases")) hidden.Add("cases");
                yield return null;
            }
            TestKit.Photo("Niveau01_palier7_indice_" + height);
            Assert.IsEmpty(hidden, "rien de l'énigme sous l'indice");
            var label = Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).First(x => x.text.StartsWith("Retenez les signes"));
            Assert.GreaterOrEqual(label.fontSize, 30f, "taille du texte, à 1080 lignes");
            Assert.IsFalse(label.isTextOverflowing, "tout le texte tient dans la carte");
        }

        /// <summary>
        /// La consigne est là dès l'arrivée, et au moins 30 s en tout : l'équipe avance (une manche gagnée) et un autre message passe, elle reste ou revient.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator M1_Palier7_la_consigne_arrive_tout_de_suite_et_reste_trente_secondes()
        {
            yield return Load();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(Gardien, true);
            var zone = (Palier5Gardien)dir.zones[Gardien];
            var calea = ChameleonCharacter.Find(CharacterId.Calea);
            calea.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));
            yield return TestKit.WaitUntil(() => zone.IsStarted, 5f);
            float start = Time.time, first = -1f, shown = 0f, signs = -1f;
            bool won = false, posted = false;
            string text = null;
            while (Time.time - start < 60f)
            {
                yield return null;
                if (HUD.Current.HintShown) { if (first < 0f) { first = Time.time - start; text = HUD.Current.GetComponentsInChildren<TMPro.TMP_Text>().Select(x => x.text).FirstOrDefault(x => x.StartsWith("Retenez les signes")); } shown += Time.deltaTime; }
                if (signs < 0f && zone.Memory.State == GuardianMemory.Phase.Showing) signs = Time.time - start;
                if (!won && zone.Memory.State == GuardianMemory.Phase.Listening)
                {
                    won = true;
                    float t0 = Time.time;
                    for (int k = 0; k < 2; k++) yield return Step(calea, zone.Memory.stones[zone.Memory.Sequence[k]], zone.giant.HeadPosition);
                    if (HUD.Current.HintShown) shown += Time.time - t0;
                    Assert.AreEqual(1, zone.Memory.Round, "première manche gagnée");
                    TestKit.Photo("Niveau01_palier7_consigne_arrivee");
                }
                if (!posted && shown > 15f) { posted = true; NotificationCenter.Post(NoticeKind.Info, "Un joueur arrive", null, "essai", 2.5f); }
            }
            Debug.Log($"M1_PALIER7_ARRIVEE consigne après {first:0.0} s, signes après {signs:0.0} s, affichée {shown:0} s en tout");
            Assert.IsTrue(first >= 0f && first < 4f, $"consigne dès l'arrivée : {first:0.0} s");
            Assert.IsNotNull(text, "elle dit la règle : retenir, puis marcher dans le même ordre");
            Assert.Less(first, signs, "on lit avant que le gardien montre");
            Assert.Greater(shown, 30f, "elle reste au moins trente secondes");
            Assert.Less(shown, 50f, "puis elle s'en va");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator M1_Palier7_reveil_du_gardien_a_quatre_joueurs()
        {
            yield return Arrive(true);
            var zone = (Palier5Gardien)LevelDirector.Current.zones[Gardien];
            var giant = zone.giant;
            var memory = zone.Memory;
            Assert.IsNotNull(memory, "le gardien est un jeu de mémoire");
            Vector3 look = giant.HeadPosition;
            yield return TestKit.WaitUntil(() => memory.State == GuardianMemory.Phase.Showing, 6f);
            Assert.AreEqual(GuardianMemory.Phase.Showing, memory.State, "courte mise en scène, puis le géant montre sa suite");
            Assert.IsTrue(memory.stones.All(s => s.IsAwake && s.memory), "les quatre pierres sont sorties de la mousse");
            Assert.AreEqual(4, memory.stones.Select(s => s.Current).Distinct().Count(), "un signe de pouvoir différent par pierre");
            Assert.AreEqual(StoneGiant.Mood.Asleep, giant.State);
            Assert.IsTrue(giant.blockWall.enabled, "le géant ferme le passage");
            Assert.IsFalse(Object.FindObjectsByType<PowerFloorSign>(FindObjectsSortMode.None).Any(f => f.zone == zone), "plus de repère au sol au milieu des pierres");
            Assert.IsFalse(zone is IPowerRelay, "plus de frise de pouvoirs sur cette épreuve");
            Assert.IsFalse(zone.mechanism.block.gameObject.activeInHierarchy, "plus de bloc à pousser");
            yield return TestKit.Wait(0.5f);
            Film("1_le_gardien_montre");

            // pendant que le géant montre, marcher sur une pierre ne compte pas
            var calea = ChameleonCharacter.Find(CharacterId.Calea);
            yield return Step(calea, memory.stones[memory.Sequence[1]], look);
            Assert.AreEqual(0, memory.Mistakes, "on ne se trompe pas pendant qu'il montre");
            yield return TestKit.WaitUntil(() => memory.State == GuardianMemory.Phase.Listening, 6f);
            Film("2_a_vous");

            // une erreur : il gronde et rejoue la manche
            yield return Step(calea, memory.stones[memory.Sequence[1]], look);
            Assert.AreEqual(1, memory.Mistakes, "mauvaise pierre : erreur");
            Assert.AreEqual(GuardianMemory.Phase.Wrong, memory.State);
            Film("3_erreur");
            yield return TestKit.WaitUntil(() => memory.State == GuardianMemory.Phase.Listening, 8f);
            Assert.AreEqual(0, memory.Round, "même manche rejouée");

            // rester sur la pierre ne compte qu'un pas
            var first = memory.stones[memory.Sequence[0]];
            Put(calea, first.transform.position, look);
            yield return TestKit.Wait(0.8f);
            Assert.AreEqual(1, memory.Progress, "monter sur la bonne pierre : un bon pas");
            Assert.AreEqual(1, memory.Mistakes, "rester dessus ne compte pas deux fois");
            Put(calea, first.transform.position + Vector3.right * 1.6f, look);
            yield return TestKit.Wait(0.2f);

            // trois manches, à tour de rôle (chacun joue)
            int turn = 1;
            for (int round = 0; round < GuardianMemory.RoundLengths.Length; round++)
            {
                if (round > 0) yield return TestKit.WaitUntil(() => memory.State == GuardianMemory.Phase.Listening && memory.Round == round, 10f);
                Assert.AreEqual(round, memory.Round);
                for (int k = memory.Progress; k < memory.Length; k++)
                {
                    var c = ChameleonCharacter.Find(DialOrder[turn++ % 4]);
                    yield return Step(c, memory.stones[memory.Sequence[k]], look);
                }
                if (round == 1) Film("4_deuxieme_manche_gagnee");
            }
            Assert.IsTrue(memory.IsSolved, "trois manches gagnées");
            Assert.AreEqual(1, memory.Mistakes);
            yield return TestKit.WaitUntil(() => giant.State == StoneGiant.Mood.Waking, 4f);
            Assert.AreEqual(StoneGiant.Mood.Waking, giant.State, "la coulée de lumière réveille le géant");
            yield return TestKit.Wait(1.2f);
            Film("5_reveil");
            yield return TestKit.WaitUntil(() => giant.State == StoneGiant.Mood.Calm, 12f);
            Film("6_il_s_ecarte");
            Assert.IsTrue(giant.PassageOpen, "le passage est libre");
            Assert.IsFalse(giant.blockWall.enabled);
            Assert.IsTrue(zone.guardian.Silenced, "réveillé par la mémoire, il ne tire pas");
            Assert.AreEqual(0, zone.guardian.Volleys, "aucun rocher lancé");
            Assert.IsFalse(Physics.Linecast(Above(96f), Above(100.6f), 1 << Layers.Gameplay, QueryTriggerInteraction.Ignore), "plus rien ne ferme le chemin du pont");
            Assert.AreEqual(4, memory.stones.SelectMany(s => s.TurnedBy).Distinct().Count(), "les quatre joueurs ont marché sur les pierres");
            Debug.Log($"M1_REVEIL_GARDIEN suite {string.Join("-", memory.Sequence)} — erreurs {memory.Mistakes} — pas {memory.stones.Sum(s => s.Turns)}");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator M1_Palier7_les_bots_ne_jouent_pas_a_la_place_du_joueur()
        {
            yield return Arrive(false);                                     // Caléa humaine, immobile ; trois bots
            var zone = (Palier5Gardien)LevelDirector.Current.zones[Gardien];
            var memory = zone.Memory;
            yield return TestKit.WaitUntil(() => memory.State == GuardianMemory.Phase.Listening, 8f);
            float since = Time.time;
            yield return TestKit.WaitUntil(() => memory.Replays >= 1, 16f);
            Assert.GreaterOrEqual(memory.Replays, 1, "personne ne bouge : le géant remontre sa suite");
            Assert.AreEqual(0, memory.Round, "aucune manche jouée par les bots");
            Assert.AreEqual(0, memory.Progress + memory.Mistakes, "aucun pas compté");
            Assert.IsFalse(memory.stones.Any(s => s.TurnedBy.Any(id => id != CharacterId.Calea)), "les bots restent à côté de leur pierre");
            Debug.Log($"M1_GARDIEN_BOTS_REGARDENT {Time.time - since:0.0} s, remontré {memory.Replays} fois");
        }

        /// <summary>Point à 0,6 m au-dessus du sol, sur l'axe du chemin (x Blender = <paramref name="bx"/>).</summary>
        static Vector3 Above(float bx) => new Vector3(0f, 0.6f, bx);

        static void Film(string name)
        {
            var cam = Camera.main;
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
