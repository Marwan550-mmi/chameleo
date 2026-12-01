using UnityEngine;

namespace Chameleo
{
    /// <summary>Caméléon de l'écran de sélection : attente vivante, joie quand un joueur le choisit, mise en avant et projecteur à sa couleur.</summary>
    public class MenuCharacter : MonoBehaviour
    {
        Animation anim;
        Light spot;
        bool selected;
        float baseScale = 1f, phase;
        public bool Selected => selected;

        void Start()
        {
            anim = GetComponentInChildren<Animation>();
            spot = GetComponentInChildren<Light>();
            baseScale = transform.localScale.x;
            phase = Random.value * 10f;
            if (anim && anim["Idle"] != null) { anim["Idle"].wrapMode = WrapMode.Loop; anim.Play("Idle"); }
        }

        public void SetSelected(bool on)
        {
            if (on == selected) return;
            selected = on;
            if (!on || !anim) return;
            string joy = anim["Happy"] != null ? "Happy" : anim["Wave"] != null ? "Wave" : null;
            if (joy == null) return;
            anim.CrossFade(joy, 0.15f);
            if (anim["Idle"] != null) anim.CrossFadeQueued("Idle", 0.3f);
            AudioManager.Play(Sfx.Success, transform.position, 0.5f);
        }

        void Update()
        {
            float target = baseScale * (selected ? 1.12f : 1f);
            float s = Mathf.Lerp(transform.localScale.x, target, Time.deltaTime * 6f);
            transform.localScale = Vector3.one * s;
            transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.5f + phase) * 14f, 0f);
            if (spot) spot.intensity = Mathf.Lerp(spot.intensity, selected ? 9f : 2.2f, Time.deltaTime * 4f);
        }
    }
}
