using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Chameleo
{
    /// <summary>Courbes d'animation : sorties douces pour les apparitions, rebond léger pour les validations.</summary>
    public enum Ease { Linear, OutCubic, InCubic, InOutCubic, OutQuint, OutBack, OutSine }

    /// <summary>
    /// Moteur d'animation de l'interface (léger, sans dépendance) : fondus, déplacements, échelles et couleurs en temps réel
    /// (fonctionne aussi en pause). Une nouvelle animation sur le même objet et le même canal remplace la précédente :
    /// les transitions sont interruptibles et ne s'empilent jamais. Les animations réduites (Paramètres) raccourcissent tout
    /// et suppriment rebonds et pulsations.
    /// </summary>
    public sealed class UIMotion : MonoBehaviour
    {
        sealed class Tween
        {
            public Object owner;
            public string channel;
            public float delay, duration, time;
            public Ease ease;
            public Action<float> apply;
            public Action done;
            public bool dead;
        }

        static UIMotion runner;
        static readonly List<Tween> tweens = new List<Tween>();
        public static int ActiveCount => tweens.Count;
        public static bool Reduced => UISettings.ReducedMotion;

        static void Ensure()
        {
            if (runner) return;
            var go = new GameObject("UIMotion");
            DontDestroyOnLoad(go);
            runner = go.AddComponent<UIMotion>();
        }

        /// <summary>Anime une valeur de 0 à 1 (après courbe) sur une durée ; remplace l'animation du même canal sur cet objet.</summary>
        public static void Run(Object owner, string channel, float duration, Ease ease, Action<float> apply, float delay = 0f, Action done = null)
        {
            if (!owner || apply == null) return;
            Kill(owner, channel);
            if (Reduced)
            {
                duration *= 0.45f;
                delay *= 0.5f;
                if (ease == Ease.OutBack) ease = Ease.OutCubic;
            }
            if (!Application.isPlaying || (duration <= 0f && delay <= 0f))
            {
                apply(1f);
                done?.Invoke();
                return;
            }
            Ensure();
            tweens.Add(new Tween { owner = owner, channel = channel, duration = duration, delay = delay, ease = ease, apply = apply, done = done });
        }

        public static void Kill(Object owner, string channel = null)
        {
            foreach (var t in tweens)
                if (t.owner == owner && (channel == null || t.channel == channel)) t.dead = true;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            int count = tweens.Count;                  // les animations lancées pendant la boucle démarrent à l'image suivante
            for (int i = 0; i < count; i++)
            {
                var t = tweens[i];
                if (t.dead) continue;
                if (!t.owner) { t.dead = true; continue; }
                if (t.delay > 0f) { t.delay -= dt; if (t.delay > 0f) continue; }
                t.time += dt;
                float k = t.duration <= 0f ? 1f : Mathf.Clamp01(t.time / t.duration);
                t.apply(Evaluate(t.ease, k));
                if (k < 1f) continue;
                t.dead = true;
                t.done?.Invoke();
            }
            tweens.RemoveAll(t => t.dead);
        }

        public static float Evaluate(Ease ease, float k)
        {
            switch (ease)
            {
                case Ease.OutCubic: return 1f - Mathf.Pow(1f - k, 3f);
                case Ease.InCubic: return k * k * k;
                case Ease.InOutCubic: return k < 0.5f ? 4f * k * k * k : 1f - Mathf.Pow(-2f * k + 2f, 3f) / 2f;
                case Ease.OutQuint: return 1f - Mathf.Pow(1f - k, 5f);
                case Ease.OutSine: return Mathf.Sin(k * Mathf.PI * 0.5f);
                case Ease.OutBack:
                    const float c1 = 1.55f, c3 = c1 + 1f;
                    return 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
                default: return k;
            }
        }

        // ------------------------------------------------------------------ raccourcis

        public static void Fade(CanvasGroup g, float to, float duration, Ease ease = Ease.OutCubic, float delay = 0f, Action done = null)
        {
            if (!g) return;
            float from = g.alpha;
            Run(g, "alpha", duration, ease, k => g.alpha = Mathf.LerpUnclamped(from, to, k), delay, done);
        }

        public static void Scale(Transform t, float to, float duration, Ease ease = Ease.OutCubic, float delay = 0f, Action done = null)
        {
            if (!t) return;
            float from = t.localScale.x;
            Run(t, "scale", duration, ease, k => t.localScale = Vector3.one * Mathf.LerpUnclamped(from, to, k), delay, done);
        }

        public static void Move(RectTransform r, Vector2 to, float duration, Ease ease = Ease.OutCubic, float delay = 0f, Action done = null)
        {
            if (!r) return;
            var from = r.anchoredPosition;
            Run(r, "move", duration, ease, k => r.anchoredPosition = Vector2.LerpUnclamped(from, to, k), delay, done);
        }

        public static void Tint(Graphic g, Color to, float duration, Ease ease = Ease.OutCubic, float delay = 0f)
        {
            if (!g) return;
            var from = g.color;
            Run(g, "color", duration, ease, k => g.color = Color.LerpUnclamped(from, to, k), delay);
        }

        /// <summary>Apparition « pop » : de l'échelle <paramref name="from"/> à 1 avec un léger rebond.</summary>
        public static void Pop(Transform t, float from = 0.7f, float duration = 0.34f, float delay = 0f)
        {
            if (!t) return;
            if (Reduced) { t.localScale = Vector3.one; return; }
            t.localScale = Vector3.one * from;
            Scale(t, 1f, duration, Ease.OutBack, delay);
        }

        /// <summary>Petite impulsion d'échelle (retour d'appui, validation).</summary>
        public static void Punch(Transform t, float amount = 0.08f, float duration = 0.26f)
        {
            if (!t || Reduced) return;
            var baseScale = Vector3.one;
            Run(t, "scale", duration, Ease.Linear, k => t.localScale = baseScale * (1f + amount * Mathf.Sin(k * Mathf.PI)));
        }

        /// <summary>Entrée d'un panneau : fondu et glissement depuis un décalage.</summary>
        public static void Enter(CanvasGroup g, Vector2 offset, float duration = UITheme.Base, float delay = 0f) =>
            Enter(g, offset, ((RectTransform)g.transform).anchoredPosition, duration, delay);

        /// <summary>Entrée vers une position de repos connue : une sortie interrompue ne décale jamais l'élément.</summary>
        public static void Enter(CanvasGroup g, Vector2 offset, Vector2 home, float duration = UITheme.Base, float delay = 0f)
        {
            if (!g) return;
            var r = (RectTransform)g.transform;
            g.alpha = 0f;
            r.anchoredPosition = home + offset;
            Fade(g, 1f, duration, Ease.OutCubic, delay);
            Move(r, home, duration * 1.15f, Ease.OutQuint, delay);
        }

        /// <summary>Sortie d'un panneau : plus courte et plus discrète que l'entrée.</summary>
        public static void Exit(CanvasGroup g, Vector2 offset, float duration = UITheme.Fast, Action done = null) =>
            Exit(g, offset, ((RectTransform)g.transform).anchoredPosition, duration, done);

        public static void Exit(CanvasGroup g, Vector2 offset, Vector2 home, float duration = UITheme.Fast, Action done = null)
        {
            if (!g) return;
            var r = (RectTransform)g.transform;
            Fade(g, 0f, duration, Ease.InCubic, 0f, () => { r.anchoredPosition = home; done?.Invoke(); });
            Move(r, home + offset, duration, Ease.InCubic);
        }
    }
}
