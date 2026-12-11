using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Caméra de la cinématique de fusion : posée sur la caméra de jeu, elle passe après la caméra de groupe (ordre d'exécution) et
    /// suit une trajectoire en orbite autour d'un point d'intérêt. Images clés (angle autour de l'axe vertical, hauteur angulaire,
    /// distance, point regardé, champ) reliées par des courbes de Hermite : aucune coupe, aucun arrêt brusque entre deux plans. La
    /// première clé reprend exactement la vue de jeu au moment de la victoire.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class FusionCamera : MonoBehaviour
    {
        public struct Key
        {
            public float time, azimuth, elevation, distance, fov;
            public Vector3 look;

            public Key(float time, float azimuth, float elevation, float distance, Vector3 look, float fov)
            {
                this.time = time;
                this.azimuth = azimuth;
                this.elevation = elevation;
                this.distance = distance;
                this.look = look;
                this.fov = fov;
            }
        }

        Camera cam;
        Key[] keys;
        Vector3 forward;
        float start, shakeAmount, shakeStart, shakeLength;

        /// <summary>Temps écoulé depuis le début de la trajectoire (secondes de jeu).</summary>
        public float Elapsed => Time.time - start;
        public bool Playing => keys != null;

        /// <summary>Clé qui correspond à une vue donnée (position, point regardé) dans le repère de la cinématique.</summary>
        public static Key FromView(float time, Vector3 position, Vector3 look, float fov, Vector3 forward)
        {
            Vector3 d = position - look;
            float dist = Mathf.Max(0.5f, d.magnitude);
            Vector3 flat = new Vector3(d.x, 0f, d.z);
            float az = flat.sqrMagnitude > 1e-6f ? Vector3.SignedAngle(forward, flat, Vector3.up) : 0f;
            float el = Mathf.Asin(Mathf.Clamp(d.y / dist, -1f, 1f)) * Mathf.Rad2Deg;
            return new Key(time, az, el, dist, look, fov);
        }

        /// <summary>Position de la caméra pour une clé (repère : <paramref name="forward"/> = azimut 0).</summary>
        public static Vector3 Position(Key k, Vector3 forward)
        {
            Vector3 dir = Quaternion.AngleAxis(k.azimuth, Vector3.up) * forward;
            float el = k.elevation * Mathf.Deg2Rad;
            return k.look + (dir * Mathf.Cos(el) + Vector3.up * Mathf.Sin(el)) * k.distance;
        }

        public void Play(Camera camera, Key[] path, Vector3 axis)
        {
            cam = camera;
            keys = path;
            forward = axis;
            start = Time.time;
        }

        public void Shake(float amount, float duration)
        {
            shakeAmount = amount;
            shakeStart = Time.time;
            shakeLength = Mathf.Max(0.05f, duration);
        }

        public Key Sample(float t)
        {
            int n = keys.Length;
            if (n == 1 || t <= keys[0].time) return keys[0];
            if (t >= keys[n - 1].time) return keys[n - 1];
            int i = 0;
            while (i < n - 2 && t >= keys[i + 1].time) i++;
            Key a = keys[i], b = keys[i + 1];
            float dt = Mathf.Max(1e-4f, b.time - a.time);
            float u = (t - a.time) / dt;
            float h00 = 2f * u * u * u - 3f * u * u + 1f, h10 = u * u * u - 2f * u * u + u, h01 = -2f * u * u * u + 3f * u * u, h11 = u * u * u - u * u;
            // tangentes en temps (Catmull-Rom non uniforme) ; nulles aux extrémités : départ et arrivée en douceur
            Key ta = Tangent(i), tb = Tangent(i + 1);
            float S(float pa, float ma, float pb, float mb) => h00 * pa + h10 * dt * ma + h01 * pb + h11 * dt * mb;
            return new Key(t,
                S(a.azimuth, ta.azimuth, b.azimuth, tb.azimuth),
                S(a.elevation, ta.elevation, b.elevation, tb.elevation),
                S(a.distance, ta.distance, b.distance, tb.distance),
                new Vector3(S(a.look.x, ta.look.x, b.look.x, tb.look.x), S(a.look.y, ta.look.y, b.look.y, tb.look.y), S(a.look.z, ta.look.z, b.look.z, tb.look.z)),
                S(a.fov, ta.fov, b.fov, tb.fov));
        }

        /// <summary>
        /// Tangentes sans dépassement (interpolation monotone de Fritsch–Butland, composante par composante) : la caméra ne va jamais
        /// au-delà d'une image clé, même si la vue de départ est loin (personne n'est surpris par un aller-retour).
        /// </summary>
        Key Tangent(int i)
        {
            if (i <= 0 || i >= keys.Length - 1) return default;
            Key p = keys[i - 1], k = keys[i], q = keys[i + 1];
            float a = Mathf.Max(1e-4f, k.time - p.time), b = Mathf.Max(1e-4f, q.time - k.time);
            float M(float x0, float x1, float x2)
            {
                float d0 = (x1 - x0) / a, d1 = (x2 - x1) / b;
                if (d0 * d1 <= 0f) return 0f;
                return 2f / (1f / d0 + 1f / d1);
            }
            return new Key(0f, M(p.azimuth, k.azimuth, q.azimuth), M(p.elevation, k.elevation, q.elevation), M(p.distance, k.distance, q.distance),
                new Vector3(M(p.look.x, k.look.x, q.look.x), M(p.look.y, k.look.y, q.look.y), M(p.look.z, k.look.z, q.look.z)), M(p.fov, k.fov, q.fov));
        }

        void LateUpdate()
        {
            if (keys == null || !cam) return;
            var k = Sample(Elapsed);
            Vector3 pos = Position(k, forward);
            Quaternion rot = Quaternion.LookRotation(k.look - pos, Vector3.up);
            float shake = Time.time - shakeStart < shakeLength ? shakeAmount * (1f - (Time.time - shakeStart) / shakeLength) : 0f;
            if (shake > 0f)
            {
                float s = Time.time * 23f;
                pos += rot * new Vector3(Mathf.PerlinNoise(s, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, s) - 0.5f, 0f) * (2f * shake);
            }
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = k.fov;
        }
    }
}
