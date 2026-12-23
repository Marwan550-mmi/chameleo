using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Chameleo.Trailer
{
    /// <summary>
    /// Tournage de la bande-annonce dans le vrai jeu : lancé avec « -chameleo-tournage DOSSIER » (option « -chameleo-plans a,b »),
    /// il joue chaque plan de <see cref="TrailerShots"/> (vrais niveaux, vrais bots, vraies mécaniques) et enregistre chaque image en
    /// 1920 × 1080 (JPEG) à 30 images/s de temps de jeu (Time.captureFramerate), quelle que soit la vitesse de la machine.
    /// </summary>
    public class TrailerShoot : MonoBehaviour
    {
        const int Width = 1920, Height = 1080, JpegQuality = 93;
        const float WarmupSpeed = 3f;
        string output;
        string[] only;
        RenderTexture target;
        Texture2D readback;
        Camera cam, gameCam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            string dir = Arg(args, "-chameleo-tournage");
            if (dir == null) return;
            var go = new GameObject("Tournage");
            DontDestroyOnLoad(go);
            var s = go.AddComponent<TrailerShoot>();
            s.output = dir;
            s.only = Arg(args, "-chameleo-plans")?.Split(',');
            LevelDirector.DefaultHumanWhenAlone = false;
            GameSession.NetworkEnabled = false;
            AudioManager.Muted = true;
        }

        static string Arg(string[] args, string key)
        {
            int i = System.Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            readback = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            Directory.CreateDirectory(output);
            var shots = TrailerShots.All.Where(s => only == null || only.Contains(s.name)).ToList();
            foreach (var shot in shots)
            {
                if (!Application.CanStreamedLevelBeLoaded(shot.scene))
                {
                    // plans de l'ancienne map 3, retirée le 22/12/2026 (déjà filmés : Trailer/rushes)
                    File.AppendAllText(Path.Combine(output, "journal.txt"), $"{shot.name} : scène {shot.scene} absente, plan sauté\n");
                    continue;
                }
                float started = Time.realtimeSinceStartup;
                yield return Play(shot);
                File.AppendAllText(Path.Combine(output, "journal.txt"), $"{shot.name} : {Mathf.RoundToInt(shot.duration * ShotContext.Fps)} images, {Time.realtimeSinceStartup - started:0} s\n");
            }
            File.AppendAllText(Path.Combine(output, "journal.txt"), "TOURNAGE_TERMINE\n");
            Application.Quit();
        }

        IEnumerator Play(Shot shot)
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            SceneManager.LoadScene(shot.scene);
            yield return null;
            yield return null;
            if (LevelDirector.Current)
                yield return WaitFor(() => ChameleonCharacter.All.Count == 4, 20f);
            else
                TrailerStudio.SpawnParty();
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
            var ctx = new ShotContext { duration = shot.duration };
            var dir = LevelDirector.Current;
            if (dir)
            {
                dir.autoTransition = false;
                if (shot.zone >= 0) dir.JumpToZone(shot.zone, true);
            }
            yield return null;
            shot.setup?.Invoke(ctx);
            Time.timeScale = WarmupSpeed;
            float t0 = Time.time;
            if (shot.startWhen != null) yield return WaitFor(() => shot.startWhen(ctx), shot.warmup > 0f ? shot.warmup : 45f);
            else while (Time.time - t0 < shot.warmup) yield return null;
            Time.timeScale = 1f;
            yield return Record(shot, ctx);
        }

        static IEnumerator WaitFor(System.Func<bool> condition, float timeout)
        {
            float t0 = Time.time;
            while (!condition() && Time.time - t0 < timeout) yield return null;
        }

        IEnumerator Record(Shot shot, ShotContext ctx)
        {
            PrepareCamera(shot.gameView);
            string folder = Path.Combine(output, shot.name);
            Directory.CreateDirectory(folder);
            int frames = Mathf.RoundToInt(shot.duration * ShotContext.Fps);
            var states = new System.Text.StringBuilder("image;personnage;etat;camoufle;langue;au_sol;vx;vz\n");
            Time.captureFramerate = Mathf.RoundToInt(ShotContext.Fps);
            for (int f = 0; f < frames; f++)
            {
                ctx.t = f / ShotContext.Fps;
                shot.onFrame?.Invoke(ctx);
                Aim(shot, ctx);
                yield return new WaitForEndOfFrame();
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(folder, $"f_{f:0000}.jpg"), readback.EncodeToJPG(JpegQuality));
                foreach (var c in ChameleonCharacter.All)
                    states.Append(f).Append(';').Append(c.Id).Append(';').Append(c.State).Append(';').Append(c.IsCamouflaged ? 1 : 0).Append(';')
                          .Append(c.Tongue.IsBusy ? 1 : 0).Append(';').Append(c.Motor.IsGrounded ? 1 : 0).Append(';')
                          .Append(c.Motor.Velocity.x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(';')
                          .Append(c.Motor.Velocity.z.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            }
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "etats.csv"), states.ToString());   // synchronisation des manettes (télévision)
        }

        void Aim(Shot shot, ShotContext ctx)
        {
            if (shot.gameView && gameCam)
            {
                cam.transform.SetPositionAndRotation(gameCam.transform.position, gameCam.transform.rotation);
                cam.fieldOfView = gameCam.fieldOfView;
                return;
            }
            if (shot.camera == null) return;
            var pose = shot.camera(ctx);
            cam.transform.position = pose.position;
            cam.transform.rotation = Quaternion.LookRotation(pose.lookAt - pose.position);
            cam.fieldOfView = pose.fov;
        }

        /// <summary>Caméra de tournage rendue dans une texture 1920 × 1080 avec le post-traitement de la scène ; la caméra du jeu
        /// continue de calculer son cadrage (utilisé par les plans « vue du jeu »).</summary>
        void PrepareCamera(bool gameView)
        {
            var main = gameCam = Camera.main;
            if (!cam)
            {
                var go = new GameObject("Camera_Tournage", typeof(Camera));
                cam = go.GetComponent<Camera>();
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
            }
            if (main && main != cam)
            {
                cam.clearFlags = main.clearFlags;
                cam.backgroundColor = main.backgroundColor;
                cam.farClipPlane = main.farClipPlane;
                cam.cullingMask = main.cullingMask;
                main.enabled = false;
            }
            cam.nearClipPlane = 0.1f;
            cam.targetTexture = target;
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace || canvas.gameObject.scene.name == "DontDestroyOnLoad") continue;
                if (gameView) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 0.5f; }
                else canvas.gameObject.SetActive(false);
            }
        }
    }
}
