using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Chameleo.Canopee;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Map 4 « La canopée » jouée par quatre bots dans la vraie scène, et menu de choix des maps.</summary>
    public class Map4BotsTests
    {
        const string Scene = "Niveau04_Canopee";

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
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
        }

        static IEnumerator LoadLevel()
        {
            SceneManager.LoadScene(Scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            Assert.IsNotNull(LevelDirector.Current, "scène de la map 4 chargée");
        }

        [UnityTest]
        public IEnumerator Scene_map4_charge_ses_paliers_et_pose_les_cameleons()
        {
            yield return LoadLevel();
            yield return TestKit.Wait(0.5f);
            Assert.AreEqual(5, LevelDirector.Current.zones.Length, "quatre paliers et la finale");
            foreach (var c in ChameleonCharacter.All) Assert.IsTrue(c.Motor.IsGrounded, $"{c.DisplayName} posé au sol ({c.Feet})");
        }

        static bool InImage(ChameleonCharacter c)
        {
            var v = Camera.main.WorldToViewportPoint(c.Center);
            return v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
        }

        /// <summary>Caché par les portraits de l'équipe, en bas de l'écran.</summary>
        static bool UnderPortraits(ChameleonCharacter c)
        {
            var v = Camera.main.WorldToViewportPoint(c.Center);
            var area = HUD.TeamArea;
            return !c.IsRespawning && v.z > 0f && v.y > 0f && area.width > 0f && area.Contains(new Vector2(v.x, v.y));
        }

        /// <summary>Hauteur à l'écran (pixels, télé de 1080 lignes) d'un caméléon debout.</summary>
        static float ScreenHeight(ChameleonCharacter c)
        {
            var cam = Camera.main;
            return (cam.WorldToViewportPoint(c.Feet + Vector3.up * 1.2f).y - cam.WorldToViewportPoint(c.Feet).y) * 1080f;
        }

        /// <summary>Photo prise par la caméra du jeu, dans Logs/Map4 (hors dépôt).</summary>
        static void Photo(string name)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var previous = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = previous;
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = active;
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/Map4"));
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".jpg"), tex.EncodeToJPG(88));
            Object.Destroy(tex);
            rt.Release();
        }

        static IEnumerator PlayZone(int index, float timeout)
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(index, true);
            Time.timeScale = 3f;
            var zone = dir.zones[index];
            float start = Time.time;
            float hidden = 0f, covered = 0f, split = 0f, sizes = 0f, smallest = 999f, shot = 999f;
            var who = new Dictionary<string, float>();
            var falls = new List<string>();
            var outside = new HashSet<ChameleonCharacter>();
            void Fell(ChameleonCharacter c) => falls.Add($"{c.DisplayName} depuis {c.FallSpot} « {c.Bot.Status} » {c.LastFallReason} à {Time.time - start:0} s");
            GameEvents.CharacterFell += Fell;
            while (!zone.IsComplete && Time.time - start < timeout)
            {
                var lost = Time.time - start > 3f ? ChameleonCharacter.All.Where(c => !c.IsRespawning && !InImage(c)).ToList() : new List<ChameleonCharacter>();
                if (lost.Count > 0) hidden += Time.deltaTime;
                if (Time.time - start > 3f && ChameleonCharacter.All.Any(UnderPortraits)) covered += Time.deltaTime;
                var now = new HashSet<ChameleonCharacter>(lost);
                // l'équipe séparée par une hauteur : c'est là que la caméra recule le plus
                var standing = ChameleonCharacter.All.Where(c => !c.IsRespawning).ToList();
                if (Time.time - start > 3f && standing.Count == 4 && standing.Max(c => c.Feet.y) - standing.Min(c => c.Feet.y) > 5f)
                {
                    float px = standing.Min(ScreenHeight);
                    split += Time.deltaTime;
                    sizes += px * Time.deltaTime;
                    smallest = Mathf.Min(smallest, px);
                    if (px < shot * 0.93f) { shot = px; Photo($"palier{index + 1}_plus_petit"); }
                }
                foreach (var c in lost)
                {
                    if (!outside.Contains(c))
                    {
                        var v = Camera.main.WorldToViewportPoint(c.Center);
                        Debug.Log($"MAP4 SORTIE {c.DisplayName} « {c.Bot.Status} » à {Time.time - start:0.0} s, image ({v.x:0.00} ; {v.y:0.00}), pieds {c.Feet}, recul {GroupCamera.Main.Zoom:0.00}/{GroupCamera.Main.MaxZoomLimit:0.00}, écartés [{string.Join(",", GroupCamera.Main.Stragglers.Select(x => x.DisplayName))}], autres [{string.Join(" ", ChameleonCharacter.All.Where(x => x != c).Select(x => $"{x.DisplayName} {x.Feet}"))}]");
                    }
                    string key = $"{c.DisplayName} « {c.Bot.Status} »";
                    who[key] = who.TryGetValue(key, out float t) ? t + Time.deltaTime : Time.deltaTime;
                }
                outside = now;
                yield return null;
            }
            Time.timeScale = 1f;
            GameEvents.CharacterFell -= Fell;
            string status = string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.State} {c.Feet} « {c.Bot.Status} »"));
            Debug.Log($"MAP4 PALIER {zone.index} ({zone.title}) : {(zone.IsComplete ? "réussi" : "ÉCHEC")} en {Time.time - start:0} s de jeu — chutes {dir.Falls} [{string.Join(" ; ", falls)}] — quelqu'un sous les portraits {covered:0.0} s, hors image {hidden:0.0} s [{string.Join(", ", who.Select(w => $"{w.Key} {w.Value:0.0} s"))}] — {status}");
            if (split > 0f) Debug.Log($"MAP4 TAILLE palier {zone.index} : équipe séparée {split:0} s, plus petit caméléon {sizes / split:0.0} px en moyenne, {smallest:0.0} px au pire (télé 1080)");
            Assert.Less(hidden, 2.5f, "les quatre restent à l'image");
            Assert.IsTrue(zone.IsComplete, $"map 4, palier {zone.index} « {zone.title} » non terminé par les bots. État : {status}");
        }

        [UnityTest] public IEnumerator M4_Palier1_le_ruisseau_tari() { yield return PlayZone(0, 150f); }
        [UnityTest] public IEnumerator M4_Palier2_le_jardin_de_lune([Values(1, 2, 3, 4, 5, 6)] int essai) { yield return PlayZone(1, 200f); }
        [UnityTest] public IEnumerator M4_Palier3_le_defile_des_epines([Values(1, 2, 3, 4, 5, 6)] int essai) { yield return PlayZone(2, 220f); }
        [UnityTest] public IEnumerator M4_Palier4_l_ascension([Values(1, 2, 3, 4)] int essai) { yield return PlayZone(3, 220f); }

        /// <summary>Une branche tombe au dernier moment : le lotus, enfoncé, se redresse avant qu'on débarque ; personne ne glisse sous le rebord.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator M4_Palier4_une_branche_a_l_arrivee_ne_fait_tomber_personne()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(3, true);
            var zone = (Palier4Ascension)dir.zones[3];
            var sink = typeof(Palier4Ascension).GetField("sink", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Time.timeScale = 3f;
            yield return TestKit.WaitUntil(() => zone.Stage == Palier4Ascension.Etage.Branches && zone.topY - zone.Height < 0.1f, 200f);
            sink.SetValue(zone, 1.6f);
            float lowest = 99f, end = Time.time + 25f;
            string who = "";
            while (!zone.IsComplete && Time.time < end)
            {
                foreach (var c in ChameleonCharacter.All)
                    if (!c.IsRespawning && c.Feet.y < lowest) { lowest = c.Feet.y; who = $"{c.DisplayName} {c.Feet} « {c.Bot.Status} »"; }
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"MAP4 ARRIVEE au plus bas {lowest:0.0} m ({who}), fini {zone.IsComplete}");
            Assert.Greater(lowest, zone.topY - 3.5f, $"personne ne tombe du lotus à l'arrivée : {who}");
            Assert.IsTrue(zone.IsComplete, "l'équipe débarque");
        }

        /// <summary>Une chute au milieu de la branche : il reprend près des autres, dans l'image, au lieu de repartir de l'entrée.</summary>
        [UnityTest]
        public IEnumerator M4_Palier3_apres_une_chute_on_rejoint_l_equipe()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(2, true);
            Time.timeScale = 2f;
            var who = ChameleonCharacter.Find(CharacterId.Caleon);
            yield return TestKit.WaitUntil(() => ChameleonCharacter.All.All(c => c.Feet.z > 78f), 60f);
            who.Trail.Clear();                                    // le pire cas : aucun endroit sûr gardé
            who.FallAndRespawn("vide");
            yield return TestKit.WaitUntil(() => !who.IsRespawning, 10f);
            float behind = ChameleonCharacter.All.Where(c => c != who).Min(c => c.Feet.z) - who.Feet.z;
            float hidden = 0f;
            for (float t = 0f; t < 5f; t += Time.deltaTime) { if (!InImage(who)) hidden += Time.deltaTime; yield return null; }
            Time.timeScale = 1f;
            Debug.Log($"MAP4 REPRISE palier 3 : {behind:0.0} m derrière le dernier, hors image {hidden:0.0} s");
            Assert.Less(behind, 4f, "il reprend près de l'équipe");
            Assert.Less(hidden, 1.5f, "et reste à l'image");
        }

        /// <summary>
        /// Quatre joueurs simulés : lents (ils répondent 0,9 à 2,1 s après l'appel de leur pouvoir, voient un danger 0,6 s après son annonce,
        /// sautent la queue avec une erreur de ±0,35 s, et l'un des quatre tire parfois du mauvais côté) ou absents (aucune touche). Le combat
        /// doit toujours se terminer ; la durée des lents donne une idée d'un groupe débutant, sans la prouver.
        /// </summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator M4_Combat_quatre_joueurs([Values("lents", "absents")] string groupe)
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(4, true);
            Time.timeScale = 3f;
            yield return TestKit.WaitUntil(() => CombatVenon.Current && CombatVenon.Current.Act == CombatVenon.Acte.Morsure, 150f);
            var fight = CombatVenon.Current;
            Assert.IsNotNull(fight, "le combat commence");
            var hero = ((FinaleCouronne)dir.zones[4]).Hero;
            var inputs = new Dictionary<CharacterId, ProgrammableInputSource>();
            foreach (var c in ChameleonCharacter.All) c.SetHumanInput(inputs[c.Id] = new ProgrammableInputSource(ControllerKind.Phone));
            var since = new float[4];
            var reply = new float[4];
            var hand = new SlowHand(hero);
            float start = Time.time, alone = 0f, idle = 0f;
            var acts = new Dictionary<CombatVenon.Acte, float>();
            var waits = new List<(float time, CombatVenon.Acte act, float at)>();                    // attentes : personne n'a rien d'utile à faire
            while (!dir.LevelFinished && Time.time - start < 600f)
            {
                bool any = false;
                foreach (var pair in inputs)
                {
                    int i = (int)pair.Key;
                    bool asked = hero.IsAsked(pair.Key);
                    any |= asked;
                    if (asked && since[i] <= 0f) reply[i] = Random.Range(0.9f, 2.1f);
                    since[i] = asked ? since[i] + Time.deltaTime : 0f;
                    pair.Value.Power = groupe == "lents" && since[i] > reply[i] && Mathf.Repeat(since[i], 0.6f) < 0.3f;
                }
                if (groupe == "lents") hand.Steer(inputs);                                         // sans joystick, le jeu esquiverait à leur place
                if (any) alone += Time.deltaTime;
                if (!fight) { yield return null; continue; }
                acts.TryGetValue(fight.Act, out float spent);
                acts[fight.Act] = spent + Time.deltaTime;
                any |= hero.JumpAt > Time.time || hero.Threats.Exists(t => t.radius > 3f);               // une morsure à esquiver, la queue à sauter
                if (!any) idle += Time.deltaTime;
                else { if (idle > 2f) waits.Add((idle, fight.Act, Time.time - start - idle)); idle = 0f; }
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"MAP4 COMBAT joueurs {groupe} : {(dir.LevelFinished ? "gagné" : "NON TERMINÉ")} en {Time.time - start:0} s — coups {fight.Hits}, blessures {fight.Wounds}, reprises {fight.Restarts}, un pouvoir attendu pendant {alone:0} s");
            Debug.Log($"MAP4 COMBAT actes {groupe} : " + string.Join(", ", acts.Select(a => $"{a.Key} {a.Value:0} s")));
            Debug.Log($"MAP4 COMBAT attentes {groupe} (plus de 2 s, la fin à part) : " + string.Join(", ", waits.OrderByDescending(w => w.time).Select(w => $"{w.time:0.0} s à {w.at:0} s ({w.act})")));
            Assert.IsTrue(dir.LevelFinished, "jamais bloqué, même sans réponse");
            Assert.AreEqual(6, fight.Hits);
        }

        /// <summary>Quatre pouces de débutants sur les joysticks du combat.</summary>
        class SlowHand
        {
            const float Late = 0.6f, JumpError = 0.35f, WrongTurn = 0.7f, Margin = 1.2f;
            readonly Combattant hero;
            readonly System.Random dice = new System.Random() /* maladresses différentes à chaque essai */;
            readonly Dictionary<Vector3, float> seen = new Dictionary<Vector3, float>();
            readonly Vector3 center;
            float plannedFor = -1f, jumpAt = -1f, wrongUntil, nextDoubt;
            CharacterId wrong;

            public SlowHand(Combattant fighter) { hero = fighter; center = fighter.Position; }

            public void Steer(Dictionary<CharacterId, ProgrammableInputSource> inputs)
            {
                float now = Time.time;
                Vector3 flee = Vector3.zero;
                foreach (var gone in seen.Keys.Where(k => !hero.Threats.Exists(t => t.at == k)).ToArray()) seen.Remove(gone);
                foreach (var t in hero.Threats)
                {
                    if (!seen.TryGetValue(t.at, out float at)) seen[t.at] = at = now;
                    if (now - at < Late) continue;
                    Vector3 d = Vector3.ProjectOnPlane(hero.Position - t.at, Vector3.up);
                    if (d.magnitude < t.radius + Margin) flee += (d.sqrMagnitude > 0.05f ? d.normalized : Vector3.right) + (center - hero.Position) * 0.05f;
                }
                Vector3 to = Vector3.ProjectOnPlane((hero.Prey ?? center) - hero.Position, Vector3.up);
                Vector3 wish = flee.sqrMagnitude > 0.01f ? flee.normalized : to.magnitude > (hero.Prey.HasValue ? hero.PunchReach - 1.2f : 2f) ? to.normalized : Vector3.zero;
                if (now > nextDoubt)                                                          // l'un d'eux part du mauvais côté un court instant
                {
                    nextDoubt = now + 2.5f;
                    wrong = (CharacterId)dice.Next(4);
                    wrongUntil = now + WrongTurn;
                }
                if (hero.JumpAt > 0f && !Mathf.Approximately(hero.JumpAt, plannedFor))
                {
                    plannedFor = hero.JumpAt;
                    jumpAt = hero.JumpAt - 0.2f + ((float)dice.NextDouble() * 2f - 1f) * JumpError;
                }
                bool jump = jumpAt > 0f && now >= jumpAt && now < jumpAt + 0.15f;
                foreach (var pair in inputs)
                {
                    Vector2 stick = CharacterMotor.WorldToInput(wish);
                    pair.Value.Move = pair.Key == wrong && now < wrongUntil ? -stick : stick;
                    pair.Value.Jump = jump && pair.Key == CharacterId.Caleon;
                }
            }
        }

        /// <summary>Photo de ce que voit la caméra. Sans fenêtre, pas de capture d'écran : la caméra seule, donc sans les textes ni les sceaux.</summary>
        static void Photo(RenderTexture target, string folder, float at)
        {
            var cam = Camera.main;
            cam.targetTexture = target;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = target;
            var tex = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, at.ToString("000.0", System.Globalization.CultureInfo.InvariantCulture) + ".jpg"), tex.EncodeToJPG(88));
            Object.Destroy(tex);
        }

        static string PhotoFolder(string name)
        {
            string folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/" + name));
            System.IO.Directory.CreateDirectory(folder);
            return folder;
        }

        /// <summary>Photos du combat à vitesse réelle, pour juger le cadrage et la lisibilité à l'œil (Logs/Combat, hors du dépôt).</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator Diag_Combat_captures()
        {
            yield return TestKit.TvScreen(1280, 720);
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(4, true);
            string folder = PhotoFolder("Combat");
            Time.timeScale = 3f;
            yield return TestKit.WaitUntil(() => CombatVenon.Current, 90f);
            Time.timeScale = 1f;
            var target = new RenderTexture(1280, 720, 24);
            float start = Time.time;
            for (int i = 0; !dir.LevelFinished && Time.time - start < 150f; i++)
            {
                while (Time.time - start < i * 1.2f) yield return null;
                Photo(target, folder, i * 1.2f);
                yield return null;
            }
            Object.Destroy(target);
            Assert.IsTrue(dir.LevelFinished, "le combat va jusqu'au bout");
        }

        /// <summary>
        /// Photos d'un palier joué par les bots à vitesse réelle (Logs/Palier_n, hors du dépôt).
        /// </summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator Diag_Palier_captures([Values(1, 2, 3, 4)] int palier)
        {
            yield return TestKit.TvScreen(1280, 720);
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(palier - 1, true);
            string folder = PhotoFolder("Palier_" + palier);
            var target = new RenderTexture(1280, 720, 24);
            float start = Time.time;
            for (int i = 0; !dir.zones[palier - 1].IsComplete && Time.time - start < 90f; i++)
            {
                while (Time.time - start < i * 1.2f) yield return null;
                Photo(target, folder, i * 1.2f);
                yield return null;
            }
            Object.Destroy(target);
            Assert.IsTrue(dir.zones[palier - 1].IsComplete, "le palier va jusqu'au bout");
        }

        /// <summary>Ordre imposé : les quatre se réunissent, la fusion, puis seulement le combat, en trois actes et un dernier geste, puis la fin.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator M4_Finale_fusion_puis_combat_de_Venon_puis_fin()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(4, true);
            var finale = (FinaleCouronne)dir.zones[4];
            Time.timeScale = 2f;
            yield return TestKit.WaitUntil(() => FusionCinematic.Current == FusionCinematic.Step.Birth, 90f);
            Assert.IsNull(CombatVenon.Current, "pas de combat avant la fusion");
            Assert.IsFalse(finale.venon.Shown, "Venon dort encore");
            yield return TestKit.WaitUntil(() => CombatVenon.Current && CombatVenon.Current.Act == CombatVenon.Acte.Morsure, 60f);
            var fight = CombatVenon.Current;
            Assert.IsNotNull(fight, "le combat suit la fusion");
            Assert.AreEqual(FusionCinematic.Step.Done, FusionCinematic.Current, "la fusion est terminée avant le combat");
            Assert.IsTrue(finale.venon.Shown && finale.fusion.creature.Visible, "les deux adversaires sont là");
            var acts = new List<CombatVenon.Acte>();
            float start = Time.time;
            while (!dir.LevelFinished && Time.time - start < 420f)
            {
                if (fight && (acts.Count == 0 || acts[acts.Count - 1] != fight.Act)) acts.Add(fight.Act);
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"MAP4 COMBAT {(dir.LevelFinished ? "gagné" : "NON TERMINÉ")} en {Time.time - start:0} s — actes {string.Join(">", acts)} — coups {fight.Hits}, blessures {fight.Wounds}, reprises {fight.Restarts}, pouvoirs [{string.Join(" ; ", fight.Roles.Select(r => $"{r.Key} : {string.Join(",", r.Value)}"))}]");
            CollectionAssert.AreEqual(new[] { CombatVenon.Acte.Morsure, CombatVenon.Acte.Venin, CombatVenon.Acte.Brume, CombatVenon.Acte.Coeur, CombatVenon.Acte.Paix }, acts);
            Assert.AreEqual(6, fight.Hits, "six coups réussis, six fleurs");
            foreach (var act in new[] { CombatVenon.Acte.Morsure, CombatVenon.Acte.Venin, CombatVenon.Acte.Brume, CombatVenon.Acte.Coeur })
                Assert.AreEqual(4, fight.Roles.TryGetValue(act, out var who) ? who.Count : 0, $"les quatre pouvoirs servent pendant l'acte {act}");
            Assert.IsTrue(finale.blooms.All(b => b.gameObject.activeSelf), "la Couronne a refleuri");
            Assert.IsTrue(dir.LevelFinished, "la map 4 se termine");
        }

        [Test]
        public void Menu_propose_les_quatre_maps_dans_l_ordre()
        {
            Assert.AreEqual(new[] { "Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere", "Niveau04_Canopee" },
                            MapCatalog.Maps.Select(m => m.scene).ToArray());
            MapCatalog.Select(0);
            MapCatalog.Step(-1);
            Assert.AreEqual("Niveau04_Canopee", MapCatalog.Current.scene, "◀ depuis la map 1 revient à la map 4");
            MapCatalog.Step(1);
            Assert.AreEqual("Niveau01_GrandeForet", MapCatalog.Current.scene);
            Assert.AreEqual("Niveau02_ChutesEmeraude", MapCatalog.NextOf("Niveau01_GrandeForet"), "la map 1 enchaîne sur la map 2");
            Assert.AreEqual("Niveau03_GrottesLumiere", MapCatalog.NextOf("Niveau02_ChutesEmeraude"), "la map 2 enchaîne sur la nouvelle map 3");
            Assert.AreEqual("Niveau04_Canopee", MapCatalog.NextOf("Niveau03_GrottesLumiere"));
            Assert.AreEqual("Accueil", MapCatalog.NextOf("Niveau04_Canopee"), "fin de campagne : retour à l'accueil");
            Assert.IsFalse(Application.CanStreamedLevelBeLoaded("Niveau03_GrottesCristal"), "l'ancienne map 3 est introuvable");
            Assert.IsNull(Resources.Load<Sprite>("Chameleo/Mondes/Niveau03_GrottesCristal"), "ni son image de monde");
        }
    }
}
