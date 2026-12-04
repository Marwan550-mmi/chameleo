using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>
    /// Éclat de couleur (décembre 2026) : secret facultatif, trois par map, dans un recoin hors du chemin principal. Les quatre maps
    /// en comptent douze ; chaque éclat trouvé est retenu d'une partie à l'autre (préférences du jeu, masque de 3 bits par scène).
    /// Trois sortes, pour donner envie de coopérer sans jamais bloquer la progression :
    /// libre (récompense de l'exploration), pris dans une gangue que seule la Force de Caléo brise, ou caché dans un bouton de fleur qui
    /// ne s'ouvre que si deux caméléons se tiennent en même temps sur les deux fleurs-plaques voisines.
    /// </summary>
    public class ColorShard : MonoBehaviour
    {
        public enum Seal { None, Stone, TwinFlowers }
        public const int PerMap = 3;
        const float PickupRadius = 1.15f, Hover = 1.1f;

        public Seal seal;
        [Range(0, PerMap - 1)] public int slot;
        public BreakableCrystal stone;
        public PressureFlower[] flowers = new PressureFlower[0];

        public static event Action<ColorShard, int> Collected;
        public static readonly List<ColorShard> All = new List<ColorShard>();

        public bool IsRevealed => seal != Seal.TwinFlowers || revealed;
        public bool IsSealed => seal == Seal.Stone && stone && !stone.IsBroken;
        public bool IsTaken { get; private set; }
        public bool WasFoundBefore { get; private set; }

        Transform gem, bud;
        Light glow;
        Material gemMaterial;
        bool revealed;
        float phase;

        static string Key(string scene) => "chameleo.eclats." + scene;
        static int Mask(string scene) { try { return PlayerPrefs.GetInt(Key(scene), 0); } catch { return 0; } }

        /// <summary>Éclats déjà trouvés dans cette scène (0 à 3).</summary>
        public static int FoundIn(string scene)
        {
            int m = Mask(scene), n = 0;
            for (int i = 0; i < PerMap; i++) if ((m & (1 << i)) != 0) n++;
            return n;
        }

        public static int FoundHere => FoundIn(SceneManager.GetActiveScene().name);
        public static int CountHere => All.Count;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            phase = slot * 1.7f;
            WasFoundBefore = (Mask(SceneManager.GetActiveScene().name) & (1 << slot)) != 0;
            BuildGem();
            if (seal == Seal.Stone && !stone && !WasFoundBefore) stone = BuildStone();
            if (seal == Seal.TwinFlowers)
            {
                bud = Part(PrimitiveType.Sphere, "Bouton_Fleur", new Vector3(0f, 0.35f, 0f), new Vector3(0.7f, 0.55f, 0.7f), new Color(0.55f, 0.32f, 0.72f)).transform;
                gem.gameObject.SetActive(false);
            }
        }

        void BuildGem()
        {
            var go = new GameObject("Eclat", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * Hover;
            go.transform.localScale = Vector3.one * 0.42f;
            go.GetComponent<MeshFilter>().sharedMesh = Octahedron();
            gemMaterial = new Material(MaterialLibrary.Lit(Color.white, 0.85f)) { name = "M_Eclat" };
            gemMaterial.EnableKeyword("_EMISSION");
            go.GetComponent<MeshRenderer>().sharedMaterial = gemMaterial;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gem = go.transform;
            glow = new GameObject("Lueur_Eclat").AddComponent<Light>();
            glow.transform.SetParent(gem, false);
            glow.type = LightType.Point;
            glow.range = 3.5f;
            glow.intensity = WasFoundBefore ? 0.3f : 1.4f;
            glow.shadows = LightShadows.None;
        }

        /// <summary>Gangue de roche veinée de cristal autour de l'éclat : solide, et seule la Force de Caléo la brise.</summary>
        BreakableCrystal BuildStone()
        {
            var root = new GameObject("Gangue") { layer = Layers.Gameplay };
            root.transform.SetParent(transform, false);
            root.transform.localPosition = Vector3.up * Hover;
            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.75f;
            var rock = Part(PrimitiveType.Sphere, "Roche", Vector3.zero, new Vector3(1.5f, 1.35f, 1.45f), new Color(0.47f, 0.43f, 0.4f));
            rock.transform.SetParent(root.transform, false);
            rock.transform.localRotation = Quaternion.Euler(12f, 35f, 8f);
            for (int i = 0; i < 3; i++)
            {
                var vein = Part(PrimitiveType.Cube, "Veine_" + i, Vector3.zero, new Vector3(0.12f, 1.2f, 0.12f), new Color(0.75f, 0.55f, 1f));
                vein.transform.SetParent(root.transform, false);
                vein.transform.localPosition = Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0f, 0.62f);
                vein.transform.localRotation = Quaternion.Euler(0f, i * 120f, 18f);
            }
            var crystal = root.AddComponent<BreakableCrystal>();
            crystal.mainCollider = col;
            crystal.color = new Color(0.8f, 0.6f, 1f);
            return crystal;
        }

        GameObject Part(PrimitiveType type, string name, Vector3 local, Vector3 scale, Color c)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Lit(c, 0.3f);
            return go;
        }

        void Update()
        {
            if (IsTaken || !gem) return;
            if (seal == Seal.TwinFlowers && !revealed && flowers.Length >= 2 && AllPressed()) Reveal();
            float t = Time.time + phase;
            gem.localPosition = Vector3.up * (Hover + Mathf.Sin(t * 2f) * 0.12f);
            gem.localRotation = Quaternion.Euler(0f, t * 70f, 0f);
            Color c = Color.HSVToRGB(Mathf.Repeat(t * 0.12f, 1f), WasFoundBefore ? 0.25f : 0.75f, 1f);   // déjà trouvé : un reflet pâle
            gemMaterial.SetColor("_BaseColor", c);
            gemMaterial.SetColor("_EmissionColor", c * (WasFoundBefore ? 0.3f : 1.2f));
            glow.color = c;
            if (!IsRevealed || IsSealed) return;
            foreach (var ch in ChameleonCharacter.All)
            {
                if (!ch || ch.IsRespawning) continue;
                Vector3 d = ch.Center - gem.position;
                if (d.magnitude < PickupRadius + 0.4f) { Take(ch); break; }
            }
        }

        bool AllPressed()
        {
            foreach (var f in flowers) if (!f || !f.IsPressed) return false;
            return true;
        }

        void Reveal()
        {
            revealed = true;
            if (bud) bud.gameObject.SetActive(false);
            gem.gameObject.SetActive(true);
            FxFactory.Burst(FxKind.Leaves, transform.position + Vector3.up * 0.4f, new Color(0.8f, 0.5f, 1f), 1.4f);
            FxFactory.Pulse(transform.position + Vector3.up * 0.05f, 3f, new Color(0.8f, 0.5f, 1f));
            AudioManager.Play(Sfx.Reveal, transform.position);
            foreach (var f in flowers) if (f) f.Bloom();
        }

        void Take(ChameleonCharacter by)
        {
            IsTaken = true;
            string scene = SceneManager.GetActiveScene().name;
            int mask = Mask(scene) | (1 << slot);
            try { PlayerPrefs.SetInt(Key(scene), mask); PlayerPrefs.Save(); } catch { /* préférences indisponibles : l'éclat compte pour cette partie */ }
            Vector3 p = gem.position;
            FxFactory.Burst(FxKind.Confetti, p, Color.white, 1.4f);
            FxFactory.Burst(FxKind.Sparkle, p, Color.HSVToRGB(Mathf.Repeat(Time.time * 0.12f, 1f), 0.7f, 1f), 1.6f);
            AudioManager.Play(Sfx.Ring, p);
            AudioManager.Play(Sfx.Success, p, 0.6f);
            foreach (var ch in ChameleonCharacter.All)                    // joie partagée de ceux qui sont là
                if (ch && Vector3.Distance(ch.Feet, transform.position) < 12f) ch.Visual.PlayOneShot("Happy", 1.1f);
            gem.gameObject.SetActive(false);
            Collected?.Invoke(this, FoundIn(scene));
        }

        static Mesh octahedron;

        /// <summary>Gemme facettée des éclats (reprise par la finale, où les éclats trouvés rejoignent la source).</summary>
        public static Mesh GemMesh => Octahedron();

        static Mesh Octahedron()
        {
            if (octahedron) return octahedron;
            var v = new[] { Vector3.up * 1.4f, Vector3.forward, Vector3.right, Vector3.back, Vector3.left, Vector3.down * 1.1f };
            int[] tris = { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1, 5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 1, 4 };
            var verts = new List<Vector3>();                              // faces plates : un sommet par face pour des facettes nettes
            var idx = new List<int>();
            for (int i = 0; i < tris.Length; i++) { verts.Add(v[tris[i]]); idx.Add(i); }
            octahedron = new Mesh { name = "Octaedre_Eclat" };
            octahedron.SetVertices(verts);
            octahedron.SetTriangles(idx, 0);
            octahedron.RecalculateNormals();
            octahedron.RecalculateBounds();
            return octahedron;
        }
    }
}
