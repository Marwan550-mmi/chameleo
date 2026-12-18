using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Caméléon de l'écran de sélection : attente vivante (respiration, léger balancement), joie quand un joueur le choisit,
    /// mise en avant (échelle, projecteur à sa couleur) et retrait quand sa place est réservée par un téléphone déconnecté.
    /// </summary>
    public class MenuCharacter : MonoBehaviour
    {
        Animation anim;
        Light spot;
        bool selected, dimmed;
        float baseScale = 1f, phase, baseSpot = 2.2f;
        public bool Selected => selected;
        /// <summary>Taille voulue par la mise en scène de la page (accueil : groupe à droite ; sélection : carrousel).</summary>
        public float layoutScale = 1f;
        float shownLayout = 1f;
        Renderer plinth;
        bool plinthOn = true;

        void Start()
        {
            anim = GetComponentInChildren<Animation>();
            spot = GetComponentInChildren<Light>();
            baseScale = transform.localScale.x;
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
                if (mf.transform.parent == transform && mf.sharedMesh && mf.sharedMesh.name.StartsWith("Cylinder")) plinth = mf.GetComponent<Renderer>();
            phase = Random.value * 10f;
            if (anim && anim["Idle"] != null) { anim["Idle"].wrapMode = WrapMode.Loop; anim.Play("Idle"); }
        }

        public void SetSelected(bool on)
        {
            if (on == selected) return;
            selected = on;
            if (on) Celebrate();
        }

        /// <summary>Place réservée mais joueur absent : le caméléon reste visible, en retrait.</summary>
        public void SetDimmed(bool on) => dimmed = on;

        /// <summary>Socle coloré visible ou non (les nouvelles pages posent les caméléons au sol, sans disque).</summary>
        public void SetPlinth(bool on) => plinthOn = on;

        /// <summary>Réaction de joie (sélection, confirmation).</summary>
        public void Celebrate()
        {
            AudioManager.PlayUI(Sfx.UiJoin, 0.8f);
            if (!anim) return;
            string joy = anim["Happy"] != null ? "Happy" : anim["Wave"] != null ? "Wave" : null;
            if (joy == null) return;
            anim.CrossFade(joy, 0.15f);
            if (anim["Idle"] != null) anim.CrossFadeQueued("Idle", 0.3f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (plinth && plinth.enabled != plinthOn) plinth.enabled = plinthOn;
            shownLayout = Mathf.Lerp(shownLayout, layoutScale, dt * 6f);
            float target = baseScale * shownLayout * (selected ? 1.08f : dimmed ? 0.94f : 1f);
            float s = Mathf.Lerp(transform.localScale.x, target, dt * 8f);
            transform.localScale = Vector3.one * s;
            float sway = UIMotion.Reduced ? 0f : Mathf.Sin(Time.unscaledTime * 0.5f + phase) * (selected ? 8f : 14f);
            transform.localRotation = Quaternion.Euler(0f, sway, 0f);
            if (spot) spot.intensity = Mathf.Lerp(spot.intensity, selected ? 9f : dimmed ? 0.6f : baseSpot, dt * 4f);
        }
    }
}
