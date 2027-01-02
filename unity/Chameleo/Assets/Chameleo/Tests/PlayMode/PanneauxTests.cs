using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Panneaux de sentier lisibles depuis le canapé (maps 1 à 3), map 4 inchangée, titre de palier qui ne cache pas l'épreuve.</summary>
    public class PanneauxTests
    {
        const float BodyText = 30f;                                         // cahier des charges : consigne, px à 1080p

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
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        static IEnumerator Load(string scene)
        {
            yield return TestKit.TvScreen(1920, 1080);
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && HUD.Current, 30f);
            LevelDirector.Current.autoTransition = false;
        }

        /// <summary>Emprise à l'écran (px) d'un modèle.</summary>
        static Rect Area(Camera cam, Transform root)
        {
            Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                if (!f.sharedMesh || f.GetComponent<TMP_Text>()) continue;
                var b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector2 p = cam.WorldToScreenPoint(f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 1 & 2) - 1))));
                    lo = Vector2.Min(lo, p);
                    hi = Vector2.Max(hi, p);
                }
            }
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }

        /// <summary>Une phrase d'ambiance ne se pose pas devant un panneau (vu le 01/01/2027, map 3, palier 3).</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator Map3_un_bavardage_ne_couvre_pas_le_panneau()
        {
            yield return Load("Niveau03_GrottesLumiere");
            var dir = LevelDirector.Current;
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;
            dir.JumpToZone(2, true);
            yield return TestKit.Wait(4f);
            var sign = dir.zones[2].GetComponentInChildren<TrailSign>();
            var near = ChameleonCharacter.Find(CharacterId.Caleo);
            var far = ChameleonCharacter.Find(CharacterId.Caleane);
            near.Teleport(sign.transform.position + Vector3.right * 1.2f + Vector3.back * 1.2f + Vector3.up * 0.1f, Quaternion.identity);
            far.Teleport(sign.transform.position + Vector3.right * 7f + Vector3.up * 0.1f, Quaternion.identity);
            yield return TestKit.Wait(0.5f);
            Assert.IsTrue(TrailSign.BubbleWouldHide(near), "à côté du panneau : sa bulle le couvrirait");
            Assert.IsFalse(TrailSign.BubbleWouldHide(far), "plus loin : il peut parler");
            Assert.IsFalse(DialogueDirector.Request(near, DialogueMoment.Encourage), "il se tait");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Panneaux_lisibles_et_entiers_en_1080p(
            [Values("Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere")] string scene)
        {
            yield return Load(scene);
            Assert.AreEqual(1080, Screen.height, "vraie image 1920×1080");
            var dir = LevelDirector.Current;
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;
            var bad = new List<string>();
            int seen = 0;
            for (int z = 0; z < dir.zones.Length; z++)
            {
                var sign = dir.zones[z].GetComponentInChildren<TrailSign>();
                if (!sign) continue;
                seen++;
                dir.JumpToZone(z, true);
                yield return TestKit.Wait(0.3f);
                GroupCamera.Main.Snap();
                yield return TestKit.Wait(3f);
                var cam = Camera.main;
                var text = sign.GetComponentsInChildren<TextMeshPro>().Single(t => t.name == "Texte");
                float em = text.fontSize * 0.1f * text.transform.lossyScale.y;
                Vector3 up = text.transform.up * em * 0.5f;
                float px = Vector2.Distance(cam.WorldToScreenPoint(text.transform.position + up), cam.WorldToScreenPoint(text.transform.position - up));
                var area = Area(cam, sign.transform.Find("Planchette"));
                bool whole = area.xMin >= 0f && area.yMin >= 0f && area.xMax <= Screen.width && area.yMax <= Screen.height;
                var over = ChameleonCharacter.All.Where(c => area.Contains((Vector2)cam.WorldToScreenPoint(c.Center))).Select(c => c.Id.ToString())
                    .Concat(TongueAnchor.All.Where(a => a && a.active && cam.WorldToScreenPoint(a.AttachPoint).z > 0f && area.Contains((Vector2)cam.WorldToScreenPoint(a.AttachPoint))).Select(a => a.name)).ToList();
                var hud = HUD.TeamArea;
                bool underTeam = area.Overlaps(Rect.MinMaxRect(hud.xMin * Screen.width, hud.yMin * Screen.height, hud.xMax * Screen.width, hud.yMax * Screen.height));
                string line = $"palier {z + 1} « {sign.text} » taille {sign.size:0.0} : texte {px:0} px, planchette {area.width:0}×{area.height:0} en ({area.xMin:0} ; {area.yMin:0}), entière {whole}, sous les portraits {underTeam}, cache {(over.Count == 0 ? "rien" : string.Join(", ", over))}";
                Debug.Log($"PANNEAU {scene} {line}");
                TestKit.Photo($"{scene.Substring(0, 8)}_palier{z + 1}_panneau_{(sign.size > 1f ? "apres" : "avant")}");
                if (px < BodyText || !whole || underTeam || over.Count > 0) bad.Add(line);
            }
            Assert.Greater(seen, 0, "des panneaux sont posés");
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>
        /// Un panneau sert pendant son palier : dégagé la plus grande partie du temps, jamais devant un caméléon, pas lu au palier d'avant. Vu sur
        /// des photos de parties : celui de la langue (map 2) sortait de l'image dès les premiers pas (7 % du temps), celui de la map 1 se lisait
        /// derrière la porte de ronces, où la langue ne sert pas, et « Camoufle-toi » cachait Caléa.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator Panneau_utile_pendant_son_palier([ValueSource(nameof(Moments))] (string scene, int zone, float share) at)
        {
            yield return Load(at.scene);
            var dir = LevelDirector.Current;
            dir.JumpToZone(at.zone - 1, true);
            yield return null;
            GroupCamera.Main.Snap();
            var board = dir.zones[at.zone].GetComponentInChildren<TrailSign>().transform.Find("Planchette");
            int whole = 0, all = 0, early = 0, before = 0, covered = 0, away = 0, shut = 0;
            bool shot = false;
            float start = Time.time, next = 0f, arrived = 0f;
            bool wasShut = false;                                            // chaque image : combien de replis, et combien de clignotements (redéplié moins d'une demi-seconde)
            int folds = 0, blinks = 0;
            float opened = -10f;
            float fullSize = board.GetComponentInParent<TrailSign>().size;
            while (dir.CurrentIndex <= at.zone && Time.time - start < 90f)
            {
                yield return null;
                bool isShut = board.localScale.x < 0.5f * fullSize;
                if (isShut && !wasShut) { folds++; if (Time.time - opened < 0.5f) blinks++; }
                if (!isShut && wasShut) opened = Time.time;
                wasShut = isShut;
                if (Time.time < next) continue;
                next = Time.time + 0.25f;
                var area = Area(Camera.main, board);
                var hud = HUD.TeamArea;
                bool underTeam = area.Overlaps(Rect.MinMaxRect(hud.xMin * Screen.width, hud.yMin * Screen.height, hud.xMax * Screen.width, hud.yMax * Screen.height));
                bool folded = board.localScale.x < 0.9f * board.GetComponentInParent<TrailSign>().size;      // replié : pas lisible, ne compte pas comme dégagé
                bool clear = !folded && area.xMin >= 0f && area.yMin >= 0f && area.xMax <= Screen.width && area.yMax <= 0.87f * Screen.height && !underTeam;   // ni coupé, ni sous l'interface
                foreach (var c in ChameleonCharacter.All) if (area.Contains((Vector2)Camera.main.WorldToScreenPoint(c.Center))) { covered++; break; }
                if (dir.CurrentIndex < at.zone) { before++; if (clear) early++; continue; }
                if (arrived == 0f) arrived = Time.time;
                all++;
                if (clear) whole++;
                else if (folded) shut++;
                else away++;
                if (!shot && Time.time - arrived > 5f) { shot = true; TestKit.Photo($"{at.scene.Substring(0, 8)}_palier{at.zone + 1}_panneau_en_jeu"); }
            }
            Debug.Log($"PANNEAU {at.scene} palier {at.zone + 1} : dégagé {100 * whole / Mathf.Max(1, all)} % du temps, lu {100 * early / Mathf.Max(1, before)} % du palier d'avant, devant un caméléon {covered} fois sur {all + before} ; pendant le palier, replié {100 * shut / Mathf.Max(1, all)} %, hors de l'image ou sous l'interface {100 * away / Mathf.Max(1, all)} %");
            Debug.Log($"PANNEAU {at.scene} palier {at.zone + 1} : {folds} replis, {blinks} clignotements, palier {Time.time - arrived:0.0} s");
            Assert.Greater(dir.CurrentIndex, at.zone, "le palier se termine");
            Assert.Greater(whole / (float)all, at.share, "panneau dégagé assez longtemps pendant le palier");
            Assert.Less(covered / (float)(all + before), 0.03f, "il ne cache personne");
            Assert.Less(early / (float)before, 0.3f, "on ne le lit pas au palier d'avant");
        }
        // map 2 : l'équipe passe d'une rive à l'autre ; la meilleure place du côté du départ est dégagée 48 % du temps (56 % au mieux, sur l'autre rive)
        static readonly (string, int, float)[] Moments = { ("Niveau01_GrandeForet", 2, 0.6f), ("Niveau01_GrandeForet", 3, 0.6f), ("Niveau02_ChutesEmeraude", 2, 0.4f) };

        /// <summary>La map 4 (Marwan) garde ses valeurs : aucun panneau agrandi, aucun titre déplacé, et un panneau par défaut a les cotes d'origine.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Map4_garde_ses_panneaux_et_ses_titres()
        {
            yield return Load("Niveau04_Canopee");
            foreach (var s in Object.FindObjectsByType<TrailSign>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Assert.AreEqual(1f, s.size, s.name);
            foreach (var z in LevelDirector.Current.zones) Assert.IsFalse(z.titleAside, z.name);
            var at = ChameleonCharacter.All[0].Feet;
            var sign = new GameObject("Panneau_par_defaut").AddComponent<TrailSign>();
            sign.transform.position = at;
            sign.text = "Active le mécanisme";
            yield return null;
            yield return null;
            var board = sign.transform.Find("Planchette");
            Assert.AreEqual(Vector3.one, board.lossyScale);
            Assert.AreEqual(1.15f + 0.62f * 0.35f, board.localPosition.y, 1e-4f, "hauteur d'origine");
            Assert.AreEqual(1.6f, board.Find("Cadre").lossyScale.x, 1e-4f, "largeur d'origine");
            Assert.AreEqual(0.72f, board.Find("Cadre").lossyScale.y, 1e-4f, "hauteur de planche d'origine");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Map3_le_titre_des_deux_piliers_ne_cache_ni_accroche_ni_cameleon()
        {
            yield return Load("Niveau03_GrottesLumiere");
            LevelDirector.Current.JumpToZone(2, true);
            yield return null;
            GroupCamera.Main.Snap();
            yield return TestKit.WaitUntil(() => GameObject.Find("Annonce"), 5f);
            var box = (RectTransform)GameObject.Find("Annonce").transform;
            var corners = new Vector3[4];
            var hidden = new Dictionary<string, float>();
            float shown = 0f;
            bool shot = false;
            while (box.gameObject.activeInHierarchy && shown < 8f)
            {
                yield return null;
                shown += Time.unscaledDeltaTime;
                box.GetWorldCorners(corners);
                var area = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                Assert.GreaterOrEqual(area.xMin, 0f, "titre entier à l'écran");
                Assert.LessOrEqual(area.xMax, Screen.width);
                var cam = Camera.main;
                foreach (var (name, at) in ChameleonCharacter.All.Select(c => (c.Id.ToString(), c.Center))
                    .Concat(TongueAnchor.All.Where(a => a && a.active && a.Nearest(out _, out _) < 14f).Select(a => ("accroche " + a.name, a.AttachPoint))))
                {
                    var p = cam.WorldToScreenPoint(at);
                    if (p.z > 0f && area.Contains((Vector2)p)) hidden[name] = hidden.TryGetValue(name, out float t) ? t + Time.unscaledDeltaTime : Time.unscaledDeltaTime;
                }
                if (!shot && shown > 1.6f) { shot = true; TestKit.Photo("map3_palier3_titre_" + (LevelDirector.Current.CurrentZone.titleAside ? "apres" : "avant")); }
            }
            Debug.Log($"TITRE affiché {shown:0.0} s ; caché : {string.Join(", ", hidden.Select(kv => $"{kv.Key} {kv.Value:0.0} s"))}");
            Assert.Greater(shown, 1.9f, "le temps de lecture n'est pas raccourci");
            Assert.IsEmpty(hidden.Where(kv => kv.Value > 0.2f).Select(kv => kv.Key), "rien d'utile derrière le titre");
        }
    }
}
