using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo.Level03
{
    /// <summary>
    /// Gangue de roche (palier 1) : rien ne dit de l'extérieur ce qu'elle renferme. Caléo la brise ; la bonne livre la dalle du pont,
    /// une mauvaise ne contient que de la poussière et se reforme un peu plus tard.
    /// </summary>
    public class Gangue : MonoBehaviour, IForceInteractable
    {
        const float ReformAfter = 7f, GrowTime = 0.6f, ClearRadius = 1.9f, BreakTime = 0.25f;
        public Collider body;
        public NavMeshObstacle obstacle;
        public Transform shell;
        [Tooltip("Dalle cachée dessous")] public PressurePlate plate;

        /// <summary>Elle abrite la dalle du pont (tiré au sort à chaque partie).</summary>
        public bool Holds { get; set; }
        public bool IsOpen { get; private set; }
        public event Action<Gangue> Opened;
        Vector3 fullScale = Vector3.one;
        Renderer[] parts = new Renderer[0];

        public bool IsForceAvailable => !IsOpen;
        public Vector3 ClosestPoint(Vector3 from) => body ? body.ClosestPoint(from) : transform.position;
        void OnEnable() => Registry<IForceInteractable>.Add(this);
        void OnDisable() => Registry<IForceInteractable>.Remove(this);

        void Awake()
        {
            if (shell) { fullScale = shell.localScale; parts = shell.GetComponentsInChildren<Renderer>(); }
            if (plate) plate.gameObject.SetActive(false);
        }

        public void Glow(Color c) { foreach (var r in parts) MaterialLibrary.SetEmission(r, c); }

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (IsOpen) return false;
            if (by.Id != CharacterId.Caleo) { CaleaGuide.Say("trop-lourd", GameText.TooHeavy, GuideKind.Tip, by, 15f); return false; }
            Open(true);
            return true;
        }

        public void Open(bool show)
        {
            if (IsOpen) return;
            IsOpen = true;
            if (body) body.enabled = false;
            if (obstacle) obstacle.enabled = false;
            if (Holds && plate) plate.gameObject.SetActive(true);
            StopAllCoroutines();
            if (show && isActiveAndEnabled)
            {
                AudioManager.Play(Holds ? Sfx.Ring : Sfx.Crumble, transform.position);
                FxFactory.Burst(FxKind.Dust, transform.position + Vector3.up * 0.8f, new Color(0.62f, 0.68f, 0.8f), 2f);
                if (Holds) FxFactory.Burst(FxKind.Sparkle, transform.position + Vector3.up, new Color(1f, 0.93f, 0.7f), 1.8f);
                StartCoroutine(Scale(fullScale, new Vector3(fullScale.x * 1.25f, 0f, fullScale.z * 1.25f), BreakTime, true));
                if (!Holds) StartCoroutine(Reform());
            }
            else if (shell) shell.gameObject.SetActive(false);
            Opened?.Invoke(this);
        }

        IEnumerator Scale(Vector3 from, Vector3 to, float time, bool hide)
        {
            if (!shell) yield break;
            shell.gameObject.SetActive(true);
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                shell.localScale = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time));
                yield return null;
            }
            shell.localScale = to;
            if (hide) shell.gameObject.SetActive(false);
        }

        IEnumerator Reform()
        {
            yield return new WaitForSeconds(ReformAfter);
            while (SomeoneInside()) yield return new WaitForSeconds(0.5f);       // jamais sur les pieds de quelqu'un
            yield return Scale(new Vector3(fullScale.x, 0.02f, fullScale.z), fullScale, GrowTime, false);
            if (body) body.enabled = true;
            if (obstacle) obstacle.enabled = true;
            IsOpen = false;
        }

        bool SomeoneInside()
        {
            foreach (var c in ChameleonCharacter.All)
            {
                Vector3 d = c.Feet - transform.position;
                d.y = 0f;
                if (d.magnitude < ClearRadius) return true;
            }
            return false;
        }
    }
}
