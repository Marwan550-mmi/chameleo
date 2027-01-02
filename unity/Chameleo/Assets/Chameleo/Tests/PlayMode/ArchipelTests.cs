using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Chameleo.Archipel;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>« L'archipel des vents » (hors campagne) joué par quatre bots dans la vraie scène : chaque étape se termine, sans blocage.</summary>
    public class ArchipelTests
    {
        const string Scene = "Niveau04_Archipel";

        [SetUp] public void SetUp() => TestKit.Setup();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            QualitySettings.SetQualityLevel(1, true);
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
            QualitySettings.SetQualityLevel(0, true);                                // le rendu du navigateur, pas celui du PC
            yield return TestKit.TvScreen(1920, 1080);
            SceneManager.LoadScene(Scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            Assert.IsNotNull(LevelDirector.Current, "scène de l'archipel chargée");
        }

        static bool InImage(ChameleonCharacter c)
        {
            var v = Camera.main.WorldToViewportPoint(c.Center);
            return v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
        }

        static string Status => string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.State} {c.Feet:F1} « {c.Bot.Status} »"));

        /// <summary>Photo par la caméra du jeu, toutes les <paramref name="every"/> secondes (Logs/Archipel, hors dépôt).</summary>
        static void Photo(string name)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var previous = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = previous;
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = active;
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/Archipel"));
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".jpg"), tex.EncodeToJPG(88));
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
        }

        static IEnumerator Play(int index, float timeout, string photos = null, System.Action<PuzzleZone> each = null)
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(index, true);
            Time.timeScale = 2.5f;
            var zone = dir.zones[index];
            float start = Time.time, hidden = 0f, nextPhoto = 0f;
            int shots = 0, steps = -1;
            if (photos != null && System.IO.Directory.Exists("Logs/Archipel")) foreach (var old in System.IO.Directory.GetFiles("Logs/Archipel", photos + "_*.jpg")) System.IO.File.Delete(old);
            var falls = new List<string>();
            void Fell(ChameleonCharacter c) => falls.Add($"{c.DisplayName} depuis {c.FallSpot:F1} « {c.Bot.Status} » {c.LastFallReason} à {Time.time - start:0} s");
            GameEvents.CharacterFell += Fell;
            while (!zone.IsComplete && Time.time - start < timeout)
            {
                if (Time.time - start > 3f && ChameleonCharacter.All.Any(c => !c.IsRespawning && !InImage(c))) hidden += Time.deltaTime;
                if (zone.StepsDone != steps) { steps = zone.StepsDone; Debug.Log($"ARCHIPEL {index + 1} à {Time.time - start:0.0} s : avancée {steps} — {Status}"); }
                if (photos != null && Time.time - start > nextPhoto && shots < 14) { nextPhoto = Time.time - start + 4f; if (shots == 1 || shots == 4) TestKit.Photo($"../Archipel/{photos}_ecran{shots}"); Photo($"{photos}_{shots++:00}"); }
                each?.Invoke(zone);
                yield return null;
            }
            Time.timeScale = 1f;
            if (photos != null && zone.IsComplete && index < 6) { yield return TestKit.Wait(1.3f); Photo(photos + "_fete"); yield return TestKit.Wait(0.8f); Photo(photos + "_fete2"); }
            GameEvents.CharacterFell -= Fell;
            Debug.Log($"ARCHIPEL ÉTAPE {index + 1} ({zone.title}) : {(zone.IsComplete ? "réussie" : "ÉCHEC")} en {Time.time - start:0} s — chutes {falls.Count} [{string.Join(" ; ", falls)}] — hors image {hidden:0.0} s — {Status}");
            Assert.IsTrue(zone.IsComplete, $"étape {index + 1} « {zone.title} » non terminée par les bots : {Status}");
            Assert.Less(hidden, 3f, "les quatre restent à l'image");
        }

        [UnityTest] public IEnumerator Etape1_le_souffle_du_moulin([Values(1, 2, 3)] int essai) { yield return Play(0, 90f, essai == 1 ? "e1" : null); }
        [UnityTest] public IEnumerator Etape2_l_ile_penchee([Values(1, 2, 3)] int essai) { yield return Play(1, 150f, essai == 1 ? "e2" : null); }
        [UnityTest] public IEnumerator Etape3_le_contrepoids([Values(1, 2, 3)] int essai) { yield return Play(2, 200f, essai == 1 ? "e3" : null); }
        [UnityTest] public IEnumerator Etape4_les_moutons_de_nuage([Values(1, 2, 3)] int essai) { yield return Play(3, 260f, essai == 1 ? "e4" : null); }

        [UnityTest] public IEnumerator Etape5_les_phares_endormis([Values(1, 2, 3)] int essai) { yield return Play(4, 220f, essai == 1 ? "e5" : null); }
        [UnityTest] public IEnumerator Etape6_le_grand_vol([Values(1, 2)] int essai) { yield return Play(5, 150f, essai == 1 ? "e6" : null); }
        [UnityTest, Timeout(300000)] public IEnumerator Etape7_l_oeil_de_l_orage() { yield return Play(6, 200f, "e7"); }

        /// <summary>La finale filmée jusqu'à l'écran de victoire : voiles, fusion, orage qui s'ouvre, aurore.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Finale_en_images()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(6, true);
            float start = Time.time, next = 2f;
            int n = 0;
            Time.timeScale = 1.5f;
            while (!dir.LevelFinished && Time.time - start < 150f)
            {
                if (Time.time - start > next && n < 40) { next += 2f; Photo($"f_{n++:00}"); }
                yield return null;
            }
            Time.timeScale = 1f;
            yield return TestKit.Wait(5f);
            TestKit.Photo("../Archipel/f_victoire");
            yield return null;
            Photo("f_fin");
            Debug.Log($"ARCHIPEL FINALE : {(dir.LevelFinished ? "victoire" : "ÉCHEC")} en {Time.time - start:0} s, {n} photos");
            Assert.IsTrue(dir.LevelFinished, "écran de victoire");
        }

        /// <summary>L'arrivée : au gros plan, les quatre sont grands, entiers à l'image et jamais sous les portraits ; puis la caméra est rendue au jeu.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Arrivee_en_gros_plan()
        {
            yield return LoadLevel();
            var opening = Object.FindFirstObjectByType<OuvertureArchipel>();
            Assert.IsNotNull(opening, "plan d'ouverture présent");
            var wrong = new SortedSet<string>();
            int seen = 0;
            float smallest = 1f, start = Time.time, next = 0.6f;
            while (Time.time - start < 20f && (opening.Playing || Time.time - start < 1f))
            {
                yield return null;                                                     // pas de fin d'image en mode sans fenêtre
                float at = Time.time - start;
                if (at > next) { TestKit.Photo($"../Archipel/arr_{next:00.0}"); next += 1.4f; }
                if (!opening.Meeting) continue;
                seen++;
                var cam = Camera.main;
                foreach (var c in ChameleonCharacter.All)
                {
                    Vector3 feet = cam.WorldToViewportPoint(c.Feet), head = cam.WorldToViewportPoint(c.Feet + Vector3.up * 1.05f);
                    smallest = Mathf.Min(smallest, head.y - feet.y);
                    if (feet.z < 0f || feet.x < 0.03f || feet.x > 0.97f || feet.y < 0.02f || head.y > 0.98f) wrong.Add($"{c.DisplayName} hors de l'image");
                    if (HUD.TeamArea.Contains(new Vector2(feet.x, feet.y))) wrong.Add($"{c.DisplayName} sous les portraits");
                }
            }
            Debug.Log($"ARCHIPEL ARRIVEE : {Time.time - start:0.0} s, {seen} images de gros plan, caméléon le plus petit {smallest * 100f:0} % de la hauteur, portraits {HUD.TeamArea} ; {string.Join(", ", wrong)}");
            Assert.IsFalse(opening.Playing, "la caméra est rendue au jeu");
            Assert.Greater(seen, 20, "le gros plan a eu lieu");
            CollectionAssert.IsEmpty(wrong);
            Assert.Greater(smallest, 0.13f, "caméléons bien visibles au gros plan");
        }

        /// <summary>Vues larges de tout l'archipel, pour les planches (Logs/Archipel/large_*.jpg).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Grandes_vues()
        {
            yield return LoadLevel();
            LevelDirector.Current.autoTransition = false;
            yield return TestKit.Wait(10f);                                           // le plan d'ouverture est passé
            var cam = Camera.main;
            float fov = cam.fieldOfView, far = cam.farClipPlane;
            var views = new (string name, Vector3 eye, Vector3 look, float fov)[]
            {
                ("large_1", new Vector3(-46f, 46f, -46f), new Vector3(4f, 2f, 84f), 46f), ("large_2", new Vector3(62f, 40f, -14f), new Vector3(-6f, 2f, 92f), 50f),
                ("large_3", new Vector3(0f, 62f, -62f), new Vector3(0f, 0f, 96f), 42f), ("large_4", new Vector3(-30f, 15f, -30f), new Vector3(6f, 9f, 70f), 48f),
            };
            foreach (var v in views)
            {
                cam.transform.GetPositionAndRotation(out var p, out var r);
                cam.transform.position = v.eye;
                cam.transform.LookAt(v.look);
                cam.fieldOfView = v.fov;
                cam.farClipPlane = 900f;
                Photo(v.name);
                cam.transform.SetPositionAndRotation(p, r);
                cam.fieldOfView = fov;
                cam.farClipPlane = far;
                yield return null;
            }
        }

        /// <summary>La map entière, du départ à l'écran de victoire, jouée par les quatre bots.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Partie_entiere_du_moulin_a_l_aurore()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            Time.timeScale = 4f;
            float start = Time.time;
            int at = -1;
            var falls = new List<string>();
            void Fell(ChameleonCharacter c) => falls.Add($"{c.DisplayName} étape {dir.CurrentIndex + 1} {c.FallSpot:F1} « {c.Bot.Status} » {c.LastFallReason}");
            GameEvents.CharacterFell += Fell;
            while (!dir.LevelFinished && Time.time - start < 900f)
            {
                if (dir.CurrentIndex != at) { at = dir.CurrentIndex; Debug.Log($"ARCHIPEL PARTIE étape {at + 1} à {Time.time - start:0} s"); }
                yield return null;
            }
            Time.timeScale = 1f;
            GameEvents.CharacterFell -= Fell;
            Debug.Log($"ARCHIPEL PARTIE ENTIÈRE : {(dir.LevelFinished ? "finie" : "ÉCHEC")} en {Time.time - start:0} s, chutes {falls.Count} [{string.Join(" ; ", falls)}]");
            Assert.IsTrue(dir.LevelFinished, $"partie arrêtée à l'étape {dir.CurrentIndex + 1} : {Status}");
        }

        /// <summary>Images par seconde, triangles et mémoire jetée, étape par étape, en qualité « Mobile » (celle du site) à 1920 × 1080.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Fluidite()
        {
            LogAssert.ignoreFailingMessages = true;
            QualitySettings.SetQualityLevel(0, true);
            yield return TestKit.TvScreen(1920, 1080);
            SceneManager.LoadScene(Scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            using var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            using var tri = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
            using var bat = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count");
            float worst = 0f;
            for (int i = 0; i < dir.zones.Length; i++)
            {
                if (dir.CurrentIndex != i || i == 0) dir.JumpToZone(i, true);
                yield return TestKit.Wait(i == 5 ? 5f : 1.5f);
                var ms = new List<float>();
                float start = Time.time, mem = 0f, t = 0f, b = 0f;
                while (Time.time - start < 7f)
                {
                    yield return null;
                    ms.Add(Time.unscaledDeltaTime * 1000f);
                    mem += gc.LastValue;
                    t += tri.LastValue;
                    b += bat.LastValue;
                }
                ms.Sort();
                worst = Mathf.Max(worst, ms[ms.Count / 2]);
                Debug.Log($"ARCHIPEL FLUIDITÉ étape {i + 1} : médiane {ms[ms.Count / 2]:0.0} ms, 99 % {ms[(int)(ms.Count * 0.99f)]:0.0} ms, mémoire {mem / ms.Count / 1024f:0.0} Ko/image, triangles {t / ms.Count / 1000f:0} k, lots {b / ms.Count:0}");
            }
            Assert.Less(worst, 16.7f, "60 images par seconde à chaque étape");
        }

        /// <summary>À chaque étape, l'un tombe au pire moment : il reprend sur l'île en cours et l'étape se termine quand même.</summary>
        [UnityTest]
        public IEnumerator Une_chute_ne_bloque_jamais([Values(0, 1, 2, 3, 4, 5, 6)] int etape)
        {
            float next = Time.time + (etape >= 5 ? 1f : 9f);                                // étape 6 : une première chute avant l'envol, les suivantes en plein vol
            int who = 0;
            yield return Play(etape, 320f, null, z =>
            {
                if (Time.time < next || who >= 5) return;
                var c = ChameleonCharacter.All[who % 4];
                if (c.IsRespawning) return;
                if (etape == 6 && (c.State == CharacterState.Scripted || FusionCinematic.Playing || LevelDirector.Current.LevelFinished)) { who = 5; return; }   // le film de la fusion guide les quatre : aucune chute n'y est possible
                next = Time.time + (etape == 6 ? 1.6f : 9f);                          // étape 7 : chacun tombe avant ou pendant qu'il tire sa corde
                who++;
                c.FallAndRespawn("chute d'essai");
            });
        }
    }
}
