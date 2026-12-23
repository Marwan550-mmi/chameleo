using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo.Level03
{
    /// <summary>
    /// Cocon de cristal du nid (palier 5). Verrouillé tant que la Lucioche veille ; quand elle est sonnée, la Force de Caléo l'ouvre.
    /// Dans chaque paire, un seul renferme la lumière qu'on lui a prise : l'autre est vide et la réveille.
    /// </summary>
    public class Cocoon : MonoBehaviour, IForceInteractable
    {
        const float OpenTime = 0.3f, CloseTime = 0.6f, StandClear = 1.7f;
        public Collider body;
        public NavMeshObstacle obstacle;
        public Transform shell;
        [Tooltip("Lumière prisonnière, visible seulement une fois le cocon ouvert")] public Transform heart;

        public bool Holds { get; set; }
        public bool IsOpen { get; private set; }
        /// <summary>La Lucioche est sonnée : le cocon peut céder.</summary>
        public bool Unlocked { get; set; }
        public event Action<Cocoon> Opened;
        Vector3 fullScale = Vector3.one;
        Renderer[] parts = new Renderer[0];

        public bool IsForceAvailable => !IsOpen;
        public Vector3 ClosestPoint(Vector3 from) => body ? body.ClosestPoint(from) : transform.position;
        void OnEnable() => Registry<IForceInteractable>.Add(this);
        void OnDisable() => Registry<IForceInteractable>.Remove(this);

        void Awake()
        {
            if (shell) { fullScale = shell.localScale; parts = shell.GetComponentsInChildren<Renderer>(); }
            if (heart) heart.gameObject.SetActive(false);
        }

        public void Glow(Color c) { foreach (var r in parts) MaterialLibrary.SetEmission(r, c); }

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (IsOpen) return false;
            if (by.Id != CharacterId.Caleo) { CaleaGuide.Say("trop-lourd", GameText.TooHeavy, GuideKind.Tip, by, 15f); return false; }
            if (!Unlocked)
            {
                AudioManager.Play(Sfx.ShieldBlock, transform.position, 0.6f);        // le cristal repousse le coup : pas maintenant
                FxFactory.Burst(FxKind.ShieldPop, transform.position + Vector3.up, new Color(1f, 0.8f, 0.4f), 0.8f);
                return false;
            }
            Open();
            return true;
        }

        void Open()
        {
            IsOpen = true;
            if (body) body.enabled = false;
            if (obstacle) obstacle.enabled = false;
            AudioManager.Play(Sfx.Crumble, transform.position);
            FxFactory.Burst(FxKind.Sparkle, transform.position + Vector3.up, Holds ? new Color(1f, 0.85f, 0.45f) : new Color(0.6f, 0.55f, 0.5f), 2f);
            StopAllCoroutines();
            StartCoroutine(Scale(fullScale, new Vector3(fullScale.x * 1.2f, 0.02f, fullScale.z * 1.2f), OpenTime, true));
            if (Holds && heart) heart.gameObject.SetActive(true);
            Opened?.Invoke(this);
        }

        /// <summary>Un cocon vide se reforme avant l'essai suivant (jamais sur les pieds de quelqu'un).</summary>
        public void CloseWhenClear() { if (IsOpen && isActiveAndEnabled) StartCoroutine(Close()); }

        IEnumerator Close()
        {
            while (Occupied()) yield return new WaitForSeconds(0.4f);
            yield return Scale(new Vector3(fullScale.x, 0.02f, fullScale.z), fullScale, CloseTime, false);
            if (body) body.enabled = true;
            if (obstacle) obstacle.enabled = true;
            IsOpen = false;
        }

        bool Occupied()
        {
            foreach (var c in ChameleonCharacter.All)
            {
                Vector3 d = c.Feet - transform.position;
                d.y = 0f;
                if (d.magnitude < StandClear) return true;
            }
            return false;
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
    }
}
