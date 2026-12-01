using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>
    /// Caméra de groupe pour la télévision (16:9) : plongée d'environ 55° (décalage validé dans Blender : 12 m en
    /// arrière, 17 m au-dessus), recul automatique de ×1 à ×2,2 pour garder les quatre caméléons dans une marge de
    /// 7 % de l'écran, et effacement des décors qui masqueraient un personnage.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class GroupCamera : MonoBehaviour
    {
        public Vector3 offset = new Vector3(0f, 17f, -12f);
        public float minZoom = 1f, maxZoom = 2.2f;
        [Range(0f, 0.3f)] public float safeFrame = 0.07f;
        public float smoothTime = 0.45f;
        [Tooltip("Champ vertical équivalent à l'objectif de 35 mm du rendu Blender")] public float fieldOfView = 32.3f;
        public Transform fadeRoot;

        public static GroupCamera Main { get; private set; }
        public float Zoom => zoom;
        public Vector3 Focus => center;
        public int FadedCount => faded.Count;

        Camera cam;
        Vector3 center, centerVelocity;
        float zoom = 1f, zoomVelocity, nextFade;
        readonly List<Renderer> fadeables = new List<Renderer>();
        readonly Dictionary<Renderer, float> faded = new Dictionary<Renderer, float>();
        bool snapped;

        void Awake()
        {
            Main = this;
            cam = GetComponent<Camera>();
            cam.fieldOfView = fieldOfView;
            cam.farClipPlane = 900f;
            CharacterMotor.ViewReference = transform;
        }

        void Start()
        {
            if (fadeRoot) CollectFadeables(fadeRoot);
        }

        public void CollectFadeables(Transform root)
        {
            fadeables.Clear();
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds;
                if (b.size.y > 1.6f && b.size.x < 20f && b.size.z < 20f && r.gameObject.layer != Layers.Ground) fadeables.Add(r);
            }
        }

        public void Snap()
        {
            if (!Gather(out var c)) return;
            center = c;
            zoom = RequiredZoom(c);
            Apply();
            snapped = true;
        }

        void LateUpdate()
        {
            if (!Gather(out var c)) return;
            if (!snapped) { Snap(); return; }
            center = Vector3.SmoothDamp(center, c, ref centerVelocity, smoothTime);
            zoom = Mathf.SmoothDamp(zoom, RequiredZoom(center), ref zoomVelocity, smoothTime * 1.6f);
            Apply();
            if (Time.time >= nextFade) { nextFade = Time.time + 0.15f; UpdateFades(); }
        }

        void Apply()
        {
            transform.position = center + offset * zoom;
            transform.rotation = Quaternion.LookRotation(-offset.normalized, Vector3.up);
        }

        bool Gather(out Vector3 c)
        {
            c = Vector3.zero;
            int n = 0;
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            foreach (var ch in ChameleonCharacter.All)
            {
                if (ch.IsRespawning) continue;
                lo = Vector3.Min(lo, ch.Feet);
                hi = Vector3.Max(hi, ch.Feet);
                n++;
            }
            if (n == 0) return false;
            c = (lo + hi) * 0.5f;
            return true;
        }

        float RequiredZoom(Vector3 c)
        {
            Vector3 savedPos = transform.position;
            Quaternion savedRot = transform.rotation;
            transform.rotation = Quaternion.LookRotation(-offset.normalized, Vector3.up);
            float k = minZoom;
            for (; k < maxZoom; k += 0.05f)
            {
                transform.position = c + offset * k;
                if (AllInside()) break;
            }
            transform.SetPositionAndRotation(savedPos, savedRot);
            return Mathf.Min(k, maxZoom);
        }

        bool AllInside()
        {
            foreach (var ch in ChameleonCharacter.All)
            {
                if (ch.IsRespawning) continue;
                if (!Inside(ch.Feet) || !Inside(ch.Feet + Vector3.up * 1.2f)) return false;
            }
            return true;
        }

        bool Inside(Vector3 p)
        {
            var v = cam.WorldToViewportPoint(p);
            return v.z > 0f && v.x >= safeFrame && v.x <= 1f - safeFrame && v.y >= safeFrame && v.y <= 1f - safeFrame;
        }

        /// <summary>Les décors entre la caméra et un caméléon ne gardent que leur ombre.</summary>
        void UpdateFades()
        {
            Vector3 eye = transform.position;
            float now = Time.time;
            int occluders = Layers.Occluder >= 0 ? 1 << Layers.Occluder : 0;
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;                        // caméra à l'intérieur d'un houppier : on touche ses faces vues de dedans
            foreach (var ch in ChameleonCharacter.All)
            {
                Vector3 to = ch.Center - eye;
                var ray = new Ray(eye, to.normalized);
                float dist = to.magnitude - 0.6f;
                foreach (var r in fadeables)
                    if (r && r.bounds.IntersectRay(ray, out float hit) && hit < dist) faded[r] = now + 0.4f;
                if (occluders == 0) continue;
                foreach (var h in Physics.RaycastAll(ray, dist, occluders, QueryTriggerInteraction.Ignore))     // grands décors : test exact
                    if (h.collider.TryGetComponent<Renderer>(out var big)) faded[big] = now + 0.4f;
            }
            Physics.queriesHitBackfaces = backfaces;
            var restore = new List<Renderer>();
            foreach (var kv in faded)
            {
                if (!kv.Key) { restore.Add(kv.Key); continue; }
                bool on = kv.Value > now;
                kv.Key.shadowCastingMode = on ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                if (!on) restore.Add(kv.Key);
            }
            foreach (var r in restore) faded.Remove(r);
        }
    }
}
