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
            TestKit.RestoreScreen();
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

        static IEnumerator Load(string scene, int width = 1280, int height = 720)
        {
            if (scene == Map1) yield return TestKit.TvScreen(width, height);    // map 1 : format du navigateur (16:9 par défaut)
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
            Assert.IsNotNull(CaleaGuidePanel.Instance, "zone de Caléa dans le HUD");
        }

        // ------------------------------------------------------------------ map 1 — La grande forêt

        [UnityTest] public IEnumerator M1_Scene_huit_paliers_et_cameleons_au_sol() { yield return Scene(Map1, 8); }
        [UnityTest] public IEnumerator M1_Palier1_pierres_de_couleur_Caleo_stabilise_l_orange() { yield return PlayZone(Map1, 0, 160f); }
        [UnityTest, Timeout(600000)] public IEnumerator M1_Palier2_porte_de_ronces_mecanisme_cache() { yield return BrambleGate(); }
        [UnityTest] public IEnumerator M1_Palier3_branche_levier_et_pont_levis() { yield return PlayZone(Map1, 2, 160f); }

        /// <summary>
        /// « La branche » (palier 3 sur 7) : le pont-levis se dresse sur la rive d'arrivée tant que le levier n'est pas tiré. Le premier
        /// caméléon (Caléon) passe au-dessus du trou en se balançant à la branche : il doit contourner le pont dressé, jamais le traverser.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator M1_Palier3_personne_ne_traverse_le_pont_dresse()
        {
            yield return Load(Map1);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(2, true);
            var zone = (Chameleo.Level01.Palier2Branche)dir.zones[2];
            var renderers = zone.bridge.leaf.GetComponentsInChildren<Renderer>();
            var raised = renderers[0].bounds;
            foreach (var r in renderers) raised.Encapsulate(r.bounds);
            var inside = new System.Collections.Generic.List<string>();
            Time.timeScale = 3f;
            float start = Time.time;
            while (!zone.IsComplete && Time.time - start < 160f)
            {
                if (!zone.bridge.IsDown)
                    foreach (var c in ChameleonCharacter.All)
                    {
                        var p = c.Center;
                        bool within = p.x > raised.min.x - 0.25f && p.x < raised.max.x + 0.25f && p.z > raised.min.z - 0.25f
                                      && p.z < raised.max.z + 0.25f && p.y < raised.max.y && p.y > raised.min.y - 0.5f;
                        if (within && inside.Count < 12) inside.Add($"{c.DisplayName} {p} ({c.State})");
                    }
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"M1 PONT DRESSÉ {raised.min} → {raised.max} : {inside.Count} passages à travers — {string.Join(" | ", inside)}");
            Assert.IsTrue(zone.IsComplete, "La branche réussie par les bots");
            Assert.IsEmpty(inside, "aucun caméléon ne traverse le pont-levis dressé");
            Assert.AreEqual(0, dir.Falls, "aucune chute dans le trou");
        }
        [UnityTest] public IEnumerator M1_Palier4_esprit_et_buissons() { yield return PlayZone(Map1, 3, 200f); }
        [UnityTest, Timeout(600000)] public IEnumerator M1_Palier5_gue_invisible() { yield return InvisibleFord(); }
        /// <summary>
        /// Gué (retour de la professeure, décembre 2026) : une pierre fragile cède dès qu'un pied la touche, à l'arrêt, en marchant ou
        /// en courant. Un sol d'essai mène Caléo jusqu'au bord de la pierre ; lancé à l'allure voulue, il ne doit jamais la franchir.
        /// </summary>
        [UnityTest, Timeout(200000)]
        public IEnumerator M1_Gue_une_pierre_fragile_fait_tomber_meme_en_courant([Values(0f, 0.5f, 1f)] float pace)
        {
            yield return Load(Map1);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(4, true);
            var zone = (Chameleo.Level01.GueInvisible)dir.zones[4];
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;
            foreach (var s in zone.stones) s.ShowNow(60f);
            yield return TestKit.Wait(1.5f);
            var stone = zone.stones.First(s => s.fragile);
            Assert.IsTrue(stone.IsSolid && stone.solid.enabled, "la pierre fragile tient tant que personne n'y touche");
            var top = stone.solid.bounds;
            Vector3 run = top.center - zone.checkpoint.transform.position;
            run.y = 0f;
            run.Normalize();
            float half = Mathf.Max(stone.size.x, stone.size.y) * 0.5f + 0.06f;
            var floor = new GameObject("Sol_Essai", typeof(BoxCollider)) { layer = Layers.Ground };
            floor.transform.SetPositionAndRotation(new Vector3(top.center.x, top.max.y - 0.25f, top.center.z) - run * (half + 2f), Quaternion.LookRotation(run));
            floor.GetComponent<BoxCollider>().size = new Vector3(1.2f, 0.5f, 4f);
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            var input = new ProgrammableInputSource(ControllerKind.Scripted);
            caleo.SetHumanInput(input);
            int falls = dir.Falls;
            Vector3 start = pace > 0f ? floor.transform.position - run * 1.6f : new Vector3(top.center.x, top.max.y, top.center.z);
            caleo.Teleport(start + Vector3.up * 0.05f, Quaternion.LookRotation(run));
            yield return null;
            input.Move = CharacterMotor.WorldToInput(run) * pace;
            float far = 0f;
            for (float t = 0f; t < 6f && dir.Falls == falls; t += Time.deltaTime)
            {
                if (caleo.Motor.IsGrounded && !caleo.IsRespawning) far = Mathf.Max(far, Vector3.Dot(caleo.Feet - top.center, run));
                yield return null;
            }
            input.Move = Vector2.zero;
            Object.Destroy(floor);
            Debug.Log($"M1_GUE allure {pace} : pierre {(stone.solid.enabled ? "intacte" : "effondrée")}, chutes {dir.Falls - falls}, plus loin posé {far:0.00} m");
            Assert.IsFalse(stone.solid.enabled, $"la pierre fragile cède au premier contact (allure {pace})");
            Assert.Greater(dir.Falls, falls, $"Caléo tombe dans l'eau, même lancé (allure {pace})");
            Assert.Less(far, half, $"Caléo n'atteint jamais l'autre bord de la pierre (allure {pace})");
        }

        /// <summary>
        /// Map 1 (retour de la professeure, décembre 2026) : aucune présentation d'épreuve ne fige le jeu ; ce qu'il faut actionner porte
        /// la couleur du caméléon dont le pouvoir sert, et les pierres pièges du palier 1 sont colorées elles aussi et cèdent aussitôt.
        /// </summary>
        [UnityTest]
        public IEnumerator M1_Couleurs_dans_le_decor_sans_presentation()
        {
            yield return Load(Map1);
            Assert.AreEqual(0, TrialTeaserCatalog.CountFor(Map1), "aucune présentation au catalogue de la map 1");
            Assert.IsEmpty(Object.FindObjectsByType<TrialTeaser>(FindObjectsInactive.Include, FindObjectsSortMode.None), "aucune présentation posée dans la map 1");
            var dir = LevelDirector.Current;
            float until = Time.time + 6f;
            while (Time.time < until)
            {
                foreach (var c in ChameleonCharacter.All) Assert.IsFalse(c.InputLocked, $"{c.DisplayName} n'est jamais figé au début d'un palier");
                yield return null;
            }
            var stones = Object.FindObjectsByType<Chameleo.Level01.SinkingPlatform>(FindObjectsInactive.Include, FindObjectsSortMode.None);   // posées sur le décor importé
            var traps = stones.Where(s => s.trap).ToArray();
            Assert.AreEqual(2, traps.Length, "deux pierres pièges au palier 1");
            foreach (var t in traps)
            {
                Assert.AreEqual(0f, t.delay, $"{t.name} cède dès qu'on s'y pose");
                Color.RGBToHSV(t.color, out _, out float sat, out _);
                Assert.Greater(sat, 0.5f, $"{t.name} est colorée comme une vraie pierre (réflexion)");
                Assert.IsTrue(stones.Any(s => !s.trap && s.color == t.color), $"{t.name} a la même couleur qu'une bonne pierre");
            }
            var cues = Object.FindObjectsByType<AffinityCue>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(cues, "repères de couleur posés sur ce qu'il faut actionner");
        }

        [UnityTest] public IEnumerator M1_Palier6_Caleo_traverse_et_tire_le_bon_levier() { yield return PlayZone(Map1, 5, 200f); }
        [UnityTest, Timeout(400000)] public IEnumerator M1_Palier6_chaque_levier_peut_etre_le_bon([Values(0, 1, 2)] int lever) { yield return EachLever(lever); }
        /// <summary>Même épreuve sur un écran ultra-large (21:9) : le bas de l'image est le plus relevé par les portraits.</summary>
        [UnityTest, Timeout(400000)] public IEnumerator M1_Palier6_chaque_levier_ecran_21_9([Values(0, 1, 2)] int lever) { yield return EachLever(lever, 1680, 720); }

        /// <summary>
        /// Le bon levier est tiré au sort : quel qu'il soit (même le plus éloigné, derrière la ligne de sortie), les bots coopèrent
        /// et le palier se termine — Caléane révèle les signes, Caléo tire le levier du signe du pont, le pont s'abaisse, tous passent.
        /// </summary>
        static IEnumerator EachLever(int index, int width = 1280, int height = 720)
        {
            yield return Load(Map1, width, height);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(5, true);
            var zone = (Chameleo.Level01.Palier4Leviers)dir.zones[5];
            var levers = zone.Levers;
            Assert.AreEqual(3, levers.Length, "trois leviers");
            zone.ChooseGood(levers[index]);
            Assert.AreSame(levers[index], zone.good, "bon levier imposé");
            int held = 0;
            string before = "";
            System.Action<ChameleonCharacter> fell = c => Debug.Log($"M1_LEVIER CHUTE {c.DisplayName} « {c.LastFallReason} » pieds {c.Feet:F2} — image d'avant : {before}");
            GameEvents.CharacterFell += fell;
            Time.timeScale = 3f;
            float start = Time.time;
            while (!zone.IsComplete && Time.time - start < 200f)
            {
                var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
                if (caleo && CameraFrameLimit.IsHeld(caleo)) held++;
                if (caleo) before = $"{caleo.State} pieds {caleo.Feet:F2} vitesse {caleo.Motor.Velocity:F1} sol {caleo.Motor.IsGrounded} langue {(caleo.Tongue.Target as Component)?.name ?? "-"} « {caleo.Bot?.Status} » retenu {CameraFrameLimit.Held(caleo):F2}";
                yield return null;
            }
            Time.timeScale = 1f;
            GameEvents.CharacterFell -= fell;
            string status = string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.State} {c.Feet} « {c.Bot.Status} »"));
            Debug.Log($"M1_LEVIER {levers[index].name} : {(zone.IsComplete ? "réussi" : "ÉCHEC")} en {Time.time - start:0} s de jeu, Caléo retenu au bord {held} images, chutes {dir.Falls} — {status}");
            Assert.IsTrue(zone.IsComplete, $"bon levier {levers[index].name} : palier non terminé. État : {status}");
            Assert.IsTrue(zone.ColorsSeen, "Caléane a révélé les signes");
        }
        /// <summary>
        /// Caléo attend de l'autre côté du ravin (Caléane immobile au bord), puis les couleurs apparaissent et il part vers le levier le
        /// plus lointain. Il doit repartir en marchant : pendant l'attente, le minuteur de blocage restait figé à sa position et, au
        /// premier pas, le bot se croyait bloqué depuis longtemps — il faisait un « saut de dégagement » qui le jetait dans le ravin.
        /// Le test met le minuteur dans cet état (figé depuis 5 s, à sa place) pendant l'attente : un bot arrivé doit le remettre à zéro.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator M1_Palier6_apres_une_longue_attente_Caleo_repart_sans_sauter()
        {
            yield return Load(Map1);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(5, true);
            var zone = (Chameleo.Level01.Palier4Leviers)dir.zones[5];
            zone.ChooseGood(zone.Levers[2]);                                   // le levier le plus lointain : Caléo doit marcher
            var caleane = ChameleonCharacter.Find(CharacterId.Caleane);
            caleane.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));
            yield return null;
            caleane.Teleport(zone.bridgeStart.position - Vector3.forward * 1.2f, caleane.transform.rotation);
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            int falls = dir.Falls;
            Time.timeScale = 3f;
            yield return TestKit.WaitUntil(() => caleo.Bot.Status.StartsWith("attend les signes"), 60f);
            Assert.IsTrue(caleo.Bot.Status.StartsWith("attend les signes"), $"Caléo attend de l'autre côté (« {caleo.Bot.Status} »)");
            yield return TestKit.Wait(1.5f);
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(BotBrain).GetField("lastPosition", flags).SetValue(caleo.Bot, caleo.Feet);
            typeof(BotBrain).GetField("lastProgressTime", flags).SetValue(caleo.Bot, Time.time - 5f);
            yield return null;
            yield return null;
            string jumpBefore = caleo.Bot.LastJump;
            zone.Sign.Reveal(6f, caleane);                                     // les couleurs apparaissent : Caléo part vers le levier
            var stuckJumps = new System.Collections.Generic.List<string>();
            float start = Time.time;
            while (!zone.bridge.IsDown && Time.time - start < 60f)
            {
                string jump = caleo.Bot.LastJump;
                if (jump != jumpBefore && jump.StartsWith("dégagement") && !stuckJumps.Contains(jump)) stuckJumps.Add(jump);
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"M1_ATTENTE pont baissé {zone.bridge.IsDown} en {Time.time - start:0} s, chutes {dir.Falls - falls}, " +
                      $"sauts de dégagement {stuckJumps.Count} {string.Join(" | ", stuckJumps)} — Caléo {caleo.Feet:F1} « {caleo.Bot.Status} »");
            Assert.IsEmpty(stuckJumps, "Caléo repart sans saut de dégagement au bord du ravin");
            Assert.AreEqual(0, dir.Falls - falls, "aucune chute");
            Assert.IsTrue(zone.bridge.IsDown, "Caléo tire le levier qui porte le signe du pont");
        }

        /// <summary>
        /// Regroupement (joueuse isolée, mécanisme attendu) : au gué invisible (palier 5), l'équipe attend le prisme de Caléane, qui
        /// est une joueuse partie explorer en arrière. Retenue par le bord de l'image, elle est rejointe par les bots qui attendent :
        /// ils reculent vers elle sur un sol sûr, sans chute, à quelques mètres au plus de leur point d'attente, et elle gagne de la
        /// place. Puis Caléane revient faire surgir le gué : les bots reprennent leur place et tout le monde traverse (personne
        /// n'attend indéfiniment).
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator M1_Attente_les_bots_rejoignent_une_joueuse_retenue_au_bord()
        {
            yield return Load(Map1);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(4, true);
            var zone = dir.zones[4];
            var caleane = ChameleonCharacter.Find(CharacterId.Caleane);
            var pad = new ProgrammableInputSource(ControllerKind.Phone);
            caleane.SetHumanInput(pad);
            var waiters = new[] { CharacterId.Caleo, CharacterId.Calea, CharacterId.Caleon }.Select(ChameleonCharacter.Find).ToList();
            int falls = dir.Falls;
            Time.timeScale = 3f;
            System.Func<bool> waiting = () => waiters.All(w => w.Bot.Status.StartsWith("attend le prisme de Caléane") && Flat(w.Feet - w.Bot.CurrentOrder.point) < 1f);
            yield return TestKit.WaitUntil(waiting, 30f);
            Assert.IsTrue(waiting(), "l'équipe attend le prisme au bord du gué : " + string.Join(", ", waiters.Select(w => $"{w.DisplayName} « {w.Bot.Status} »")));
            yield return TestKit.Wait(1f);
            var bases = waiters.ToDictionary(w => w, w => w.Bot.CurrentOrder.point);

            // elle part explorer en arrière (vers l'esprit de la forêt) en suivant le NavMesh, jusqu'à être retenue par le bord de l'image :
            // la caméra de côté (référence Blender) laisse toute la largeur de l'écran, d'où un but lointain (l'entrée de la porte de ronces)
            Vector3 post = caleane.Feet;
            Vector3 far = dir.zones[1].checkpoint.points[0].position;
            Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(far, out var spot, 3f, UnityEngine.AI.NavMesh.AllAreas), "sol derrière l'équipe");
            var trail = new UnityEngine.AI.NavMeshPath();
            UnityEngine.AI.NavMesh.SamplePosition(post, out var from, 2f, UnityEngine.AI.NavMesh.AllAreas);
            UnityEngine.AI.NavMesh.CalculatePath(from.position, spot.position, UnityEngine.AI.NavMesh.AllAreas, trail);
            float held = 0f, farthest = 0f, walk = Time.time;
            var joined = new System.Collections.Generic.HashSet<ChameleonCharacter>();
            int corner = 1;
            while (Time.time - walk < 24f && held < 8f)
            {
                while (corner < trail.corners.Length - 1 && Flat(trail.corners[corner] - caleane.Feet) < 0.5f) corner++;
                Vector3 to = trail.corners[Mathf.Min(corner, trail.corners.Length - 1)] - caleane.Feet;
                pad.Move = Flat(to) > 0.3f ? CharacterMotor.WorldToInput(new Vector3(to.x, 0f, to.z).normalized) : Vector2.zero;
                if (CameraFrameLimit.IsHeld(caleane)) held += Time.deltaTime;
                farthest = Mathf.Max(farthest, Flat(caleane.Feet - post));
                foreach (var w in waiters) if (w.Bot.RegroupingWith == caleane) joined.Add(w);
                yield return null;
            }
            pad.Move = Vector2.zero;
            var moved = waiters.ToDictionary(w => w, w => Vector3.Dot(w.Feet - bases[w], (caleane.Feet - bases[w]).normalized));
            Debug.Log($"M1_REGROUPEMENT Caléane : {farthest:0.0} m de son départ (chemin de {Length(trail.corners):0.0} m), retenue {held:0.0} s ; " +
                      string.Join(" ; ", waiters.Select(w => $"{w.DisplayName} rapproché de {moved[w]:0.0} m, à {Flat(w.Feet - bases[w]):0.0} m de son point " +
                                                              $"(« {w.Bot.Status} »)")) + $" ; chutes {dir.Falls - falls}");
            Assert.AreEqual(0, dir.Falls - falls, "aucune chute pendant le regroupement");
            Assert.IsNotEmpty(joined, "un bot qui attend rejoint la joueuse retenue au bord");
            Assert.GreaterOrEqual(moved.Values.Max(), 1.5f, "le bot qui attend se rapproche vraiment d'elle");
            foreach (var w in waiters) Assert.LessOrEqual(Flat(w.Feet - bases[w]), 5.5f, $"{w.DisplayName} reste près de son point d'attente");

            // elle revient faire surgir le gué (redevenue bot) : les bots reprennent leur place et tout le monde traverse
            caleane.SetHumanInput(null);
            var team = waiters.Append(caleane).ToList();
            yield return TestKit.WaitUntil(() => team.All(zone.IsPastExit), 120f);
            Time.timeScale = 1f;
            Debug.Log($"M1_REGROUPEMENT traversée : {string.Join(", ", team.Select(c => $"{c.DisplayName} {c.Feet:F1} « {(c.Bot ? c.Bot.Status : "")} »"))} ; chutes {dir.Falls - falls}");
            Assert.IsTrue(team.All(zone.IsPastExit), "toute l'équipe traverse le gué après le regroupement");
            Assert.AreEqual(0, dir.Falls - falls, "aucune chute");
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        static float Length(Vector3[] corners)
        {
            float total = 0f;
            for (int i = 1; i < corners.Length; i++) total += Vector3.Distance(corners[i - 1], corners[i]);
            return total;
        }

        [UnityTest, Timeout(600000)] public IEnumerator M1_Palier7_reveil_du_gardien_chaque_pouvoir_compte() { yield return GuardianBridge(); }
        [UnityTest] public IEnumerator M1_Finale_coeur_de_la_foret() { yield return Finale(Map1, 7); }

        /// <summary>
        /// Frise des relais de pouvoirs (code couleur de la map 1) : pendant la porte de ronces, trois pastilles dans l'ordre
        /// (Caléane, Caléon, Caléo) ; la roue trouvée coche la première.
        /// </summary>
        [UnityTest]
        public IEnumerator M1_Frise_des_pouvoirs_suit_le_relais()
        {
            yield return Load(Map1);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(1, true);
            var gate = (Chameleo.Level01.PorteDeRonces)dir.zones[1];
            Assert.AreEqual(new[] { CharacterId.Caleane, CharacterId.Calea, CharacterId.Caleo }, gate.RelaySteps);
            // le titre du palier (bandeau du kit Forêt) et la frise, tous deux en haut au centre, ne s'affichent jamais ensemble
            bool announced = false, together = false;
            for (float t = 0f; t < 6f; t += Time.unscaledDeltaTime)                // l'annonce (3 s) et le retour de la frise
            {
                bool announcing = HUD.AnnounceArea.width > 0f;
                announced |= announcing;
                var group = PowerRelay.Instance ? PowerRelay.Instance.Card.GetComponent<CanvasGroup>() : null;
                together |= announcing && group && group.alpha > 0.5f;
                yield return null;
            }
            Assert.IsTrue(announced, "le titre du palier s'affiche au début de la porte de ronces");
            Assert.IsFalse(together, "la frise s'efface pendant le titre du palier (le bandeau la recouvrait dans Chrome)");
            yield return TestKit.WaitUntil(() => PowerRelay.Instance && PowerRelay.Instance.Showing(out _, out _), 20f);
            Assert.IsTrue(PowerRelay.Instance.Showing(out int count, out _), "la frise apparaît pendant la porte de ronces");
            Assert.AreEqual(3, count, "une pastille par pouvoir");
            gate.wheel.MarkFound();
            yield return TestKit.Wait(1.5f);
            PowerRelay.Instance.Showing(out _, out int done);
            Assert.GreaterOrEqual(done, 1, "la roue trouvée coche Caléane");
            Assert.LessOrEqual(Mathf.Abs(gate.RelayDone - done), 1, "la frise suit l'épreuve");
            // retour de la professeure : la frise dit à quoi elle sert et chaque pastille est nommée, sans rien qui se chevauche
            yield return TestKit.Wait(0.5f);
            var card = PowerRelay.Instance.Card;
            var texts = card.GetComponentsInChildren<TMPro.TMP_Text>().Where(t => t.gameObject.activeInHierarchy).Select(t => t.text).ToList();
            Assert.IsTrue(texts.Any(t => t.Contains("dans l'ordre")), "titre qui explique la frise : " + string.Join(" / ", texts));
            foreach (var word in new[] { "Caléane", "Révélation", "Caléa", "Vigilance", "Caléo", "Force" })
                Assert.Contains(word, texts, $"« {word} » écrit sous sa pastille");
            var pips = card.GetComponentsInChildren<RectTransform>().Where(r => r.name == "Pastille_Pouvoir" && r.gameObject.activeInHierarchy).OrderBy(r => r.position.x).ToList();
            var chevrons = card.GetComponentsInChildren<RectTransform>().Where(r => r.name.StartsWith("Chevron_") && r.gameObject.activeInHierarchy).OrderBy(r => r.position.x).ToList();
            var checks = card.GetComponentsInChildren<RectTransform>(true).Where(r => r.name == "Coche").ToList();
            Assert.AreEqual(3, pips.Count, "trois pastilles");
            Assert.AreEqual(2, chevrons.Count, "deux chevrons");
            Rect cardRect = ScreenRect(card);
            for (int i = 0; i < pips.Count; i++)
            {
                Assert.IsTrue(Inside(ScreenRect(pips[i]), cardRect), $"pastille {i + 1} dans la carte");
                if (i < chevrons.Count)
                {
                    var a = ScreenRect(pips[i]); var b = ScreenRect(pips[i + 1]); var c = ScreenRect(chevrons[i]);
                    Assert.IsFalse(a.Overlaps(c) || b.Overlaps(c), $"chevron {i + 1} entre deux pastilles, sans les toucher");
                    Assert.AreEqual((a.center.x + b.center.x) * 0.5f, c.center.x, 1.5f, $"chevron {i + 1} centré entre ses deux pastilles");
                }
            }
            foreach (var check in checks)
            {
                Assert.IsTrue(Inside(ScreenRect(check), cardRect), "coche dans la carte");
                foreach (var chevron in chevrons) Assert.IsFalse(ScreenRect(check).Overlaps(ScreenRect(chevron)), "coche à l'écart des chevrons");
            }
        }

        static Rect ScreenRect(RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        static bool Inside(Rect inner, Rect outer) => inner.xMin >= outer.xMin - 0.5f && inner.xMax <= outer.xMax + 0.5f && inner.yMin >= outer.yMin - 0.5f && inner.yMax <= outer.yMax + 0.5f;

        /// <summary>
        /// Les repères lumineux de la map 1 (anneaux de la langue, glyphes, runes, veines, yeux du gardien, cœur) brillent : toute
        /// couleur d'émission va avec le mot-clé _EMISSION et sans le drapeau « émission noire » qui le faisait retirer par URP.
        /// </summary>
        [UnityTest]
        public IEnumerator M1_Reperes_lumineux_ont_leur_emission()
        {
            yield return Load(Map1);
            // matériaux enregistrés : le drapeau « émission noire » suffit à faire retirer le mot-clé par URP ; matériaux créés en jeu :
            // seul le mot-clé compte (rien ne les revalide)
            var dull = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .SelectMany(r => r.sharedMaterials)
                .Concat(LevelDirector.Current.zones.OfType<RainbowFinale>().Select(f => f.coloredMaterial))
                .Where(m => m && m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 0f)
                .Where(m => !m.IsKeywordEnabled("_EMISSION") || (Saved(m) && (m.globalIlluminationFlags & MaterialGlobalIlluminationFlags.EmissiveIsBlack) != 0))
                .Select(m => m.name).Distinct().OrderBy(n => n).ToList();
            Debug.Log($"M1_EMISSION matériaux lumineux éteints : {dull.Count} {string.Join(", ", dull)}");
            Assert.IsEmpty(dull, "repères lumineux sans émission : " + string.Join(", ", dull));
        }

#if UNITY_EDITOR
        static bool Saved(Material m) => UnityEditor.AssetDatabase.Contains(m);
#else
        static bool Saved(Material m) => false;
#endif

        /// <summary>La musique de victoire est calculée par tranches pendant la partie : rien à calculer au moment de la victoire
        /// (calculée d'un bloc, elle figeait l'image à l'arrivée dans la finale du navigateur).</summary>
        [UnityTest]
        public IEnumerator M1_Musique_de_victoire_prete_bien_avant_la_finale()
        {
            yield return Load(Map1);
            yield return TestKit.WaitUntil(() => ProceduralAudio.VictoryMusicReady, 20f);
            Assert.IsTrue(ProceduralAudio.VictoryMusicReady, "musique de victoire préparée pendant le jeu");
            var clip = ProceduralAudio.VictoryMusic();
            Assert.Greater(clip.length, 10f, "musique complète (≈ 12 s)");
            Assert.AreSame(clip, ProceduralAudio.VictoryMusic(), "même musique réutilisée, pas recalculée");
        }

        /// <summary>Joue un palier de la map 1 avec quatre bots (temps accéléré) et note les pouvoirs utilisés pendant l'épreuve.</summary>
        static IEnumerator PlayTrial<T>(int index, float timeout, System.Action<T> before, System.Collections.Generic.List<string> used, System.Action tick = null) where T : PuzzleZone
        {
            yield return Load(Map1);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(index, true);
            var zone = (T)dir.zones[index];
            before?.Invoke(zone);
            System.Action<ChameleonCharacter, PowerType, int> log = (c, p, n) => { if (zone.IsStarted && !zone.IsComplete) used.Add($"{p}@{Time.time:0.0}"); };
            GameEvents.PowerHit += log;
            Time.timeScale = 3f;
            float start = Time.time;
            try
            {
                while (!zone.IsComplete && Time.time - start < timeout)
                {
                    tick?.Invoke();
                    yield return null;
                }
            }
            finally { GameEvents.PowerHit -= log; Time.timeScale = 1f; }
            Debug.Log($"M1_EPREUVE {zone.title} {(zone.IsComplete ? "réussie" : "ÉCHEC")} en {Time.time - start:0} s de jeu — chutes {dir.Falls} — pouvoirs : {string.Join(", ", used)}");
            Assert.IsTrue(zone.IsComplete, $"les bots réussissent « {zone.title} » : {string.Join(", ", used)}");
        }

        /// <summary>
        /// Porte de ronces : la roue est cachée et intouchable ; Caléane la révèle (veine de lumière depuis la porte), Caléa montre les
        /// pièges, Caléo tourne la roue, la porte s'ouvre. Le mur ne tire plus d'épines (décembre 2026) : aucune boule renvoyée.
        /// </summary>
        static IEnumerator BrambleGate()
        {
            var used = new System.Collections.Generic.List<string>();
            Chameleo.Level01.PorteDeRonces zone = null;
            yield return PlayTrial<Chameleo.Level01.PorteDeRonces>(1, 200f, z =>
            {
                zone = z;
                Assert.IsNotNull(z.wheel, "roue cachée posée");
                Assert.IsFalse(z.wheel.Found, "la roue est cachée au départ");
                Assert.IsFalse(z.wheel.IsForceAvailable, "la Force de Caléo ne peut rien sur une roue invisible");
                Assert.IsTrue(z.gateCollider && z.gateCollider.enabled, "la porte de ronces ferme le couloir");
                Assert.AreEqual(2, z.snares.Length, "deux pièges autour de la roue");
            }, used);
            Assert.IsTrue(zone.wheel.Found, "Caléane a trouvé la roue");
            Assert.GreaterOrEqual(zone.wheel.Pushes, 1, "Caléo a tourné la roue");
            Assert.IsTrue(zone.IsOpen && !zone.gateCollider.enabled, "la porte s'est ouverte");
            Assert.IsEmpty(zone.GetComponentsInChildren<StoneGuardian>(true), "le mur de ronces ne tire plus");
            Assert.AreEqual(0, zone.Failures, "Caléo n'a jamais été chassé de la roue");
            Assert.IsTrue(zone.TrapsKnown, "les pièges ont été repérés");
            Assert.GreaterOrEqual(ObjectiveTracker.RefineCount.TryGetValue("Niveau01_GrandeForet/2", out int refined) ? refined : 0, 2, "l'objectif suit les étapes de l'épreuve");
            Assert.IsFalse(TrialTeaser.History.Any(t => t && t.zone == zone), "map 1 : plus de présentation qui fige l'épreuve (retour de la professeure)");
            foreach (var p in new[] { "Revelation", "Anticipation", "Force" })
                Assert.IsTrue(used.Any(u => u.StartsWith(p)), $"pouvoir {p} utilisé pendant l'épreuve : {string.Join(", ", used)}");
        }

        /// <summary>
        /// Gué invisible : les pierres dorment (ni rendu ni collision) ; le prisme de Caléane les fait surgir, la Vigilance de Caléa
        /// montre les fragiles, l'équipe traverse en marchant vraiment sur les pierres.
        /// </summary>
        static IEnumerator InvisibleFord()
        {
            var used = new System.Collections.Generic.List<string>();
            Chameleo.Level01.GueInvisible zone = null;
            var stoodOn = new System.Collections.Generic.HashSet<string>();
            yield return PlayTrial<Chameleo.Level01.GueInvisible>(4, 200f, z =>
            {
                zone = z;
                Assert.AreEqual(9, z.stones.Length, "neuf pierres de gué");
                foreach (var s in z.stones)
                {
                    Assert.IsTrue(s.IsHidden, $"{s.name} cachée au départ");
                    Assert.IsFalse(s.solid.enabled, $"{s.name} : pas de collision tant qu'elle n'est pas révélée");
                }
                Assert.IsTrue(z.stones.Any(s => s.fragile) && z.stones.Any(s => !s.fragile), "pierres sûres et pierres fragiles");
            }, used, () =>
            {
                foreach (var s in zone.stones)
                    foreach (var c in ChameleonCharacter.All)
                        if (s.IsOn(c)) stoodOn.Add(c.DisplayName);
            });
            Assert.GreaterOrEqual(zone.RevealCount, 1, "Caléane a fait surgir le gué");
            Assert.IsTrue(zone.Scouted, "les pierres fragiles ont été repérées");
            Assert.AreEqual(4, stoodOn.Count, $"les quatre ont marché sur les pierres (vraies collisions) : {string.Join(", ", stoodOn)}");
            Assert.GreaterOrEqual(ObjectiveTracker.RefineCount.TryGetValue("Niveau01_GrandeForet/5", out int refined) ? refined : 0, 1, "l'objectif suit les étapes de l'épreuve");
            Assert.IsFalse(TrialTeaser.History.Any(t => t && t.zone == zone), "map 1 : plus de présentation qui fige l'épreuve (retour de la professeure)");
            foreach (var p in new[] { "Revelation", "Anticipation" })
                Assert.IsTrue(used.Any(u => u.StartsWith(p)), $"pouvoir {p} utilisé pendant l'épreuve : {string.Join(", ", used)}");
        }

        /// <summary>
        /// Réveil du gardien joué par les quatre bots : Caléa trouve le mécanisme, Caléane révèle les symboles, chacun recopie un symbole
        /// sur sa dalle, Caléo pousse le bloc, le géant se réveille, le dôme de Caléon arrête ses rochers, le géant s'écarte et tout
        /// le monde passe le pont. Les pouvoirs servent dans cet ordre-là.
        /// </summary>
        static IEnumerator GuardianBridge()
        {
            yield return Load(Map1);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(6, true);
            var zone = (Chameleo.Level01.Palier5Gardien)dir.zones[6];
            Assert.IsNotNull(zone.giant, "géant devant le pont");
            Assert.AreEqual(Chameleo.Level01.GuardianMechanism.Stage.Hidden, zone.mechanism.State, "mécanisme caché à l'arrivée");
            var used = new System.Collections.Generic.List<string>();
            System.Action<ChameleonCharacter, PowerType, int> log = (c, p, n) => { if (zone.IsStarted && !zone.IsComplete) used.Add($"{p}@{Time.time:0.0}"); };
            GameEvents.PowerHit += log;
            Time.timeScale = 3f;
            float start = Time.time;
            try { yield return TestKit.WaitUntil(() => zone.IsComplete, 240f); }
            finally { GameEvents.PowerHit -= log; Time.timeScale = 1f; }
            string order = string.Join(", ", used);
            var mech = zone.mechanism;
            Debug.Log($"M1_GARDIEN {(zone.IsComplete ? "réussi" : "ÉCHEC")} en {Time.time - start:0} s de jeu — étape {mech.State} — géant {zone.giant.State} — rochers arrêtés {zone.guardian.Blocked} — tours de dalles {mech.dials.Sum(d => d.Turns)} — chutes {dir.Falls} — pouvoirs : {order}");
            Assert.IsTrue(zone.IsComplete, "les bots réveillent le gardien et passent : " + order);
            Assert.AreEqual(Chameleo.Level01.GuardianMechanism.Stage.Seated, mech.State, "le bloc est dans l'encoche");
            Assert.IsTrue(zone.giant.PassageOpen, "le géant s'est écarté");
            Assert.GreaterOrEqual(zone.guardian.Blocked, Chameleo.Level01.Palier5Gardien.CalmAfter, "le dôme a arrêté ses rochers");
            Assert.AreEqual(4, mech.dials.SelectMany(d => d.TurnedBy).Distinct().Count(), "les quatre ont joué l'énigme des dalles");
            Assert.AreEqual(0, mech.Refusals, "les bots ne poussent pas un bloc scellé");
            Assert.GreaterOrEqual(ObjectiveTracker.RefineCount.TryGetValue("Niveau01_GrandeForet/7", out int refined) ? refined : 0, 4, "l'objectif suit chaque étape");
            Assert.IsFalse(TrialTeaser.History.Any(t => t && t.zone == zone), "map 1 : plus de présentation qui fige l'épreuve (retour de la professeure)");
            int First(string p) => used.FindIndex(u => u.StartsWith(p));
            foreach (var p in new[] { "Anticipation", "Revelation", "Force", "Bouclier" })
                Assert.GreaterOrEqual(First(p), 0, $"pouvoir {p} utilisé pendant l'épreuve : {order}");
            Assert.Less(First("Anticipation"), First("Revelation"), "Caléa avant Caléane : " + order);
            Assert.Less(First("Revelation"), First("Force"), "Caléane avant Caléo : " + order);
            Assert.Less(First("Force"), First("Bouclier"), "le dôme quand le gardien se réveille : " + order);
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
