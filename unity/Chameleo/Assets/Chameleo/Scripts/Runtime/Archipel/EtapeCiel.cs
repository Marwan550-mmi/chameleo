using System;
using System.Collections;
using System.Collections.Generic;
using Chameleo.Canopee;
using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>
    /// Étape de l'archipel des vents : porte les caméléons sur des rubans de vent, ramène ceux qui tombent sur l'île en cours, et fait
    /// reculer l'orage à chaque réussite.
    /// </summary>
    public abstract class EtapeCiel : PuzzleZone, IStateOwner
    {
        protected static readonly Color Wind = new Color(1f, 0.93f, 0.72f);
        readonly HashSet<ChameleonCharacter> flying = new HashSet<ChameleonCharacter>();

        public bool IsFlying(ChameleonCharacter c) => flying.Contains(c);
        protected bool AnyoneFlying => flying.Count > 0;

        /// <summary>Emporte un caméléon le long d'un chemin d'air ; sa main lui est rendue à l'arrivée.</summary>
        protected bool Fly(ChameleonCharacter c, Vector3[] path, float seconds, Action<ChameleonCharacter> landed = null)
        {
            if (!c || flying.Contains(c) || !c.TrySetState(CharacterState.Scripted, this)) return false;
            flying.Add(c);
            StartCoroutine(Carry(c, path, seconds, landed));
            return true;
        }

        IEnumerator Carry(ChameleonCharacter c, Vector3[] path, float seconds, Action<ChameleonCharacter> landed)
        {
            AudioManager.Play(Sfx.Launch, c.Feet, 0.7f);
            PhoneFeedback.Send(c, PhoneFeedback.Strength.Light, "");
            float nextSpark = 0f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (!flying.Contains(c)) yield break;                            // repris par autre chose (chute, fin de partie)
                float k = t / seconds;
                k = k * k * (3f - 2f * k) * 0.35f + k * 0.65f;                     // part et se pose en douceur
                Vector3 p = Courbe.At(path, k), ahead = Courbe.At(path, Mathf.Min(1f, k + 0.04f));
                c.MoveExternal(p, false);
                if ((ahead - p).sqrMagnitude > 1e-4f) c.FaceTowards(ahead);
                if (Time.time > nextSpark)
                {
                    nextSpark = Time.time + 0.14f;
                    FxFactory.Burst(FxKind.Sparkle, c.Center, c.Definition.color, 0.5f);
                }
                yield return null;
            }
            if (!flying.Remove(c) || c.StateOwner != (object)this) yield break;
            c.MoveExternal(path[path.Length - 1], false);
            c.ReleaseState(this);
            c.Motor.ResetMotion(c.Feet);
            FxFactory.Burst(FxKind.Dust, c.Feet, Wind, 0.8f);
            AudioManager.Play(Sfx.Land, c.Feet, 0.7f);
            landed?.Invoke(c);
        }

        public void OnStateInterrupted(ChameleonCharacter c) => flying.Remove(c);

        protected override void OnCompleted()
        {
            if (AmbianceArchipel.Main) AmbianceArchipel.Main.Recede(index + 1);
            StartCoroutine(Cheer());
        }

        /// <summary>Petite fête : le vent se lève autour de l'équipe, chacun fait éclater sa couleur.</summary>
        IEnumerator Cheer()
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning) continue;
                FxFactory.Burst(FxKind.Confetti, c.Center + Vector3.up * 0.6f, c.Definition.color, 0.8f);
                FxFactory.Pulse(c.Feet + Vector3.up * 0.05f, 2.4f, c.Definition.color);
                yield return new WaitForSeconds(0.12f);
            }
        }

        protected static int Count(Func<ChameleonCharacter, bool> test)
        {
            int n = 0;
            foreach (var c in ChameleonCharacter.All) if (c && !c.IsRespawning && test(c)) n++;
            return n;
        }

        protected static bool HasHuman
        {
            get { foreach (var c in ChameleonCharacter.All) if (c && c.IsHuman) return true; return false; }
        }
    }

    /// <summary>Courbe lisse qui passe par des points (Catmull-Rom), parcourue de 0 à 1.</summary>
    public static class Courbe
    {
        public static Vector3[] Smooth(IReadOnlyList<Vector3> p, int per = 8)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < p.Count - 1; i++)
            {
                Vector3 a = p[Mathf.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Mathf.Min(p.Count - 1, i + 2)];
                for (int k = 0; k < per; k++)
                {
                    float t = k / (float)per;
                    o.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
                }
            }
            o.Add(p[p.Count - 1]);
            return o.ToArray();
        }

        public static Vector3 At(Vector3[] path, float k)
        {
            float f = Mathf.Clamp01(k) * (path.Length - 1);
            int i = Mathf.Min((int)f, path.Length - 2);
            return Vector3.Lerp(path[i], path[i + 1], f - i);
        }
    }
}
