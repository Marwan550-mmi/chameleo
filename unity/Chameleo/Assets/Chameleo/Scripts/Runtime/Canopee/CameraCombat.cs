using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Caméra du duel : elle garde ensemble le caméléon arc-en-ciel et la tête de Venon, recule quand ils s'écartent, et se prête aux
    /// plans de l'arrivée et de la fin. Passe après la caméra de groupe et celle de la fusion.
    /// </summary>
    [DefaultExecutionOrder(10010)]
    public class CameraCombat : MonoBehaviour
    {
        const float Fov = 38f, WideFov = 54f, Smooth = 3.6f, NearSpan = 9f, FarSpan = 26f, LookShare = 0.42f, KickBack = 5f,
                    UnderHero = 1.6f, OverHead = 4.6f, Air = 1.1f, HeroLow = 0.44f;
        static readonly Vector3 Near = new Vector3(0f, 12.5f, -17f), Far = new Vector3(0f, 17f, -23f);

        public Combattant hero;
        public Venon boss;
        Camera cam;
        Vector3 eye, look, planEye, planLook;
        float fov, planFov, planRate, shakeUntil, shakePower, kick;
        bool planned, ready;

        public void Begin(Camera view)
        {
            cam = view;
            eye = view.transform.position;
            look = eye + view.transform.forward * 12f;
            fov = view.fieldOfView;
            ready = true;
        }

        /// <summary>Plan de mise en scène : la caméra y glisse, à la vitesse donnée, jusqu'à <see cref="Follow"/>.</summary>
        public void Plan(Vector3 from, Vector3 at, float fieldOfView, float rate)
        {
            planEye = from;
            planLook = at;
            planFov = fieldOfView;
            planRate = rate;
            planned = true;
        }

        public void Follow() => planned = false;

        public void Shake(float power, float seconds)
        {
            shakePower = power;
            shakeUntil = Time.time + seconds;
        }

        static float Pitch(Vector3 from, Vector3 to) => Mathf.Atan2(to.y - from.y, Cue.Flat(from, to)) * Mathf.Rad2Deg;

        /// <summary>Coup porté : l'image se resserre d'un coup sec, puis reprend sa place.</summary>
        public void Punch(float degrees)
        {
            if (!UISettings.ReducedMotion) kick = degrees;
        }

        void LateUpdate()
        {
            if (!ready || !cam) return;
            Vector3 wantEye = planEye, wantLook = planLook;
            float wantFov = planFov, rate = planRate;
            if (!planned && hero && boss)
            {
                float floor = boss.arena.position.y;
                Vector3 a = hero.Position, b = boss.Head;
                float span = Mathf.InverseLerp(NearSpan, FarSpan, Cue.Flat(a, b));
                a.y = floor;
                wantLook = Vector3.Lerp(a, b, LookShare);
                wantEye = new Vector3(Mathf.Lerp(a.x, wantLook.x, 0.5f), floor, a.z) + Vector3.Lerp(Near, Far, span);
                // le caméléon ne sort jamais du bas de l'image ; la tête de Venon y tient aussi, l'image s'ouvre s'il le faut
                float low = Pitch(wantEye, a + Vector3.down * UnderHero), high = Pitch(wantEye, new Vector3(b.x, Mathf.Max(b.y, floor) + OverHead, b.z));
                float need = (high - low) * Air;
                wantFov = Mathf.Clamp(need, Fov, WideFov);
                float mid = need <= wantFov ? (high + low) * 0.5f : low + wantFov * HeroLow;
                Vector3 flat = wantLook - wantEye;
                flat.y = 0f;
                wantLook = wantEye + flat + Vector3.up * (Mathf.Tan(mid * Mathf.Deg2Rad) * flat.magnitude);
                rate = Smooth;
            }
            float k = 1f - Mathf.Exp(-rate * Time.deltaTime);
            eye = Vector3.Lerp(eye, wantEye, k);
            look = Vector3.Lerp(look, wantLook, k);
            fov = Mathf.Lerp(fov, wantFov, k);
            Vector3 jolt = Vector3.zero;
            if (Time.time < shakeUntil && !UISettings.ReducedMotion) jolt = Random.insideUnitSphere * (shakePower * Mathf.Clamp01((shakeUntil - Time.time) * 3f));
            cam.transform.SetPositionAndRotation(eye + jolt, Quaternion.LookRotation(look - eye));
            kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-KickBack * Time.deltaTime));
            cam.fieldOfView = fov - kick;
        }
    }
}
