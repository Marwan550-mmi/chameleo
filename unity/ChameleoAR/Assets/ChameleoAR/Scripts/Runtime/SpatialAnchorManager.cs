using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Chameleo.AR
{
    /// <summary>
    /// Repère commun. Chaque téléphone a son propre monde AR : deux téléphones n'ont JAMAIS le même par défaut. Tous scannent donc la même
    /// image imprimée, immobile ; elle devient l'origine de <see cref="Shared"/>. Tout ce qui vient du serveur est enfant de Shared, en
    /// coordonnées locales. L'axe vertical vient de la gravité (très précise) : seuls la position et le cap sont mesurés sur l'image.
    /// Quand l'image est revue de près, la dérive accumulée est corrigée en douceur.
    /// </summary>
    public class SpatialAnchorManager : MonoBehaviour
    {
        const int Needed = 24;
        const float MaxDistance = 1.6f, MaxSpread = 0.02f, MaxYawSpread = 2f;

        struct Sample { public Vector3 p; public float yaw; }

        ARManager ar;
        ARAnchor anchor;
        Pose offset = Pose.identity;                 // repère mesuré, relatif à l'ancre suivie par ARCore / ARKit
        readonly List<Sample> samples = new List<Sample>();
        float sampleAt;

        public Transform Shared { get; private set; }
        public bool Aligned { get; private set; }
        public float Progress => Aligned ? 1f : samples.Count / (float)Needed;
        /// <summary>Dernière correction de dérive (m) : affichée dans le salon, utile aux essais.</summary>
        public float LastCorrection { get; private set; }
        public string Hint { get; private set; } = "";

        public void Build(ARManager manager)
        {
            ar = manager;
            Shared = new GameObject("Repère commun").transform;
        }

        public Vector3 ToShared(Vector3 world) => Shared.InverseTransformPoint(world);
        public Vector3 DirToShared(Vector3 world) => Shared.InverseTransformDirection(world);

        /// <summary>Oublie le repère (bouton « Rescanner »).</summary>
        public void Restart()
        {
            Aligned = false;
            samples.Clear();
            if (anchor) Destroy(anchor.gameObject);
        }

        void Update()
        {
            if (!ar || !ar.Running) return;
            if (ar.Simulated) { if (samples.Count < Needed) samples.Add(default); else Aligned = true; return; }
            if (!ar.Tracking) { samples.Clear(); Hint = ar.TrackingAdvice(); }
            else Measure();
            if (!Aligned || !anchor || anchor.trackingState == TrackingState.None) return;
            var a = anchor.transform;
            Vector3 p = a.TransformPoint(offset.position);
            float yaw = (a.rotation * offset.rotation).eulerAngles.y;
            float k = 1f - Mathf.Exp(-6f * Time.deltaTime);
            Shared.SetPositionAndRotation(Vector3.Lerp(Shared.position, p, k), Quaternion.Euler(0f, Mathf.LerpAngle(Shared.eulerAngles.y, yaw, k), 0f));
        }

        void Measure()
        {
            ARTrackedImage image = null;
            foreach (var i in ar.Images.trackables) if (i.trackingState == TrackingState.Tracking) image = i;
            if (!image) { if (!Aligned) Hint = "Cadre le repère Chameleo"; if (Time.time > sampleAt + 1f) samples.Clear(); return; }
            float d = Vector3.Distance(image.transform.position, ar.Camera.transform.position);
            if (d > MaxDistance) { if (!Aligned) Hint = "Approche-toi du repère"; samples.Clear(); return; }
            if (Time.time < sampleAt + 0.04f) return;
            sampleAt = Time.time;
            Hint = "Ne bouge plus…";
            // l'axe « droite » de l'image est horizontal qu'elle soit posée à plat ou dressée : il donne le cap dans les deux cas
            Vector3 right = Vector3.ProjectOnPlane(image.transform.right, Vector3.up);
            if (right.sqrMagnitude < 0.25f) { Hint = "Remets le repère droit"; return; }
            samples.Add(new Sample { p = image.transform.position, yaw = Quaternion.LookRotation(Vector3.Cross(right.normalized, Vector3.up), Vector3.up).eulerAngles.y });
            if (samples.Count < Needed) return;

            Vector3 mean = Vector3.zero, dir = Vector3.zero;
            foreach (var s in samples) { mean += s.p; dir += Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward; }
            mean /= samples.Count;
            float yaw = Quaternion.LookRotation(dir).eulerAngles.y, spread = 0f, yawSpread = 0f;
            foreach (var s in samples) { spread += (s.p - mean).sqrMagnitude; yawSpread += Mathf.Pow(Mathf.DeltaAngle(yaw, s.yaw), 2f); }
            bool steady = Mathf.Sqrt(spread / samples.Count) < MaxSpread && Mathf.Sqrt(yawSpread / samples.Count) < MaxYawSpread;
            samples.RemoveRange(0, steady ? samples.Count : Needed / 2);
            if (steady) Apply(new Pose(mean, Quaternion.Euler(0f, yaw, 0f)));
        }

        void Apply(Pose marker)
        {
            if (!anchor)
            {
                var go = new GameObject("Ancre du repère");
                go.transform.SetPositionAndRotation(marker.position, marker.rotation);
                anchor = go.AddComponent<ARAnchor>();
            }
            else LastCorrection = Vector3.Distance(Shared.position, marker.position);
            var a = anchor.transform;
            offset = new Pose(a.InverseTransformPoint(marker.position), Quaternion.Inverse(a.rotation) * marker.rotation);
            if (!Aligned) Shared.SetPositionAndRotation(marker.position, marker.rotation);
            Aligned = true;
        }
    }
}
