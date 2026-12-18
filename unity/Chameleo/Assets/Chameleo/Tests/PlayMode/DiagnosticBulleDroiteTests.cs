using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Chameleo.Tests
{
    /// <summary>Diagnostic : relève les grands éléments d'interface affichés sur la droite de la télé pendant la map 1 jouée par les bots.</summary>
    public class DiagnosticBulleDroiteTests
    {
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
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator Diagnostic_grands_elements_a_droite_map1()
        {
            TestKit.Setup();
            yield return TestKit.TvScreen();
            SceneManager.LoadScene("Niveau01_GrandeForet");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            Time.timeScale = 3f;
            var seen = new HashSet<string>();
            var corners = new Vector3[4];
            float end = Time.realtimeSinceStartup + 200f;
            while (Time.realtimeSinceStartup < end && LevelDirector.Current && !LevelDirector.Current.LevelFinished)
            {
                float w = Screen.width, h = Screen.height;
                foreach (var g in Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None))
                {
                    if (!g.isActiveAndEnabled || !g.canvas || g.canvas.renderMode == RenderMode.WorldSpace) continue;
                    if (g.color.a * g.canvasRenderer.GetInheritedAlpha() < 0.05f) continue;
                    g.rectTransform.GetWorldCorners(corners);
                    var cam = g.canvas.renderMode == RenderMode.ScreenSpaceCamera ? g.canvas.worldCamera : null;
                    Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]), b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                    var r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                    if (r.center.x < w * 0.6f || r.width * r.height < w * h * 0.03f || r.width > w * 0.9f) continue;
                    string path = Path(g.transform);
                    if (!seen.Add(path)) continue;
                    var text = g.GetComponentInChildren<TMP_Text>() ?? (g.transform.parent ? g.transform.parent.GetComponentInChildren<TMP_Text>() : null);
                    float bx = ChameleonCharacter.All.Count > 0 ? ChameleonCharacter.All[0].transform.position.z : 0f;
                    Debug.Log($"GRANDE_DROITE t={Time.time:0} bx={bx:0} {path} rect=({r.x:0},{r.y:0},{r.width:0}x{r.height:0}) texte=«{(text ? text.text : "")}»");
                }
                foreach (var t in Object.FindObjectsByType<TextMeshPro>(FindObjectsSortMode.None))
                {
                    var cam = Camera.main;
                    if (!cam || !t.isActiveAndEnabled || t.alpha < 0.05f || string.IsNullOrEmpty(t.text)) continue;
                    var bounds = t.GetComponent<Renderer>().bounds;
                    Vector3 lo = cam.WorldToScreenPoint(bounds.min), hi = cam.WorldToScreenPoint(bounds.max);
                    if (lo.z < 0f || hi.z < 0f) continue;
                    float sh = Mathf.Abs(hi.y - lo.y), sx = (lo.x + hi.x) * 0.5f;
                    if (sx < w * 0.6f || sh < h * 0.12f) continue;
                    string path = Path(t.transform);
                    if (seen.Add(path)) Debug.Log($"GRANDE_DROITE_3D t={Time.time:0} {path} hauteur={sh:0}px texte=«{t.text}»");
                }
                yield return new WaitForSecondsRealtime(0.2f);
            }
            Debug.Log($"GRANDE_DROITE fin t={Time.time:0} relevés={seen.Count}");
            Assert.Pass();
        }

        static string Path(Transform t)
        {
            string p = t.name;
            for (var x = t.parent; x; x = x.parent) p = x.name + "/" + p;
            return p;
        }
    }
}
