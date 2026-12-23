using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Fleur-plaque (décembre 2026) : un large pétale posé au sol qui s'enfonce et s'illumine quand un caméléon s'y tient. Deux fleurs
    /// voisines ouvrent ensemble le bouton qui cache un éclat de couleur (<see cref="ColorShard"/>) : il faut être deux au même moment.
    /// Sans collision ; détection par la position des pieds.
    /// </summary>
    public class PressureFlower : MonoBehaviour
    {
        const float Radius = 0.85f, Height = 0.7f, CallEvery = 1.1f;
        public Color color = new Color(0.8f, 0.5f, 1f);

        public bool IsPressed { get; private set; }
        public ChameleonCharacter Presser { get; private set; }
        /// <summary>L'autre fleur est tenue, celle-ci manque : elle bat et envoie des ondes jusqu'à ce que quelqu'un s'y pose.</summary>
        public bool Calls { get; set; }
        float nextCall;

        Transform pad, heart;
        Material heartMaterial;
        float glow;
        bool bloomed;

        void Start()
        {
            pad = Part(PrimitiveType.Cylinder, "Petale", new Vector3(0f, 0.03f, 0f), new Vector3(1.5f, 0.03f, 1.5f), Color.Lerp(color, Color.white, 0.45f)).transform;
            for (int i = 0; i < 5; i++)
            {
                var petal = Part(PrimitiveType.Sphere, "Lobe_" + i, Quaternion.Euler(0f, i * 72f, 0f) * new Vector3(0f, 0.05f, 0.62f), new Vector3(0.55f, 0.06f, 0.75f), color);
                petal.transform.localRotation = Quaternion.Euler(0f, i * 72f, 0f);
            }
            var h = Part(PrimitiveType.Sphere, "Coeur", new Vector3(0f, 0.09f, 0f), new Vector3(0.42f, 0.12f, 0.42f), new Color(1f, 0.85f, 0.4f));
            heart = h.transform;
            heartMaterial = new Material(MaterialLibrary.Lit(new Color(1f, 0.85f, 0.4f), 0.4f)) { name = "M_Coeur_Fleur" };
            heartMaterial.EnableKeyword("_EMISSION");
            h.GetComponent<Renderer>().sharedMaterial = heartMaterial;
        }

        GameObject Part(PrimitiveType type, string name, Vector3 local, Vector3 scale, Color c)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Lit(c, 0.25f);
            return go;
        }

        void Update()
        {
            ChameleonCharacter on = null;
            foreach (var ch in ChameleonCharacter.All)
            {
                if (!ch || ch.IsRespawning) continue;
                Vector3 d = ch.Feet - transform.position;
                if (Mathf.Abs(d.y) < Height && new Vector2(d.x, d.z).magnitude < Radius * transform.lossyScale.x) { on = ch; break; }
            }
            if (on && !IsPressed) AudioManager.Play(Sfx.Plate, transform.position, 0.5f);
            IsPressed = on;
            Presser = on;
            if (!pad) return;
            glow = Mathf.MoveTowards(glow, IsPressed || bloomed ? 1f : 0f, Time.deltaTime * 4f);
            heartMaterial.SetColor("_EmissionColor", new Color(1f, 0.8f, 0.35f) * (glow * 1.6f));
            pad.localPosition = new Vector3(0f, IsPressed ? 0f : 0.03f, 0f);
            bool calling = Calls && !IsPressed && !bloomed;
            float beat = calling ? 0.5f + 0.5f * Mathf.Sin(Time.time * 6f) : 0f;
            if (calling) heartMaterial.SetColor("_EmissionColor", new Color(1f, 0.8f, 0.35f) * (0.5f + 1.3f * beat));
            heart.localScale = new Vector3(0.42f, 0.12f, 0.42f) * (1f + 0.15f * glow + 0.4f * beat);
            if (!calling || Time.time < nextCall) return;
            nextCall = Time.time + CallEvery;
            FxFactory.Pulse(transform.position + Vector3.up * 0.06f, 1.7f * transform.lossyScale.x, new Color(1f, 0.85f, 0.45f));
        }

        /// <summary>Les deux fleurs ont été tenues ensemble : elles restent épanouies.</summary>
        public void Bloom() => bloomed = true;
    }
}
