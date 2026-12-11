using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Caméra des mini-trailers d'épreuve : quand la caméra de groupe a fini son travail, elle pose la vue du trailer par-dessus, puis
    /// rend la vue de jeu au début de l'image suivante. Le suivi de l'équipe, son zoom et la limite de cadre ne voient donc jamais le
    /// trailer : au retour, le cadrage est exactement celui d'avant. Départ et retour en fondu de mouvement, aucune coupe.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class TrailerCamera : MonoBehaviour
    {
        const float Ease = 0.75f, Clearance = 0.35f;

        Camera cam;
        FusionCamera.Key[] shots;
        Vector3 axis;
        float startAt, endAt, gameFov;
        TrailerCameraReset reset;

        public static TrailerCamera Active { get; private set; }
        public float Weight { get; private set; }

        public static TrailerCamera Film(Camera camera, FusionCamera.Key[] shots, Vector3 axis, float duration)
        {
            if (!camera) return null;
            if (Active) Active.Finish();
            var t = camera.gameObject.AddComponent<TrailerCamera>();
            t.cam = camera;
            t.shots = Clear(shots, axis);
            t.axis = axis;
            t.gameFov = camera.fieldOfView;
            t.startAt = Time.time;
            t.endAt = Time.time + duration;
            t.reset = camera.gameObject.AddComponent<TrailerCameraReset>();
            Active = t;
            return t;
        }

        const float RaiseStep = 8f, MaxElevation = 66f, FreeShare = 0.8f, AboveLook = 0.9f;

        /// <summary>Plan bouché par le décor : la caméra prend de la hauteur jusqu'à voir son sujet (choisi une fois, donc sans à-coup).</summary>
        static FusionCamera.Key[] Clear(FusionCamera.Key[] shots, Vector3 axis)
        {
            for (int i = 0; i < shots.Length; i++)
            {
                var best = shots[i];
                float bestFree = -1f;
                for (float e = shots[i].elevation; e <= MaxElevation; e += RaiseStep)
                {
                    var k = shots[i];
                    k.elevation = e;
                    float free = Free(k.look, FusionCamera.Position(k, axis));
                    if (free > bestFree + 0.05f) { bestFree = free; best = k; }
                    if (free >= FreeShare) break;
                }
                shots[i] = best;
            }
            return shots;
        }

        /// <summary>Part du trajet sujet → caméra libre de tout décor (1 = vue dégagée).</summary>
        static float Free(Vector3 look, Vector3 eye)
        {
            Vector3 from = look + Vector3.up * AboveLook, d = eye - from;
            return Physics.SphereCast(from, Clearance, d.normalized, out var hit, d.magnitude, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? hit.distance / d.magnitude : 1f;
        }

        /// <summary>Passé par un joueur : retour en douceur tout de suite.</summary>
        public void CutShort() => endAt = Mathf.Min(endAt, Time.time + Ease);
        public bool Finished => Time.time >= endAt;
        /// <summary>Sur le chemin du retour vers la vue de jeu.</summary>
        public bool Ending => Time.time > endAt - Ease;

        void LateUpdate()
        {
            if (!cam || Finished) { Finish(); return; }
            float t = Time.time - startAt;
            Weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(Mathf.Clamp01(t / Ease), Mathf.Clamp01((endAt - Time.time) / Ease)));
            var k = Sample(t);
            Vector3 want = FusionCamera.Position(k, axis);
            Vector3 gamePos = cam.transform.position;
            Quaternion gameRot = cam.transform.rotation;
            reset.Remember(gamePos, gameRot, gameFov);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(gamePos, want, Weight),
                                                 Quaternion.Slerp(gameRot, Quaternion.LookRotation(k.look - want, Vector3.up), Weight));
            cam.fieldOfView = Mathf.Lerp(gameFov, k.fov, Weight);
        }

        FusionCamera.Key Sample(float t)
        {
            int i = 0;
            while (i < shots.Length - 2 && t >= shots[i + 1].time) i++;
            var a = shots[i];
            var b = shots[Mathf.Min(i + 1, shots.Length - 1)];
            float u = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.time, b.time, t));
            return new FusionCamera.Key(t, Mathf.LerpAngle(a.azimuth, b.azimuth, u), Mathf.Lerp(a.elevation, b.elevation, u),
                                        Mathf.Lerp(a.distance, b.distance, u), Vector3.Lerp(a.look, b.look, u), Mathf.Lerp(a.fov, b.fov, u));
        }

        void Finish()
        {
            if (reset) { reset.Restore(); Destroy(reset); }
            if (cam) cam.fieldOfView = gameFov;
            if (Active == this) Active = null;
            Weight = 0f;
            enabled = false;
            Destroy(this);
        }

        void OnDestroy() { if (Active == this) Active = null; }
    }

    /// <summary>Rend la vue de jeu avant que quoi que ce soit ne lise la caméra (voir <see cref="TrailerCamera"/>).</summary>
    [DefaultExecutionOrder(-10000)]
    public class TrailerCameraReset : MonoBehaviour
    {
        Vector3 position;
        Quaternion rotation;
        float fov;
        bool pending;

        public void Remember(Vector3 p, Quaternion r, float f) { position = p; rotation = r; fov = f; pending = true; }
        void Update() => Restore();

        public void Restore()
        {
            if (!pending) return;
            pending = false;
            transform.SetPositionAndRotation(position, rotation);
            if (TryGetComponent<Camera>(out var c)) c.fieldOfView = fov;
        }
    }
}
