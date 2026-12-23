using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Langage visuel de la map 4 : un mécanisme respire dans la couleur du caméléon dont il attend le pouvoir, et s'éteint une fois
    /// résolu. Aucune instance de matériau : tout passe par des blocs de propriétés.
    /// </summary>
    public static class Cue
    {
        public static readonly Color Caleo = new Color(1f, 0.5f, 0.12f), Calea = new Color(0.25f, 0.55f, 1f),
                                     Caleon = new Color(0.3f, 0.9f, 0.35f), Caleane = new Color(0.7f, 0.42f, 1f),
                                     Danger = new Color(1f, 0.16f, 0.1f), Venom = new Color(0.55f, 0.95f, 0.12f);
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), RevealId = Shader.PropertyToID("_Reveal");
        static MaterialPropertyBlock block;

        public static Color Of(CharacterId id)
        {
            switch (id)
            {
                case CharacterId.Caleo: return Caleo;
                case CharacterId.Calea: return Calea;
                case CharacterId.Caleon: return Caleon;
                default: return Caleane;
            }
        }

        public static float Breath(float speed = 2.6f) => 0.5f + 0.5f * Mathf.Sin(Time.time * speed);

        public static void Glow(IReadOnlyList<Renderer> renderers, Color color)
        {
            foreach (var r in renderers)
            {
                if (!Open(r)) continue;
                block.SetColor(EmissionId, color);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>Avancée d'une nappe d'eau le long de son lit (0 : à sec, 1 : partout).</summary>
        public static void Flow(IReadOnlyList<Renderer> renderers, float reveal) => Value(renderers, RevealId, reveal);

        public static void Value(IReadOnlyList<Renderer> renderers, int property, float value)
        {
            foreach (var r in renderers)
            {
                if (!Open(r)) continue;
                block.SetFloat(property, value);
                r.SetPropertyBlock(block);
            }
        }

        static bool Open(Renderer r)
        {
            if (!r) return false;
            block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return true;
        }

        public static void Show(IReadOnlyList<Renderer> renderers, bool on)
        {
            foreach (var r in renderers) if (r && r.enabled != on) r.enabled = on;
        }

        public static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        /// <summary>Dépassement élastique : une pousse qui jaillit puis se pose (0 → 1).</summary>
        public static float Pop(float t)
        {
            const float Overshoot = 1.5f;
            t = Mathf.Clamp01(t) - 1f;
            return 1f + (Overshoot + 1f) * t * t * t + Overshoot * t * t;
        }

        public static IEnumerator Over(float seconds, Action<float> step)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) { step(t / seconds); yield return null; }
            step(1f);
        }

        public static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>Vrai si chacun est là, debout, et passe le test.</summary>
        public static bool Everyone(Func<ChameleonCharacter, bool> test)
        {
            int n = 0;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c) continue;
                if (c.IsRespawning || !test(c)) return false;
                n++;
            }
            return n > 0;
        }

        public static void Buzz(PhoneFeedback.Strength strength, string kind = PhoneFeedback.Info)
        {
            foreach (var c in ChameleonCharacter.All) PhoneFeedback.Send(c, strength, "", kind, true);
        }
    }
}
