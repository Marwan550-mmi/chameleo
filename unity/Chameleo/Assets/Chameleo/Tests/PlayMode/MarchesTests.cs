using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Petites marches qui arrêtent un personnage sur le chemin (24/12) : à la jonction de deux terrains, l'herbe fait des ressauts de 40 cm qui
    /// ne se voient pas. Un joueur butait dessus sans comprendre, un bot y restait 12 s. Au-delà, c'est un vrai rebord, qu'on saute.
    /// Un marcheur aux dimensions des personnages essaie toute la surface praticable, dans huit directions.
    /// </summary>
    public class MarchesTests
    {
        const float MinRise = 0.12f, MaxRise = 0.4f, Ahead = 0.8f, Grid = 0.3f;
        const int Tolerated = 66;                                        // relevé du 24/12 : 2, 64, 4 et 13 sur les maps 1 à 4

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
        }

        [UnityTest]
        public IEnumerator Presque_aucune_petite_marche_n_arrete_un_joueur(
            [Values("Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere", "Niveau04_Canopee")] string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            yield return TestKit.Wait(0.5f);
            foreach (var c in ChameleonCharacter.All.ToArray()) c.gameObject.SetActive(false);       // ils ne gênent pas le marcheur
            var go = new GameObject("Marcheur") { layer = Layers.Character };
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1f; cc.radius = 0.32f; cc.center = new Vector3(0f, 0.5f, 0f);                // mêmes dimensions que ChameleonCharacter.Setup
            cc.stepOffset = ChameleonCharacter.StepHeight; cc.slopeLimit = 45f; cc.skinWidth = 0.03f; cc.minMoveDistance = 0f;
            yield return null;

            var found = new Dictionary<Vector3Int, string>();
            int walked = 0;
            var mesh = NavMesh.CalculateTriangulation();
            var seen = new HashSet<Vector2Int>();
            for (int t = 0; t + 2 < mesh.indices.Length; t += 3)
            {
                Vector3 a = mesh.vertices[mesh.indices[t]], b = mesh.vertices[mesh.indices[t + 1]], c = mesh.vertices[mesh.indices[t + 2]];
                int x0 = Mathf.CeilToInt(Mathf.Min(a.x, b.x, c.x) / Grid), x1 = Mathf.FloorToInt(Mathf.Max(a.x, b.x, c.x) / Grid);
                int z0 = Mathf.CeilToInt(Mathf.Min(a.z, b.z, c.z) / Grid), z1 = Mathf.FloorToInt(Mathf.Max(a.z, b.z, c.z) / Grid);
                for (int x = x0; x <= x1; x++)
                    for (int z = z0; z <= z1; z++)
                    {
                        var p = new Vector3(x * Grid, 0f, z * Grid);
                        if (!Inside(p, a, b, c, out p.y) || !seen.Add(new Vector2Int(x, z)) || !Ground(p, out var from) || Mathf.Abs(from.y - p.y) > 0.4f) continue;
                        walked++;
                        for (int k = 0; k < 8; k++)
                        {
                            Vector3 dir = Quaternion.Euler(0f, 45f * k, 0f) * Vector3.forward;
                            if (!Ground(from + dir * Ahead, out var to)) continue;
                            float rise = to.y - from.y;
                            if (rise < MinRise || rise > MaxRise || !Clear(from, to) || Walk(cc, from, dir) >= Ahead * 0.9f) continue;
                            found[Vector3Int.RoundToInt(from)] = $"de {from:F1} vers {to:F1} (+{rise:0.00} m)";
                        }
                    }
            }
            foreach (var f in found.Values) Debug.Log($"MARCHE {scene} {f}");
            Debug.Log($"MARCHE {scene} : {walked} points essayés, {found.Count} endroits qui arrêtent");
            Assert.Greater(walked, 200, "le chemin a bien été parcouru");
            // il en reste quelques-unes à l'écart du chemin (angles de rochers) : ce plafond empêche d'en ajouter
            Assert.LessOrEqual(found.Count, Tolerated, $"{found.Count} petites marches arrêtent un joueur : " + string.Join(" ; ", found.Values.Take(12)));
        }

        /// <summary>Point dans le triangle (vu de dessus), avec sa hauteur.</summary>
        static bool Inside(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out float y)
        {
            y = 0f;
            float area = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(area) < 1e-5f) return false;
            float u = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / area, v = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / area;
            y = u * a.y + v * b.y + (1f - u - v) * c.y;
            return u >= 0f && v >= 0f && u + v <= 1f;
        }

        static bool Ground(Vector3 p, out Vector3 at)
        {
            at = p;
            if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 2.6f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            at = hit.point;
            foreach (var w in Registry<WaterVolume>.All) if (w && w.Contains(hit.point) && hit.point.y < w.surfaceY) return false;
            return hit.normal.y > 0.75f && !hit.collider.GetComponentInParent<UnsafeGround>();
        }

        /// <summary>Un vrai mur, un rocher ou une rambarde n'est pas une marche : à hauteur de poitrine, la voie doit être libre.</summary>
        static bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 lift = Vector3.up * 1.05f, d = Vector3.ProjectOnPlane(to - from, Vector3.up);
            return !Physics.CheckSphere(from + Vector3.up * 0.65f, 0.3f, Layers.SolidMask, QueryTriggerInteraction.Ignore)
                && !Physics.CheckSphere(to + Vector3.up * 0.65f, 0.3f, Layers.SolidMask, QueryTriggerInteraction.Ignore)
                && !Physics.SphereCast(from + lift, 0.2f, d.normalized, out _, d.magnitude, Layers.SolidMask, QueryTriggerInteraction.Ignore);
        }

        static float Walk(CharacterController cc, Vector3 from, Vector3 dir)
        {
            cc.enabled = false;
            cc.transform.position = from + Vector3.up * 0.03f;
            cc.enabled = true;
            for (int i = 0; i < 25; i++)         // 4 m/s à 60 images/s, collé au sol comme CharacterMotor.Tick
                cc.Move(dir * 0.0667f + Vector3.down * 0.0867f);
            return Vector3.Dot(cc.transform.position - from, dir);
        }
    }
}
