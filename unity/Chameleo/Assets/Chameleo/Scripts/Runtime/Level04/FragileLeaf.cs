using System.Collections;
using UnityEngine;

namespace Chameleo.Level04
{
    /// <summary>Feuille fanée (map 4, palier 1) : jaune-brun, elle frémit quand on approche et bascule sous le poids d'un caméléon,
    /// qui tombe ; elle se redresse ensuite. Caléa la signale (« ! »), les bots l'évitent (UnsafeGround).</summary>
    public class FragileLeaf : MonoBehaviour
    {
        public Collider surface;
        public Transform visual;
        public float delay = 0.3f, downTime = 3f, tilt = 75f;
        float pressedSince = -1f;
        bool dropped;
        Quaternion rest;

        // code couleur stable (tests joueurs de décembre 2026 : les feuilles aux quatre couleurs des caméléons laissaient croire qu'il
        // fallait une couleur par personnage) : vert franc = feuille qui tient ; jaune-brun fané = feuille qui cède, et qui frémit
        // quand on s'en approche. Le rouge reste réservé aux dangers révélés par Caléa, le doré aux pistes de Caléane.
        public static readonly Color Healthy = new Color(0.27f, 0.64f, 0.22f), Withered = new Color(0.8f, 0.6f, 0.3f);
        const float ShiverDistance = 3.2f, ShiverAngle = 4f, ShiverSpeed = 9f;

        /// <summary>Teinte les faces colorées d'une feuille (pas le dessous), sur des copies de ses matériaux.</summary>
        public static void Paint(Renderer r, Color color)
        {
            if (!r) return;
            foreach (var m in r.materials)
            {
                if (!m || !m.name.StartsWith("M_Feuille_") || m.name.Contains("Dessous")) continue;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
                if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            }
        }

        void Start()
        {
            if (!visual) return;
            rest = visual.localRotation;
            Paint(visual.GetComponent<Renderer>(), Withered);
        }

        void Update()
        {
            if (dropped || !surface) return;
            bool on = false, close = false;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.Motor.IsGrounded && c.Motor.GroundCollider == surface) { on = true; break; }
                Vector3 d = c.Feet - surface.bounds.center;
                d.y = 0f;
                if (d.magnitude < ShiverDistance) close = true;
            }
            // une feuille fanée frémit à l'approche : on peut deviner qu'elle ne tiendra pas en l'observant
            if (visual && !on) visual.localRotation = close && !UIMotion.Reduced ? rest * Quaternion.Euler(Mathf.Sin(Time.time * ShiverSpeed) * ShiverAngle, 0f, 0f) : rest;
            if (!on) { pressedSince = -1f; return; }
            if (pressedSince < 0f) pressedSince = Time.time;
            if (Time.time - pressedSince > delay) StartCoroutine(Drop());
        }

        IEnumerator Drop()
        {
            dropped = true;
            surface.enabled = false;
            AudioManager.Play(Sfx.Fall, transform.position, 0.7f);
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                if (visual) visual.localRotation = rest * Quaternion.Euler(tilt * t / 0.25f, 0f, 0f);
                yield return null;
            }
            yield return new WaitForSeconds(downTime);
            if (visual) visual.localRotation = rest;
            surface.enabled = true;
            pressedSince = -1f;
            dropped = false;
        }
    }
}
