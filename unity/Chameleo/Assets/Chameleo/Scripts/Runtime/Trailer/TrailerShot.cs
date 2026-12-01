using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Trailer
{
    /// <summary>Position et visée de la caméra de tournage pour une image.</summary>
    public struct CamPose
    {
        public Vector3 position, lookAt;
        public float fov;
        public CamPose(Vector3 position, Vector3 lookAt, float fov = 40f) { this.position = position; this.lookAt = lookAt; this.fov = fov; }
    }

    /// <summary>Un plan de la bande-annonce : scène, palier de départ, mise en place, attente du bon moment, mouvement de caméra.</summary>
    public class Shot
    {
        public string name, scene;
        public int zone = -1;
        [Tooltip("Secondes de jeu (accélérées ×3) avant l'enregistrement, ou délai maximal si startWhen est donné")] public float warmup;
        public Func<ShotContext, bool> startWhen;
        public float duration = 5f;
        public Action<ShotContext> setup, onFrame;
        public Func<ShotContext, CamPose> camera;
        [Tooltip("Vue du jeu sur la télévision : caméra du jeu et interface")] public bool gameView;
    }

    /// <summary>Ce que voit un plan pendant le tournage : temps, personnages, paliers, mémoire des lissages.</summary>
    public class ShotContext
    {
        public const float Fps = 30f;
        public float t, duration;
        public float K => duration > 0f ? Mathf.Clamp01(t / duration) : 0f;
        public LevelDirector Director => LevelDirector.Current;
        readonly Dictionary<string, Vector3> smooth = new Dictionary<string, Vector3>();
        readonly Dictionary<CharacterId, ProgrammableInputSource> scripted = new Dictionary<CharacterId, ProgrammableInputSource>();

        public ChameleonCharacter Get(CharacterId id) => ChameleonCharacter.Find(id);
        public T Zone<T>() where T : PuzzleZone => UnityEngine.Object.FindFirstObjectByType<T>();

        public Vector3 Center
        {
            get
            {
                Vector3 s = Vector3.zero;
                int n = 0;
                foreach (var c in ChameleonCharacter.All) { s += c.Center; n++; }
                return n > 0 ? s / n : Vector3.zero;
            }
        }

        /// <summary>Prend la main sur un caméléon (le bot s'efface) pour une action scénarisée.</summary>
        public ProgrammableInputSource Script(CharacterId id)
        {
            if (scripted.TryGetValue(id, out var s)) return s;
            s = new ProgrammableInputSource(ControllerKind.Scripted);
            Get(id).SetHumanInput(s);
            return scripted[id] = s;
        }

        /// <summary>Appui bref (deux images) à l'instant <paramref name="at"/>.</summary>
        public bool PulseAt(float at) => t >= at && t < at + 2f / Fps;

        /// <summary>Lissage exponentiel d'une position (suivi de caméra sans à-coups).</summary>
        public Vector3 Smooth(string key, Vector3 target, float sharpness = 3f)
        {
            if (!smooth.TryGetValue(key, out var v)) v = target;
            v = Vector3.Lerp(v, target, 1f - Mathf.Exp(-sharpness / Fps));
            smooth[key] = v;
            return v;
        }
    }

    /// <summary>Mouvements de caméra.</summary>
    public static class Cam
    {
        public static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        public static CamPose Dolly(ShotContext c, Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo, float fov = 40f)
        {
            float e = Ease(c.K);
            return new CamPose(Vector3.Lerp(from, to, e), Vector3.Lerp(lookFrom, lookTo, e), fov);
        }

        public static CamPose Orbit(ShotContext c, Vector3 center, float radius, float height, float fromDeg, float toDeg, float fov = 38f, float lookHeight = 0.6f)
        {
            float a = Mathf.Lerp(fromDeg, toDeg, Ease(c.K)) * Mathf.Deg2Rad;
            return new CamPose(center + new Vector3(Mathf.Sin(a) * radius, height, Mathf.Cos(a) * radius), center + Vector3.up * lookHeight, fov);
        }

        /// <summary>Suit le groupe (ou un point mobile) avec un décalage fixe, en douceur.</summary>
        public static CamPose Follow(ShotContext c, Vector3 target, Vector3 offset, Vector3 lookOffset, float fov = 40f)
        {
            var t = c.Smooth("suivi", target, 2.5f);
            return new CamPose(t + offset, t + lookOffset, fov);
        }
    }
}
