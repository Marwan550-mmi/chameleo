using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>
    /// Marques lumineuses laissées par un pouvoir, le temps de son effet :
    /// « contour » (Vigilance de Caléa) : anneau pulsé au sol et colonne de lumière autour d'un danger repéré ;
    /// « lien » (Révélation de Caléane) : arc lumineux qui relie Caléane à ce qu'elle vient de révéler, parcouru d'une étincelle.
    /// Tout s'efface en douceur à la fin ; aucun texte (télé uniquement, rien sur les téléphones).
    /// </summary>
    public class PowerMark : MonoBehaviour
    {
        const int ArcPoints = 20;
        const float FadeTime = 0.6f;

        Material[] materials = new Material[0];
        LineRenderer line;
        Transform spark;
        Vector3 from, to;
        Color color;
        float life, age;
        bool isLink;

        public static int Count { get; private set; }

        /// <summary>Danger repéré : anneau et colonne de lumière autour de <paramref name="position"/>.</summary>
        public static PowerMark Outline(Vector3 position, float radius, Color color, float duration)
        {
            var go = new GameObject("Marque_Danger");
            go.transform.position = position;
            var mark = go.AddComponent<PowerMark>();
            var ring = new GameObject("Contour", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = Vector3.up * 0.08f;
            ring.transform.localScale = Vector3.one * radius;
            ring.GetComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.86f, 1f, 48);
            var column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            column.name = "Colonne";
            Destroy(column.GetComponent<Collider>());
            column.transform.SetParent(go.transform, false);
            column.transform.localPosition = Vector3.up * 1.4f;
            column.transform.localScale = new Vector3(radius * 1.7f, 1.4f, radius * 1.7f);
            mark.Init(color, duration, ring.GetComponent<Renderer>(), column.GetComponent<Renderer>());
            return mark;
        }

        /// <summary>Révélation : arc lumineux de <paramref name="start"/> vers <paramref name="end"/>, parcouru d'une étincelle.</summary>
        public static PowerMark Link(Vector3 start, Vector3 end, Color color, float duration)
        {
            var go = new GameObject("Lien_Revelation");
            go.transform.position = start;
            var mark = go.AddComponent<PowerMark>();
            mark.isLink = true;
            mark.from = start;
            mark.to = end;
            mark.line = go.AddComponent<LineRenderer>();
            mark.line.positionCount = ArcPoints;
            mark.line.useWorldSpace = true;
            mark.line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.5f, 0.12f), new Keyframe(1f, 0.05f));
            mark.line.shadowCastingMode = ShadowCastingMode.Off;
            mark.line.numCapVertices = 4;
            var spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spark.name = "Etincelle";
            Destroy(spark.GetComponent<Collider>());
            spark.transform.SetParent(go.transform, false);
            spark.transform.localScale = Vector3.one * 0.22f;
            mark.spark = spark.transform;
            mark.Init(color, duration, mark.line, spark.GetComponent<Renderer>());
            return mark;
        }

        void Init(Color c, float duration, params Renderer[] parts)
        {
            color = c;
            life = Mathf.Max(0.5f, duration);
            materials = new Material[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                materials[i] = new Material(MaterialLibrary.Unlit(c));
                MaterialLibrary.MakeTransparent(materials[i], true);
                parts[i].sharedMaterial = materials[i];
                parts[i].shadowCastingMode = ShadowCastingMode.Off;
            }
            Count++;
            Apply(0f);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= life) { Destroy(gameObject); return; }
            Apply(age);
        }

        void Apply(float t)
        {
            float fadeIn = Mathf.Clamp01(t / 0.25f), fadeOut = Mathf.Clamp01((life - t) / FadeTime);
            float alpha = fadeIn * fadeOut * (0.75f + 0.25f * Mathf.Sin(t * 7f));
            for (int i = 0; i < materials.Length; i++)
            {
                float a = isLink || i == 0 ? alpha : alpha * 0.22f;              // la colonne reste plus discrète que le contour
                materials[i].color = new Color(color.r, color.g, color.b, a);
            }
            if (!isLink) return;
            float height = Mathf.Clamp(Vector3.Distance(from, to) * 0.25f, 0.8f, 2.5f);
            for (int i = 0; i < ArcPoints; i++) line.SetPosition(i, Arc(i / (ArcPoints - 1f), height));
            spark.position = Arc(Mathf.Repeat(t * 0.9f, 1f), height);              // l'étincelle va de Caléane vers l'indice
        }

        Vector3 Arc(float k, float height) => Vector3.Lerp(from, to, k) + Vector3.up * (4f * height * k * (1f - k));

        void OnDestroy()
        {
            foreach (var m in materials) if (m) Destroy(m);
        }
    }
}
