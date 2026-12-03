using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>Indice générique révélable par Caléane (fait briller des objets, en affiche d'autres).</summary>
    public class RevealHint : MonoBehaviour, IRevealable
    {
        public int priority;
        [Tooltip("Niveau d'aide auquel cet indice est proposé (0 = toujours)")] public int requiredLevel;
        public HintDirector director;
        public Renderer[] glowRenderers = new Renderer[0];
        public GameObject[] showWhileRevealed = new GameObject[0];
        public Color color = new Color(0.8f, 0.6f, 1f);
        public string caption;
        float until;
        ParticleSystem sparkles;
        Light glowLight;

        public Vector3 RevealPosition => transform.position;
        public int RevealPriority => priority;
        public bool IsRevealed => Time.time < until;
        public int RevealCount { get; private set; }

        public bool IsRevealRelevant
        {
            get
            {
                if (!isActiveAndEnabled) return false;
                if (!director || requiredLevel == 0) return director == null || !director.Solved;
                return !director.Solved && director.CurrentLevel == requiredLevel;
            }
        }

        void OnEnable() => Registry<IRevealable>.Add(this);
        void OnDisable() => Registry<IRevealable>.Remove(this);

        void Start()
        {
            foreach (var g in showWhileRevealed) if (g) g.SetActive(false);
        }

        public void Reveal(float duration, ChameleonCharacter by)
        {
            until = Time.time + duration;
            RevealCount++;
            foreach (var g in showWhileRevealed) if (g) g.SetActive(true);
            if (!sparkles) sparkles = FxFactory.CreateLoop(FxKind.Sparkle, transform, color);
            if (!glowLight)                                              // une lueur posée sur l'indice : visible même dans le noir
            {
                glowLight = new GameObject("Lueur_Revelation", typeof(Light)).GetComponent<Light>();
                glowLight.transform.SetParent(transform, false);
                glowLight.type = LightType.Point;
                glowLight.range = 5f;
                glowLight.shadows = LightShadows.None;
            }
            glowLight.color = color;
            glowLight.enabled = true;
            sparkles.Play();
            if (!string.IsNullOrEmpty(caption)) CaleaGuide.Say("revele:" + caption, caption, GuideKind.Hint, null, 25f);   // Caléa commente ce que Caléane révèle
            if (director) director.OnHintRevealed(this);
        }

        void Update()
        {
            bool on = IsRevealed;
            float pulse = on ? 1.5f + Mathf.Sin(Time.time * 6f) * 0.8f : 0f;
            foreach (var r in glowRenderers) if (r) MaterialLibrary.SetEmission(r, color * pulse);
            if (on && glowLight) glowLight.intensity = 1.2f + pulse * 0.8f;
            if (on) return;
            foreach (var g in showWhileRevealed) if (g && g.activeSelf) g.SetActive(false);
            if (sparkles && sparkles.isPlaying) sparkles.Stop();
            if (glowLight) glowLight.enabled = false;
        }
    }
}
