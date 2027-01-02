using System.Collections.Generic;
using System.Linq;
using Chameleo.Level03;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Map 3, mise en scène (nuit du 01 au 02/01/2027) : un point fort par salle (grande formation de cristal ou rai de lumière, toujours hors
    /// du passage et sans collision) et la lumière des cristaux, des cascades et de la lave posée sur les parois, jusque-là presque noires.
    /// Palier 4 : rien n'éclaire le sentier, son énigme reste entière. Relancer remplace le résultat précédent.
    /// </summary>
    public static class MiseEnSceneBuilder
    {
        const string RootName = "Mise_En_Scene", Art = "Assets/Chameleo/Art/Niveau03_Lumiere", MeshPath = Art + "/Genere/Mise_En_Scene.asset";
        /// <summary>Le sentier obscur du palier 4 : jamais éclairé, seule Caléa le révèle.</summary>
        const string HiddenPath = "Z2_Sentier_Obscur";
        const float Edge = 2f, MaxPower = 1f, Faint = 0.02f;

        struct Lamp { public Vector3 at; public Color color; public float radius, power; }

        /// <summary>
        /// Formation : pied, direction, hauteur du plus grand cristal, salle (couleur), nombre de cristaux ; `to` : paroi cherchée depuis le
        /// pied (la formation y est accrochée, avec son socle de roche), zéro = posée là où elle est.
        /// </summary>
        static readonly (Vector3 foot, Vector3 to, Vector3 up, float height, int zone, int count)[] Formations =
        {
            // palier 3 : le gouffre turquoise
            (new Vector3(0f, -15f, 62.5f), Vector3.zero, new Vector3(0f, 1f, -0.1f), 9.5f, 3, 9),
            (new Vector3(-7.6f, -8f, 62f), Vector3.forward, new Vector3(-0.15f, 1f, 0f), 6.6f, 3, 8),
            (new Vector3(7.8f, -8.5f, 62f), Vector3.forward, new Vector3(0.15f, 1f, 0f), 7f, 3, 8),
            // palier 4 : accrochées à la falaise d'en face, de part et d'autre du sentier
            (new Vector3(-9.3f, -6.5f, 100f), Vector3.forward, new Vector3(-0.1f, 1f, 0f), 7f, 4, 9),
            (new Vector3(8.2f, -6.5f, 100f), Vector3.forward, new Vector3(0.14f, 1f, 0f), 6.5f, 4, 8),
            // palier 6 : sur les bords du fleuve, hors du cadre des portraits
            (new Vector3(-16f, -8.2f, 162f), Vector3.zero, new Vector3(-0.1f, 1f, -0.05f), 9.5f, 6, 9),
            (new Vector3(16.5f, -8.2f, 162.5f), Vector3.zero, new Vector3(0.12f, 1f, -0.05f), 8.5f, 6, 8),
            (new Vector3(-27f, -8.5f, 158f), Vector3.zero, new Vector3(0.1f, 1f, 0f), 9f, 6, 7),
            (new Vector3(26f, -8.5f, 156f), Vector3.zero, new Vector3(-0.1f, 1f, 0f), 8f, 6, 7),
            // finale : le grand cristal derrière l'arène
            (new Vector3(0f, -12f, 211f), Vector3.zero, new Vector3(0f, 1f, 0.03f), 27f, 7, 11),
            (new Vector3(-12f, -14f, 208f), Vector3.zero, new Vector3(-0.18f, 1f, 0f), 21f, 7, 7),
            (new Vector3(13f, -14f, 209f), Vector3.zero, new Vector3(0.2f, 1f, 0f), 19f, 7, 7),
            (new Vector3(-11f, -5f, 182.5f), Vector3.zero, new Vector3(-0.12f, 1f, -0.1f), 13f, 7, 7),
            (new Vector3(11f, -5f, 182.5f), Vector3.zero, new Vector3(0.12f, 1f, -0.1f), 12f, 7, 7),
        };

        /// <summary>Éclat par salle : là où les cristaux bordent le passage, ils restent plus sombres que la zone de jeu.</summary>
        static readonly float[] Shine = { 1f, 1f, 0.85f, 0.72f, 1f, 0.52f, 0.9f };

        /// <summary>Rai : haut, bas, rayon en haut, rayon en bas, couleur, force.</summary>
        static readonly (Vector3 top, Vector3 foot, float a, float b, Color color, float power)[] Shafts =
        {
            (new Vector3(-13f, 20f, 72f), new Vector3(-7.5f, -8f, 65.5f), 1f, 2.6f, new Color(0.35f, 0.95f, 0.9f), 0.45f),
            (new Vector3(-3f, 24f, 117f), new Vector3(0f, 3.9f, 114f), 1.4f, 3.6f, new Color(0.55f, 1f, 0.6f), 0.22f),
            (new Vector3(-4f, 34f, 195f), new Vector3(0f, 3.9f, 191f), 2f, 5.5f, new Color(0.8f, 0.82f, 1f), 0.35f),
            (new Vector3(4f, 26f, 188f), new Vector3(0f, 3.9f, 181f), 1.1f, 2.8f, new Color(0.72f, 0.7f, 1f), 0.45f),
        };

        static readonly (Color tip, Color heart, Color foot)[] Tints =
        {
            (Hex("#9FD4FF"), Hex("#3F8FE0"), Hex("#0A1A3C")), (Hex("#FF9FD6"), Hex("#C04F9E"), Hex("#2A0E30")), (Hex("#7DF0E2"), Hex("#16A7A6"), Hex("#041E2E")),
            (Hex("#8FA2FF"), Hex("#4A5CE0"), Hex("#080C34")), (Hex("#A6F08E"), Hex("#4FB865"), Hex("#0A2417")), (Hex("#FF9470"), Hex("#E0432F"), Hex("#2C0A10")),
            (Hex("#9C80FF"), Hex("#6A55EE"), Hex("#12103A")),
        };

        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        static System.Random rng;
        static float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

        [MenuItem("Chaméléo/3 g. Map 3 : mise en scène (parois, grands cristaux, rais)")]
        public static void Poser()
        {
            rng = new System.Random(201);
            var scene = EditorSceneManager.OpenScene(Niveau03LumiereBuilder.ScenePath, OpenSceneMode.Single);
            foreach (var old in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name.StartsWith(OcclusionFader.WallLight)).ToArray())
                Object.DestroyImmediate(old.gameObject);
            var gone = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
            if (gone) Object.DestroyImmediate(gone);
            AssetDatabase.DeleteAsset(MeshPath);
            var box = new Mesh { name = "Mise_En_Scene" };
            AssetDatabase.CreateAsset(box, MeshPath);
            var root = new GameObject(RootName).transform;
            var lamps = new List<Lamp>();
            Physics.SyncTransforms();
            foreach (var f in Formations) Grow(f.foot, f.to, f.up.normalized, f.height, f.zone, f.count, root, lamps);
            BackWall(root, lamps);
            Lantern(root, lamps);
            ClearView();
            foreach (var s in Shafts) Beam($"Rai_{root.childCount}", s.top, s.foot, s.a, s.b, s.color * s.power, root, MeshPath, RayMaterial());
            Around(lamps);
            Walls(lamps);
            var nest = Nest(root);
            Greenery(root, nest);
            var bells = Bells(root, nest);
            Halt(root);
            Lanterns(root, nest, bells);
            Rims(root);
            Columns();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ formations

        /// <summary>Facettes franches d'un objet en construction.</summary>
        class Sheet
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();

            public void Facet(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 outward)
            {
                var normal = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(normal, outward) < 0f) { (b, c) = (c, b); (ub, uc) = (uc, ub); normal = -normal; }
                v.Add(a); v.Add(b); v.Add(c); uv.Add(ua); uv.Add(ub); uv.Add(uc);
                for (int i = 0; i < 3; i++) n.Add(normal);
            }

            /// <summary>Cristal : prisme à six pans et pointe ; uv.y va du pied (0) à la pointe (1), uv.x d'un bord à l'autre de la facette.</summary>
            public void Crystal(Vector3 foot, Quaternion turned, float h, float w)
            {
                const int Sides = 6;
                var ring = Enumerable.Range(0, Sides).Select(i => R(0.82f, 1.12f)).ToArray();
                Vector3 At(int i, float y, float r) => foot + turned * new Vector3(Mathf.Cos(i * Mathf.PI / 3f) * w * r * ring[i % Sides], y, Mathf.Sin(i * Mathf.PI / 3f) * w * r * ring[i % Sides]);
                Vector3 apex = foot + turned * new Vector3(R(-0.3f, 0.3f) * w, h, R(-0.3f, 0.3f) * w), axis = foot + turned * Vector3.up * h * 0.4f;
                float shoulder = R(0.7f, 0.8f);
                for (int i = 0; i < Sides; i++)
                {
                    Vector3 a = At(i, -0.06f * h, 0.8f), b = At(i + 1, -0.06f * h, 0.8f), c = At(i, h * shoulder, 1f), d = At(i + 1, h * shoulder, 1f);
                    Vector3 outward = (a + b + c + d) * 0.25f - axis;
                    Facet(a, c, d, new Vector2(0f, 0f), new Vector2(0f, shoulder), new Vector2(1f, shoulder), outward);
                    Facet(a, d, b, new Vector2(0f, 0f), new Vector2(1f, shoulder), new Vector2(1f, 0f), outward);
                    Facet(c, apex, d, new Vector2(0f, shoulder), new Vector2(0.5f, 1f), new Vector2(1f, shoulder), outward + turned * Vector3.up * w);
                }
            }

            /// <summary>Bloc de roche : colonne courte à six pans, dessus biseauté.</summary>
            public void Rock(Vector3 foot, Quaternion turned, float h, float w)
            {
                var ring = Enumerable.Range(0, 6).Select(i => R(0.8f, 1.15f)).ToArray();
                Vector3 At(int i, float y, float r) => foot + turned * new Vector3(Mathf.Cos(i * Mathf.PI / 3f) * w * r * ring[i % 6], y, Mathf.Sin(i * Mathf.PI / 3f) * w * r * ring[i % 6]);
                Vector3 top = foot + turned * Vector3.up * h, middle = foot + turned * Vector3.up * h * 0.4f;
                for (int i = 0; i < 6; i++)
                {
                    Vector3 a = At(i, -h, 1f), b = At(i + 1, -h, 1f), c = At(i, h * 0.72f, 0.95f), d = At(i + 1, h * 0.72f, 0.95f), e = At(i, h * 0.97f, 0.6f), g = At(i + 1, h * 0.97f, 0.6f);
                    Vector3 outward = (c + d) * 0.5f - middle;
                    Vector2 U(Vector3 p) => new Vector2((p.x + p.z) * 0.35f, p.y * 0.35f);
                    Facet(a, c, d, U(a), U(c), U(d), outward); Facet(a, d, b, U(a), U(d), U(b), outward);
                    Facet(c, e, g, U(c), U(e), U(g), outward + turned * Vector3.up * w); Facet(c, g, d, U(c), U(g), U(d), outward + turned * Vector3.up * w);
                    Facet(e, top, g, U(e), U(top), U(g), turned * Vector3.up);
                }
            }
        }

        static void Grow(Vector3 foot, Vector3 to, Vector3 up, float height, int zone, int count, Transform root, List<Lamp> lamps)
        {
            string name = $"Formation_Z{zone}_{root.childCount}";
            if (to != Vector3.zero)
            {
                if (Physics.Raycast(foot, to, out var wall, 14f, ~0, QueryTriggerInteraction.Ignore))
                {
                    foot = wall.point + to * 0.25f;
                    var away = wall.normal; away.y = 0f;
                    up = (up + away.normalized * 0.75f).normalized;
                }
                else Debug.LogError($"SCENE3 {name} : aucune paroi devant {foot}");
            }
            var s = new Sheet(); var rock = new Sheet();
            var tilt = Quaternion.FromToRotation(Vector3.up, up);
            float start = R(0f, 6.28f);
            for (int k = 0; k < count; k++)
            {
                float share = k == 0 ? 1f : R(0.28f, 0.8f) * (1f - 0.3f * k / count), h = height * share;
                float w = Mathf.Lerp(0.085f, 0.13f, 1f - share) * h * R(0.9f, 1.2f), turn = start + k * 2.4f, lean = k == 0 ? 0f : R(10f, 34f);
                var from = k == 0 ? Vector3.zero : new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * height * R(0.07f, 0.15f);
                s.Crystal(foot + tilt * from, tilt * Quaternion.AngleAxis(lean, new Vector3(Mathf.Sin(turn), 0f, -Mathf.Cos(turn))) * Quaternion.Euler(0f, R(0f, 60f), 0f), h, w);
            }
            // socle : les cristaux sortent d'un amas de roche, ils ne flottent plus
            for (int k = 0; k < 11; k++)
            {
                float turn = k * 2.4f, far = height * (0.05f + 0.17f * k / 11f);
                rock.Rock(foot + tilt * new Vector3(Mathf.Cos(turn) * far, 0f, Mathf.Sin(turn) * far), Quaternion.Slerp(Quaternion.identity, tilt, 0.7f) * Quaternion.Euler(R(-14f, 14f), R(0f, 60f), R(-14f, 14f)),
                          height * R(0.07f, 0.17f) * (1f - 0.4f * k / 11f), height * R(0.07f, 0.11f));
            }
            var mesh = Save(name, s.v, s.n, s.uv, null);
            Show(name, root, mesh, CrystalMaterial(zone));
            var base_ = Save("Socle_" + name, rock.v, rock.n, rock.uv, null);
            Show("Socle_" + name, root, base_, Load($"M_Roche_Z{zone}"));
            var glow = Glow(zone);
            lamps.Add(new Lamp { at = foot + up * height * 0.75f, color = glow, radius = Mathf.Clamp(height * 1.15f, 7f, 17f), power = 1f });
            lamps.Add(new Lamp { at = foot + up * height * 0.3f, color = glow, radius = Mathf.Clamp(height * 0.9f, 6f, 14f), power = 0.8f });
            var b0 = mesh.bounds;
            Debug.Log($"SCENE3 {name} : {s.v.Count / 3} facettes, pied {foot:0.0}, de {b0.min:0.0} à {b0.max:0.0}");
        }

        static Color Glow(int zone)
        {
            Color.RGBToHSV(Tints[zone - 1].heart, out float hue, out float sat, out _);
            return Color.HSVToRGB(hue, sat * 0.85f, 1f);
        }

        static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Art}/Materials/{name}.mat");

        // ------------------------------------------------------------------ palier 3, palier 6 et finale

        /// <summary>Mur du fond du palier 3 : piliers courts et cristaux pris dans la roche, à la place d'un grand aplat sombre.</summary>
        static void BackWall(Transform root, List<Lamp> lamps)
        {
            var rock = new Sheet(); var crystal = new Sheet();
            for (float x = -6.2f; x < 6.3f; x += R(0.85f, 1.25f))
            {
                if (!Physics.Raycast(new Vector3(x, 1.4f, 69f), Vector3.forward, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                float w = R(0.5f, 0.8f), top = R(0.5f, 2.7f);
                rock.Rock(new Vector3(x, -0.7f, hit.point.z + w * 0.55f), Quaternion.Euler(0f, R(0f, 60f), 0f), top + 0.7f, w);
                if (R(0f, 1f) < 0.45f) continue;
                var at = new Vector3(x + w * 0.9f, R(0.3f, 2.1f), hit.point.z + 0.05f);
                for (int i = 0; i < 4; i++) crystal.Crystal(at + new Vector3(R(-0.15f, 0.15f), R(-0.1f, 0.1f), 0f), Quaternion.Euler(R(-75f, -30f), 0f, 0f) * Quaternion.Euler(0f, 0f, R(-35f, 35f)), R(0.35f, 0.85f), R(0.05f, 0.1f));
                lamps.Add(new Lamp { at = at + Vector3.back * 0.9f, color = Glow(3), radius = 3.6f, power = 0.9f });
            }
            Show("Mur_Relief", root, Save("Mur_Relief", rock.v, rock.n, rock.uv, null), Load("M_Roche_Z3"));
            Show("Mur_Cristaux", root, Save("Mur_Cristaux", crystal.v, crystal.n, crystal.uv, null), CrystalMaterial(3));
        }

        /// <summary>Une lanterne contre le mur du palier 3, hors du passage (elle n'a pas de collision) : la seule teinte chaude de la salle turquoise.</summary>
        static void Lantern(Transform root, List<Lamp> lamps)
        {
            var model = GameObject.Find("Z2_Lanterne_02");
            if (!model) { Debug.LogError("SCENE3 lanterne introuvable"); return; }
            var b = model.GetComponent<Renderer>().bounds;
            var go = new GameObject("Lanterne_Palier3", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(model.transform.position + new Vector3(-4.6f - b.min.x, -3.9f, 72.1f - b.center.z), Quaternion.Euler(0f, 180f, 0f) * model.transform.rotation);   // bras vers la gauche : la stalactite cachait la lampe
            go.transform.localScale = model.transform.lossyScale;
            go.GetComponent<MeshFilter>().sharedMesh = model.GetComponent<MeshFilter>().sharedMesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = model.GetComponent<MeshRenderer>().sharedMaterials;
            if (Physics.Raycast(new Vector3(-4.3f, 1.4f, 69f), Vector3.forward, out var wall, 8f, ~0, QueryTriggerInteraction.Ignore)
                && Physics.Raycast(new Vector3(-4.3f, 2f, wall.point.z - 0.7f), Vector3.down, out var ground, 6f, ~0, QueryTriggerInteraction.Ignore))
                go.transform.position += new Vector3(0f, ground.point.y - 0.25f - go.GetComponent<MeshRenderer>().bounds.min.y, wall.point.z - 0.7f - go.GetComponent<MeshRenderer>().bounds.center.z);
            else Debug.LogError("SCENE3 lanterne : ni mur ni sol trouvés");
            go.transform.position += Vector3.right * (-4.7f - go.GetComponent<MeshRenderer>().bounds.center.x);
            var c = go.GetComponent<MeshRenderer>().bounds;
            Debug.Log($"SCENE3 lanterne de {c.min:0.0} à {c.max:0.0}");
            lamps.Add(new Lamp { at = new Vector3(c.min.x, c.max.y - 0.8f, c.center.z - 0.9f), color = new Color(1f, 0.5f, 0.15f), radius = 5.5f, power = 1.4f });
        }

        /// <summary>Le cristal éteint planté devant le grand cristal violet de la finale est abaissé (il s'éveille toujours avec les autres).</summary>
        static void ClearView()
        {
            foreach (string name in new[] { "Z5_Grands_Cristaux_Orange_02", "Z5_Grands_Cristaux_Bleu_02" })
            {
                var t = GameObject.Find(name)?.transform;
                var r = t ? t.GetComponent<Renderer>() : null;
                if (!r) { Debug.LogError("SCENE3 introuvable : " + name); continue; }
                float size = r.bounds.size.y, low = r.bounds.min.y;
                if (size < 3f) continue;
                t.localScale *= 2.4f / size;
                t.position += Vector3.up * (low - r.bounds.min.y);
                Debug.Log($"SCENE3 {name} : {size:0.0} m → {r.bounds.size.y:0.0} m");
            }
        }

        static IEnumerable<(Vector3 a, Vector3 b, Vector3 c, string mat)> Faces(MeshRenderer r, string prefix)
        {
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            var mats = r.sharedMaterials;
            var w = mesh.vertices.Select(r.transform.localToWorldMatrix.MultiplyPoint3x4).ToArray();
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var m = mats[Mathf.Min(sub, mats.Length - 1)];
                if (!m || !m.name.StartsWith(prefix)) continue;
                var t = mesh.GetTriangles(sub);
                for (int i = 0; i < t.Length; i += 3) yield return (w[t[i]], w[t[i + 1]], w[t[i + 2]], m.name);
            }
        }

        /// <summary>Bords libres d'un ensemble de faces : arêtes d'un seul triangle, avec le sommet opposé.</summary>
        static List<(Vector3 a, Vector3 b, Vector3 inside)> Edges(IEnumerable<(Vector3 a, Vector3 b, Vector3 c, string mat)> faces)
        {
            var seen = new Dictionary<(Vector3Int, Vector3Int), (int n, Vector3 a, Vector3 b, Vector3 c)>();
            Vector3Int K(Vector3 p) => Vector3Int.RoundToInt(p * 200f);
            void Add(Vector3 a, Vector3 b, Vector3 c)
            {
                var (x, y) = (K(a), K(b));
                var key = (x.x, x.y, x.z).CompareTo((y.x, y.y, y.z)) < 0 ? (x, y) : (y, x);
                seen[key] = seen.TryGetValue(key, out var e) ? (e.n + 1, e.a, e.b, e.c) : (1, a, b, c);
            }
            foreach (var f in faces) { Add(f.a, f.b, f.c); Add(f.b, f.c, f.a); Add(f.c, f.a, f.b); }
            return seen.Values.Where(e => e.n == 1).Select(e => (e.a, e.b, e.c)).ToList();
        }

        /// <summary>Bord clair des corniches du palier 3 : on lit où s'arrête le sol. Ailleurs le bord du sol est découpé, la bande y était en morceaux.</summary>
        static void Rims(Transform root)
        {
            const float Width = 0.34f;
            var v = new List<Vector3>(); var c = new List<Color32>(); var t = new List<int>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => new[] { "Z2_Corniche_Basse", "Z2_Corniche_Haute" }.Contains(r.name)))
                foreach (var e in Edges(Faces(r, "M_Sol_Grotte").Where(f => Vector3.Cross(f.b - f.a, f.c - f.a).normalized.y > 0.85f)))
                {
                    var along = e.b - e.a; along.y = 0f;
                    if (along.magnitude < 0.05f) continue;
                    var inward = Vector3.Cross(Vector3.up, along.normalized);
                    if (Vector3.Dot(inward, e.inside - e.a) < 0f) inward = -inward;
                    var middle = (e.a + e.b) * 0.5f;
                    if (Physics.Raycast(middle - inward * 0.45f + Vector3.up * 1.2f, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore)) continue;   // le sol continue, ou une roche le borde
                    Color tint = Color.Lerp(Glow(3), Color.white, 0.35f) * 0.3f, none = Color.black;
                    int k = v.Count;
                    v.Add(e.a); v.Add(e.b); v.Add(e.a + inward * Width); v.Add(e.b + inward * Width);
                    c.Add(tint); c.Add(tint); c.Add(none); c.Add(none);
                    bool up = Vector3.Cross(e.b - e.a, inward).y > 0f;
                    t.AddRange(up ? new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 } : new[] { k, k + 2, k + 1, k + 2, k + 3, k + 1 });
                }
            var mesh = new Mesh { name = "Bords" };
            mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, MeshPath);
            Show("Bords", root, mesh, Load("M_Lumiere_Paroi"));
            Debug.Log($"SCENE3 bords : {t.Count / 6} morceaux");
        }

        /// <summary>
        /// Lueur chaude au pied de chaque lanterne. Elle s'ajoute au sol au lieu de le multiplier : un sol bleu ou turquoise n'a presque pas de
        /// rouge, une lumière chaude y virait au vert. Nettement plus faible là où la lune éclaire déjà le sol, sinon il brûle. Jamais sur le sentier obscur.
        /// </summary>
        static void Lanterns(Transform root, Vector3 nest, List<Vector3> bells)
        {
            string path = Art + "/Materials/M_Lueur_Lanterne.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Chameleo/Lumiere Posee")), path);
            mat.SetFloat("_Melange", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_Force", 1f);
            EditorUtility.SetDirty(mat);

            var v = new List<Vector3>(); var c = new List<Color>(); var p = new List<Vector4>();
            var all = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            var grounds = all.Where(r => r.enabled && r.name != HiddenPath && r.sharedMaterials.Any(m => m && m.name.StartsWith("M_Sol_Grotte"))).ToArray();
            var warm = new Color(0.15f, 0.062f, 0.012f);
            var moon = -Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).OrderByDescending(l => l.intensity).First().transform.forward;
            var sources = all.Where(r => r.sharedMaterials.Any(m => m && m.name == "M_Lanterne")).Select(r =>
            {
                var b = r.bounds;
                var at = new Vector3(b.center.x, (r.name == HaltLamps ? Floor(HaltAt.x, HaltAt.y).y : b.min.y) + 0.9f, b.center.z - 0.4f);
                if (at.z > 165f) return (at, radius: 4f, color: warm);                    // finale : le sol brun la porte bien
                int clear = 0;
                for (int i = 0; i < 9; i++)
                    if (!Physics.Raycast(at + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * (i == 8 ? 0f : 1.8f), moon, 60f, ~0, QueryTriggerInteraction.Ignore)) clear++;
                return (at, radius: 3.1f, color: warm * Mathf.Lerp(0.62f, 0.26f, clear / 9f));
            }).ToList();
            foreach (var q in sources) Debug.Log($"SCENE3 lanterne {q.at:0.0} force {q.color.r / warm.r:0.00}");
            sources.Add((nest + Vector3.up * 0.9f, 4.6f, new Color(0.2f, 0.085f, 0.01f)));
            foreach (var b in bells) sources.Add((b + Vector3.up * 0.7f, 2.7f, new Color(0.012f, 0.085f, 0.075f)));
            int count = sources.Count;
            foreach (var (at, Radius, color) in sources)
            {
                foreach (var r in grounds.Where(r => (r.bounds.ClosestPoint(at) - at).magnitude < Radius))
                    foreach (var f in Faces(r, "M_Sol_Grotte"))
                    {
                        if (Vector3.Cross(f.b - f.a, f.c - f.a).normalized.y < 0.6f) continue;
                        var box = new Bounds(f.a, Vector3.zero); box.Encapsulate(f.b); box.Encapsulate(f.c);
                        if ((box.ClosestPoint(at) - at).magnitude > Radius) continue;
                        foreach (var q in new[] { f.a, f.b, f.c }) { v.Add(q); c.Add(color); var d = (q - at) / Radius; p.Add(new Vector4(d.x, d.y * 0.6f, d.z, at.x)); }
                    }
            }
            if (v.Count == 0) { Debug.LogError("SCENE3 aucune lueur de lanterne"); return; }
            var mesh = new Mesh { name = "Lueurs_Lanternes", indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, p); mesh.SetTriangles(Enumerable.Range(0, v.Count).ToArray(), 0);
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, MeshPath);
            Show("Lueurs_Lanternes", root, mesh, mat);
            Debug.Log($"SCENE3 lanternes : {count}, {v.Count / 3} triangles");
        }

        // ------------------------------------------------------------------ palier 5 : le nid et la végétation

        /// <summary>
        /// Nid de la Lucioche, point fort du palier 5 : grandes feuilles ouvertes, brindilles et perles de miel qui éclairent le sol.
        /// Sur le côté, hors de la zone des piqués et du passage, sans collision.
        /// </summary>
        static Vector3 Nest(Transform root)
        {
            var at = Floor(6.5f, 128.7f);
            var leaf = new Sheet(); var twig = new Sheet(); var pearl = new Sheet();
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < 9; i++)
                {
                    float a = (i + ring * 0.5f) * 40f + R(-6f, 6f), size = (ring == 0 ? 1.3f : 0.95f) * R(0.88f, 1.1f);
                    Leaf(leaf, at + Quaternion.Euler(0f, a, 0f) * Vector3.forward * (ring == 0 ? 0.75f : 0.66f), a, size, size * 0.42f, ring == 0 ? 24f : 52f);
                }
            for (int i = 0; i < 30; i++)
            {
                float a = i * 360f / 30f + R(-5f, 5f), far = R(0.62f, 0.82f);
                var foot = at + Quaternion.Euler(0f, a, 0f) * Vector3.forward * far + Vector3.up * R(0.06f, 0.34f);
                twig.Crystal(foot, Quaternion.Euler(0f, a + R(-16f, 16f), 0f) * Quaternion.Euler(0f, 0f, -90f + R(-14f, 14f)), R(0.55f, 0.9f), R(0.035f, 0.06f));
            }
            foreach (var (x, z, size) in new[] { (0.02f, 0.16f, 0.35f), (-0.32f, -0.16f, 0.27f), (0.31f, -0.19f, 0.29f) }) Pearl(pearl, at + new Vector3(x, 0.2f + size * 0.6f, z), size);
            Show("Nid_Feuilles", root, Save("Nid_Feuilles", leaf.v, leaf.n, leaf.uv, null), Load("M_Mousse_Z5"));
            Show("Nid_Brindilles", root, Save("Nid_Brindilles", twig.v, twig.n, twig.uv, null), Load("M_Racine"));
            Show("Nid_Perles", root, Save("Nid_Perles", pearl.v, pearl.n, pearl.uv, null), Honey());
            Beam("Rai_Nid", at + new Vector3(0.5f, 6f, 1f), at, 0.35f, 1.5f, new Color(1f, 0.7f, 0.3f) * 0.3f, root, MeshPath, RayMaterial());
            Debug.Log($"SCENE3 nid en {at:0.0} : {(leaf.v.Count + twig.v.Count + pearl.v.Count) / 3} triangles");
            return at;
        }

        /// <summary>Touffes de fougères au pied des parois du palier 5, jamais dans la zone des piqués, ni dans une flaque.</summary>
        static void Greenery(Transform root, Vector3 nest)
        {
            var s = new Sheet();
            var pools = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.sharedMaterials.Any(m => m && (m.name.StartsWith("M_Flaque") || m.name == "M_Lanterne"))).Select(r => r.bounds).ToArray();
            int tufts = 0;
            for (int tries = 0; tufts < 54 && tries < 900; tries++)
            {
                bool near = tufts < 9;                                                     // quelques touffes autour du nid, les autres le long des parois
                float turn = R(0f, 6.28f);
                float x = near ? nest.x + Mathf.Cos(turn) * R(2f, 2.6f) : Mathf.Sign(R(-1f, 1f)) * R(7f, 12f), z = near ? nest.z + Mathf.Sin(turn) * R(2f, 2.6f) : R(109.5f, 143.5f);
                if (Mathf.Abs(x) < 6f || !near && new Vector2(x - nest.x, z - nest.z).magnitude < 2.9f) continue;
                if (!Physics.Raycast(new Vector3(x, 12f, z), Vector3.down, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.9f || Mathf.Abs(hit.point.y - nest.y) > 0.5f) continue;
                if (pools.Any(b => { b.Expand(0.7f); return b.Contains(new Vector3(x, b.center.y, z)); })) continue;
                tufts++;
                float size = R(0.65f, 1.15f), start = R(0f, 360f);
                int blades = rng.Next(6, 10);
                var into = new Vector2(x - HaltAt.x, z - HaltAt.y).magnitude < 2.4f ? new Sheet() : s;      // la halte occupe ce coin ; le tirage reste le même, les autres touffes ne bougent pas
                for (int i = 0; i < blades; i++) Leaf(into, hit.point, start + i * 360f / blades + R(-12f, 12f), size * R(0.75f, 1.1f), size * 0.15f, R(38f, 66f));
            }
            Show("Fougeres_Palier5", root, Save("Fougeres_Palier5", s.v, s.n, s.uv, null), Load("M_Mousse_Z5"));
            Debug.Log($"SCENE3 fougères : {tufts} touffes, {s.v.Count / 3} triangles");
        }

        /// <summary>Miel des perles : doré et lumineux, sans virer au blanc comme le cœur de la Lucioche.</summary>
        static Material Honey()
        {
            string path = Art + "/Materials/M_Nid_Perle.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Load("M_Lumi_Miel")), path);
            m.SetColor("_BaseColor", new Color(1f, 0.6f, 0.16f));
            m.SetColor("_EmissionColor", new Color(0.75f, 0.33f, 0.05f));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Clochettes lumineuses le long de la paroi gauche du palier 5 : une réponse discrète au nid, de l'autre côté du passage.</summary>
        static List<Vector3> Bells(Transform root, Vector3 nest)
        {
            var at = new List<Vector3>();
            var leaf = new Sheet(); var stem = new Sheet(); var bell = new Sheet();
            foreach (var (x, z, size) in new[] { (-6.1f, 120.4f, 1f), (-6.9f, 128.9f, 1.25f), (-5.6f, 130.9f, 0.85f), (-6.3f, 136.6f, 1.1f) })
            {
                var foot = Floor(x, z);
                if (Mathf.Abs(foot.y - nest.y) > 0.5f) { Debug.LogError($"SCENE3 clochettes : pas de sol en {x}, {z}"); continue; }
                at.Add(foot);
                for (int i = 0; i < 7; i++) Leaf(leaf, foot, i * 51f + R(-9f, 9f), R(0.7f, 1f) * size, 0.15f * size, R(28f, 46f));
                for (int k = 0; k < 4; k++)
                {
                    float turn = k * 90f + R(-25f, 25f), high = R(1.1f, 1.9f) * size, bend = R(0.45f, 0.75f) * size;
                    var q = Quaternion.Euler(0f, turn, 0f);
                    Vector3 On(float t) => foot + q * new Vector3(0f, high * Mathf.Sin(t * 1.9f) , bend * (1f - Mathf.Cos(t * 1.9f)));
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 a = On(i / 5f), b = On((i + 1) / 5f);
                        stem.Crystal(a, Quaternion.FromToRotation(Vector3.up, b - a), (b - a).magnitude * 1.12f, 0.03f * size);
                    }
                    Pearl(bell, On(1f) + Vector3.down * 0.13f * size, R(0.13f, 0.19f) * size);
                }
            }
            Show("Clochettes_Feuilles", root, Save("Clochettes_Feuilles", leaf.v, leaf.n, leaf.uv, null), Load("M_Mousse_Z5"));
            Show("Clochettes_Tiges", root, Save("Clochettes_Tiges", stem.v, stem.n, stem.uv, null), Load("M_Mousse_Z4"));
            Show("Clochettes_Fleurs", root, Save("Clochettes_Fleurs", bell.v, bell.n, bell.uv, null), Load("M_Lumineux_Champignon"));
            return at;
        }

        const string HaltLamps = "Halte_Lanterne";
        static readonly Vector2 HaltAt = new Vector2(-8.15f, 122.5f);

        [System.Serializable] class HaltPart { public string material; public float[] corners; }
        [System.Serializable] class HaltFile { public HaltPart[] parts; }

        /// <summary>
        /// La halte du porteur de lanternes, à gauche du palier 5 : portique, trois lanternes, caisse de cristaux et banc. Modelée dans Blender
        /// (blender/scripts/niveau_03_halte). Hors du passage, sans collision : rien ne peut s'y coincer.
        /// </summary>
        static void Halt(Transform root)
        {
            string text = System.IO.File.ReadAllText(Art + "/halte_palier5.json");
            int triangles = 0;
            foreach (var part in JsonUtility.FromJson<HaltFile>(text).parts)
            {
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
                for (int i = 0; i + 8 < part.corners.Length; i += 9)
                {
                    Vector3 P(int k) => new Vector3(part.corners[i + k], part.corners[i + k + 1], part.corners[i + k + 2]);
                    Vector3 a = P(0), b = P(3), c = P(6), normal = Vector3.Cross(b - a, c - a).normalized;
                    foreach (var p in new[] { a, b, c }) { v.Add(p); n.Add(normal); uv.Add(new Vector2((p.x + p.z) * 0.35f, p.y * 0.35f)); }
                }
                triangles += v.Count / 3;
                string name = "Halte_" + part.material.Substring(2);
                Show(name, root, Save(name, v, n, uv, null), Load(part.material));
            }
            Debug.Log($"SCENE3 halte : {triangles} triangles");
        }

        static Vector3 Floor(float x, float z)
        {
            if (Physics.Raycast(new Vector3(x, 12f, z), Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            Debug.LogError($"SCENE3 pas de sol en {x}, {z}");
            return new Vector3(x, 4f, z);
        }

        /// <summary>Feuille pliée en deux pans, courbée vers le sol ; visible des deux côtés. <paramref name="rise"/> : angle au départ, en degrés.</summary>
        static void Leaf(Sheet s, Vector3 foot, float turn, float length, float half, float rise)
        {
            var q = Quaternion.Euler(0f, turn, 0f);
            Vector3 At(float side, float t) => foot + q * new Vector3(side * half * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f) * 0.97f + 0.05f),
                length * (t * Mathf.Sin(rise * Mathf.Deg2Rad) - t * t * 0.34f) + Mathf.Abs(side) * half * 0.35f + 0.04f, length * t * Mathf.Cos(rise * Mathf.Deg2Rad));
            const int Steps = 4;
            for (int i = 0; i < Steps; i++)
                foreach (float side in new[] { -1f, 1f })
                    foreach (var face in new[] { Vector3.up, Vector3.down })
                    {
                        float a = (float)i / Steps, b = (i + 1f) / Steps;
                        Vector3 p0 = At(0f, a), p1 = At(0f, b), e0 = At(side, a), e1 = At(side, b);
                        s.Facet(p0, e0, e1, new Vector2(0.5f, a), new Vector2(1f, a), new Vector2(1f, b), face);
                        s.Facet(p0, e1, p1, new Vector2(0.5f, a), new Vector2(1f, b), new Vector2(0.5f, b), face);
                    }
        }

        /// <summary>Perle à facettes franches (huit quartiers, quatre étages).</summary>
        static void Pearl(Sheet s, Vector3 at, float radius)
        {
            Vector3 At(int i, int j) => at + Quaternion.Euler(0f, i * 45f + j * 22f, 0f) * new Vector3(0f, Mathf.Cos(j * Mathf.PI / 4f) * radius * 1.12f, Mathf.Sin(j * Mathf.PI / 4f) * radius);
            for (int i = 0; i < 8; i++)
                for (int j = 0; j < 4; j++)
                {
                    Vector3 a = At(i, j), b = At(i + 1, j), c = At(i, j + 1), d = At(i + 1, j + 1);
                    var outward = (a + b + c + d) * 0.25f - at;
                    if (j > 0) s.Facet(a, b, d, Vector2.zero, Vector2.right, Vector2.one, outward);
                    if (j < 3) s.Facet(a, d, c, Vector2.zero, Vector2.one, Vector2.up, outward);
                }
        }

        /// <summary>Colonnes proches du passage : mousse qui retombe du sommet et petits cristaux pris dans les faces.</summary>
        static void Columns()
        {
            int dressed = 0, triangles = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && (r.name.StartsWith("GRO_Colonne") || r.name.StartsWith("ENV_Pilier"))).ToArray())
            {
                var b = r.bounds;
                if (b.center.z < -25f || b.center.z > 206f || Mathf.Abs(b.center.x) > 15f) continue;
                var moss = r.sharedMaterials.FirstOrDefault(m => m && m.name.StartsWith("M_Mousse_Z"));
                if (!moss) continue;
                int zone = Mathf.Clamp(moss.name[moss.name.Length - 1] - '0', 1, 7);
                var drip = new Sheet(); var crystal = new Sheet();
                foreach (var e in Edges(Faces(r, "M_Mousse")))
                {
                    var along = e.b - e.a;
                    var outward = Vector3.Cross(Vector3.up, along).normalized;
                    if (Vector3.Dot(outward, e.inside - e.a) > 0f) outward = -outward;
                    int parts = Mathf.Clamp(Mathf.RoundToInt(along.magnitude / 0.42f), 1, 12);
                    float last = R(0.1f, 0.4f);
                    for (int i = 0; i < parts; i++)
                    {
                        Vector3 a = e.a + along * ((float)i / parts), c = e.a + along * ((i + 1f) / parts), push = outward * 0.05f;
                        float next = R(0f, 1f) < 0.28f ? R(0.7f, 1.5f) : R(0.12f, 0.5f);
                        Vector3 low = a + Vector3.down * last + push, lower = c + Vector3.down * next + push;
                        drip.Facet(a + push * 0.4f, c + push * 0.4f, lower, Vector2.zero, Vector2.right, Vector2.one, outward);
                        drip.Facet(a + push * 0.4f, lower, low, Vector2.zero, Vector2.one, Vector2.up, outward);
                        last = next;
                    }
                }
                var sides = Faces(r, "M_Roche_Z").Where(f => Mathf.Abs(Vector3.Cross(f.b - f.a, f.c - f.a).normalized.y) < 0.35f).ToList();
                bool bears = R(0f, 1f) < 0.34f;                                            // un bouquet sur une colonne sur trois : semés partout, ils faisaient des confettis
                for (int k = 0, tries = 0; bears && k < 1 && tries < 40 && sides.Count > 0; tries++)
                {
                    var f = sides[rng.Next(sides.Count)];
                    var n = Vector3.Cross(f.b - f.a, f.c - f.a).normalized;
                    float u = R(0f, 1f), w = R(0f, 1f);
                    if (u + w > 1f) { u = 1f - u; w = 1f - w; }
                    var at = f.a + (f.b - f.a) * u + (f.c - f.a) * w;
                    at.y = b.max.y - R(1.2f, 8f);                                          // dans la partie qu'on voit
                    if (at.y < Mathf.Min(f.a.y, f.b.y, f.c.y) || Vector3.Dot(n, new Vector3(-Mathf.Sign(at.x) * 0.6f, 0f, -0.8f)) < 0.25f) continue;
                    k++;
                    var grow = (n + Vector3.up * 0.8f).normalized;                       // tous partent du même pied, en éventail
                    float size = R(0.9f, 1.5f);
                    for (int i = 0; i < 6; i++)
                    {
                        var side = Vector3.ProjectOnPlane(Quaternion.AngleAxis(i * 72f, n) * Vector3.up, n) * (i == 0 ? 0f : 0.14f * size);
                        crystal.Crystal(at - n * 0.12f + side, Quaternion.FromToRotation(Vector3.up, (grow + side * R(2f, 3.6f)).normalized), size * (i == 0 ? 1f : R(0.35f, 0.7f)), size * R(0.085f, 0.12f));
                    }
                }
                if (drip.v.Count + crystal.v.Count == 0) continue;
                var back = r.transform.worldToLocalMatrix;
                var mesh = new Mesh { name = "Habit_" + r.name };
                mesh.SetVertices(drip.v.Concat(crystal.v).Select(back.MultiplyPoint3x4).ToList());
                mesh.SetNormals(drip.n.Concat(crystal.n).Select(q => back.MultiplyVector(q).normalized).ToList());
                mesh.SetUVs(0, drip.uv.Concat(crystal.uv).ToList());
                mesh.subMeshCount = 2;
                mesh.SetTriangles(Enumerable.Range(0, drip.v.Count).ToArray(), 0);
                mesh.SetTriangles(Enumerable.Range(drip.v.Count, crystal.v.Count).ToArray(), 1);
                mesh.RecalculateBounds();
                AssetDatabase.AddObjectToAsset(mesh, MeshPath);
                var habit = Show(OcclusionFader.WallLight + "_Habit", r.transform, mesh, moss).GetComponent<MeshRenderer>();
                habit.sharedMaterials = new[] { moss, CrystalMaterial(zone) };
                habit.receiveShadows = true;                                               // sinon la mousse qui retombe reste claire sous une colonne à l'ombre
                dressed++;
                triangles += (drip.v.Count + crystal.v.Count) / 3;
            }
            Debug.Log($"SCENE3 colonnes habillées : {dressed}, {triangles} triangles");
        }

        static Material CrystalMaterial(int zone)
        {
            string path = $"{Art}/Materials/M_Cristal_Geant_Z{zone}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Chameleo/Cristal Geant")), path);
            m.SetColor("_BaseColor", Tints[zone - 1].tip);
            m.SetColor("_Coeur", Tints[zone - 1].heart);
            m.SetColor("_Pied", Tints[zone - 1].foot);
            m.SetFloat("_Eclat", Shine[zone - 1]);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ rais

        /// <summary>Rai de lumière fondu, du haut vers le pied (aussi utilisé par SoleilPresBuilder).</summary>
        internal static void Beam(string name, Vector3 top, Vector3 foot, float a, float b, Color color, Transform root, string meshPath, Material material)
        {
            const int Sides = 20;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
            var along = Quaternion.FromToRotation(Vector3.down, foot - top);
            for (int i = 0; i <= Sides; i++)
            {
                var side = along * new Vector3(Mathf.Cos(i * Mathf.PI * 2f / Sides), 0f, Mathf.Sin(i * Mathf.PI * 2f / Sides));
                v.Add(top + side * a); v.Add(foot + side * b);
                n.Add(side); n.Add(side);
                uv.Add(new Vector2((float)i / Sides, 0f)); uv.Add(new Vector2((float)i / Sides, 1f));
                c.Add(color); c.Add(color);
                if (i == Sides) break;
                int k = i * 2;
                t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(c); mesh.SetTriangles(t, 0);
            mesh.SetUVs(1, Enumerable.Repeat((foot - top).normalized, v.Count).ToList());
            var p = mesh.vertices; var q = mesh.triangles;                              // faces vers l'extérieur
            if (Vector3.Dot(Vector3.Cross(p[q[1]] - p[q[0]], p[q[2]] - p[q[0]]), n[0]) < 0f) mesh.triangles = q.Reverse().ToArray();
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, meshPath);
            Show(name, root, mesh, material);
        }

        static Material RayMaterial()
        {
            string path = Art + "/Materials/M_Rai_Grotte.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Chameleo/Rai Grotte")), path);
            m.SetFloat("_Force", 0.5f);
            return m;
        }

        // ------------------------------------------------------------------ parois

        /// <summary>Lumières du décor existant : cascades, fleuve de lave, grands amas de cristaux, pourtour de l'arène.</summary>
        static void Around(List<Lamp> lamps)
        {
            var lava = new Color(1f, 0.36f, 0.09f);
            for (float x = -33f; x <= 33f; x += 5.5f)
                foreach (float z in new[] { 150.5f, 157f, 163.5f })
                    lamps.Add(new Lamp { at = new Vector3(x, -7f, z), color = lava, radius = 15f, power = 1f });
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled))
            {
                var b = r.bounds;
                string n = r.name;
                if ((n.StartsWith("ENV_Cascade_0") || n.StartsWith("AVN_Cascade_0")) && r.sharedMaterials.Any(m => m && m.name == "M_Chute_Grotte"))
                    for (float y = b.max.y - 1f; y > -14f; y -= 5f)
                        lamps.Add(new Lamp { at = new Vector3(b.center.x, y, b.center.z), color = new Color(0.3f, 0.66f, 1f), radius = 7.5f, power = 0.45f });
                if (n.StartsWith("Z3_Cristaux_Niche_") && n.EndsWith("_02"))                    // niches du palier 5 : chaque portique prend la couleur de ses cristaux
                {
                    Color tint = n.Contains("Orange") ? new Color(1f, 0.5f, 0.15f) : n.Contains("Bleu") ? new Color(0.25f, 0.55f, 1f) : n.Contains("Vert") ? new Color(0.3f, 1f, 0.45f) : new Color(0.75f, 0.4f, 1f);
                    lamps.Add(new Lamp { at = b.center + new Vector3(-Mathf.Sign(b.center.x) * 1.6f, 0.4f, 0f), color = tint, radius = 4.6f, power = 1.7f });
                }
                var crystal = r.sharedMaterials.FirstOrDefault(m => m && m.name.StartsWith("M_Cristal_Z"));
                if (!crystal || r.GetComponentInParent<PuzzleZone>() || b.size.y < 2f || b.size.x > 6f || b.size.z > 6f) continue;
                int zone = Mathf.Clamp(crystal.name[crystal.name.Length - 1] - '0', 1, 7);
                Color.RGBToHSV(Tints[zone - 1].heart, out float h, out float s, out _);
                lamps.Add(new Lamp { at = b.center + Vector3.up * b.extents.y * 0.5f, color = Color.HSVToRGB(h, s * 0.8f, 1f), radius = 6f, power = 0.55f });
            }
            foreach (float z in new[] { 168f, 174f, 180f })                              // clair de lune sur les colonnes, avant l'arène
                foreach (float x in new[] { -6f, 6f })
                    lamps.Add(new Lamp { at = new Vector3(x, 12f, z), color = new Color(0.6f, 0.58f, 1f), radius = 9.5f, power = 0.75f });
            foreach (float z in new[] { 165f, 170f, 175f, 180f })                         // lumière rasante, du sol vers le haut des colonnes brunes
                foreach (float x in new[] { -6.2f, 6.2f })
                    lamps.Add(new Lamp { at = new Vector3(x, 4.4f, z), color = new Color(1f, 0.44f, 0.3f), radius = 7f, power = 1.5f });
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 0.2f;
                lamps.Add(new Lamp { at = new Vector3(Mathf.Cos(a) * 8f, 6.5f, 191f + Mathf.Sin(a) * 8f), color = new Color(0.66f, 0.68f, 1f), radius = 8.5f, power = 0.4f });
            }
        }

        static void Walls(List<Lamp> lamps)
        {
            string path = Art + "/Materials/M_Lumiere_Paroi.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Chameleo/Lumiere Paroi")), path);
            int walls = 0, triangles = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && (r.name.StartsWith("INT_Z3_Niche") || !r.GetComponentInParent<PuzzleZone>())).ToArray())
            {
                var source = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!source || r.name.StartsWith(OcclusionFader.WallLight) || r.transform.root.name == RootName && !r.name.StartsWith("Socle_") && r.name != "Mur_Relief" || r.name == HiddenPath || r.name.StartsWith("COL_") || r.name.StartsWith("Semis")) continue;
                var mats = r.sharedMaterials;
                var box = r.bounds;
                var near = lamps.Where(l => (box.ClosestPoint(l.at) - l.at).sqrMagnitude < l.radius * l.radius).ToArray();
                if (near.Length == 0 || !mats.Any(m => m && Lightable(m))) continue;
                var v = new List<Vector3>(); var c = new List<Color32>();
                var world = source.vertices.Select(r.transform.localToWorldMatrix.MultiplyPoint3x4).ToArray();
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    var m = mats[Mathf.Min(sub, mats.Length - 1)];
                    if (!m || !Lightable(m) || source.GetTopology(sub) != MeshTopology.Triangles) continue;
                    var t = source.GetTriangles(sub);
                    for (int i = 0; i < t.Length; i += 3) Split(world[t[i]], world[t[i + 1]], world[t[i + 2]], near, v, c, 0);
                }
                if (v.Count == 0) continue;
                var mesh = new Mesh { name = $"Paroi_{walls}", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                var back = r.transform.worldToLocalMatrix;
                var index = new Dictionary<(Vector3, Color32), int>();
                var tv = new List<Vector3>(); var tc = new List<Color32>(); var ti = new List<int>();
                for (int i = 0; i < v.Count; i++)
                {
                    if (!index.TryGetValue((v[i], c[i]), out int at)) { index[(v[i], c[i])] = at = tv.Count; tv.Add(back.MultiplyPoint3x4(v[i])); tc.Add(c[i]); }
                    ti.Add(at);
                }
                mesh.SetVertices(tv); mesh.SetColors(tc); mesh.SetTriangles(ti, 0);
                mesh.RecalculateBounds();
                AssetDatabase.AddObjectToAsset(mesh, MeshPath);
                Show(OcclusionFader.WallLight, r.transform, mesh, mat);
                walls++;
                triangles += v.Count / 3;
            }
            Debug.Log($"SCENE3 parois : {walls} éclairées par {lamps.Count} lumières, {triangles} triangles");
        }

        static bool Lightable(Material m) => m.name.StartsWith("M_Roche_Z") || m.name.StartsWith("M_Mousse") || m.name == "M_Roche_Croute" || m.name == "M_Roche";   // croûte du fleuve, niches du palier 5

        /// <summary>Découpe la facette jusqu'à 2 m de côté là où une lumière l'atteint : une seule couche à dessiner, quel que soit le nombre de lumières.</summary>
        static void Split(Vector3 a, Vector3 b, Vector3 c, Lamp[] lamps, List<Vector3> v, List<Color32> colors, int depth)
        {
            Vector3 lo = Vector3.Min(a, Vector3.Min(b, c)), hi = Vector3.Max(a, Vector3.Max(b, c)), n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-8f) return;
            n.Normalize();
            var zone = new Bounds((lo + hi) * 0.5f, hi - lo);
            bool reached = false;
            foreach (var l in lamps) if ((zone.ClosestPoint(l.at) - l.at).sqrMagnitude < l.radius * l.radius && Vector3.Dot(l.at - a, n) > -2f) { reached = true; break; }
            if (!reached) return;
            float ab = (b - a).sqrMagnitude, bc = (c - b).sqrMagnitude, ca = (a - c).sqrMagnitude, most = Mathf.Max(ab, Mathf.Max(bc, ca));
            if (most > Edge * Edge && depth < 14)
            {
                if (most == ab) { var m = (a + b) * 0.5f; Split(a, m, c, lamps, v, colors, depth + 1); Split(m, b, c, lamps, v, colors, depth + 1); }
                else if (most == bc) { var m = (b + c) * 0.5f; Split(a, b, m, lamps, v, colors, depth + 1); Split(a, m, c, lamps, v, colors, depth + 1); }
                else { var m = (c + a) * 0.5f; Split(a, b, m, lamps, v, colors, depth + 1); Split(m, b, c, lamps, v, colors, depth + 1); }
                return;
            }
            Color ca1 = Lit(a, n, lamps), cb1 = Lit(b, n, lamps), cc1 = Lit(c, n, lamps);
            if (Mathf.Max(ca1.maxColorComponent, Mathf.Max(cb1.maxColorComponent, cc1.maxColorComponent)) < Faint) return;
            v.Add(a); v.Add(b); v.Add(c);
            colors.Add(ca1); colors.Add(cb1); colors.Add(cc1);
        }

        static Color Lit(Vector3 p, Vector3 n, Lamp[] lamps)
        {
            Color sum = Color.black;
            foreach (var l in lamps)
            {
                var to = l.at - p;
                float k = 1f - to.sqrMagnitude / (l.radius * l.radius);
                if (k <= 0f) continue;
                float face = Mathf.Clamp01((Vector3.Dot(to.normalized, n) + 0.25f) / 1.25f);
                sum += l.color * (k * k * face * l.power);
            }
            float top = sum.maxColorComponent;
            if (top > MaxPower) sum *= MaxPower / top;
            sum.a = 1f;
            return sum;
        }

        static Mesh Save(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color32> c)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            if (c != null) mesh.SetColors(c);
            mesh.SetTriangles(Enumerable.Range(0, v.Count).ToArray(), 0);
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, MeshPath);
            return mesh;
        }

        internal static GameObject Show(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }
    }
}
