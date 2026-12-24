using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.AR.Tests
{
    /// <summary>
    /// Tournage de la vidéo de présentation : vrai client, vrai serveur, joueurs mis en scène, dans un salon 3D (dossier VIDEO).
    /// Ne s'exécute que si la variable d'environnement VIDEO est définie.
    /// </summary>
    public class TournageVideo
    {
        const int GameLayer = 0, RoomLayer = 8, PersonLayer = 9;
        const float Fov = 50f;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        string dir;
        int port;
        Process server;
        ChameleoARApp app;
        ARCombatManager C => app.Combat;
        Transform Cam => app.Ar.Camera.transform;

        // ------------------------------------------------------------------ un téléphone de plus

        class Extra
        {
            readonly ClientWebSocket ws = new ClientWebSocket();
            readonly SemaphoreSlim gate = new SemaphoreSlim(1);
            public Vector3 pos, goal, aim;
            public float speed = 1.1f;
            public Transform body;
            float next;
            public async Task Open(int port, string name, string room)
            {
                await ws.ConnectAsync(new Uri($"ws://localhost:{port}/?v=2&name={Uri.EscapeDataString(name)}&room={room}"), CancellationToken.None);
                _ = Task.Run(async () => { var b = new byte[65536]; try { while (ws.State == WebSocketState.Open) await ws.ReceiveAsync(new ArraySegment<byte>(b), CancellationToken.None); } catch { } });
            }
            public async void Send(string json)
            {
                await gate.WaitAsync();
                try { if (ws.State == WebSocketState.Open) await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, CancellationToken.None); } catch { } finally { gate.Release(); }
            }
            static string V(Vector3 v) => string.Format(Inv, "{{\"x\":{0:0.###},\"y\":{1:0.###},\"z\":{2:0.###}}}", v.x, v.y, v.z);
            public void Pose() => Send($"{{\"t\":\"pose\",\"trk\":true,\"p\":{V(pos)},\"f\":{V((aim - pos).normalized)}}}");
            public void Act(string a) { Pose(); Send($"{{\"t\":\"act\",\"a\":\"{a}\"}}"); }
            public void Tick()
            {
                pos = Vector3.MoveTowards(pos, goal, speed * Time.deltaTime);
                if (body)
                {
                    var f = aim - pos; f.y = 0f; f.Normalize();
                    body.SetPositionAndRotation(new Vector3(pos.x, 0f, pos.z) - f * 0.37f, Quaternion.Slerp(body.rotation, Quaternion.LookRotation(-f), 8f * Time.deltaTime));
                }
                if (Time.time < next) return;
                next = Time.time + 0.05f;
                Pose();
            }
            public void Close() { try { ws.Abort(); } catch { } }
        }
        readonly List<Extra> extras = new List<Extra>();

        // ------------------------------------------------------------------ caméra tenue à la main, enregistrement

        Vector3 at, atGoal, look, lookGoal, atVel, lookVel;
        Camera wide;
        Recorder film, back;
        Sound sound;
        float t0;
        StreamWriter log;

        class Recorder
        {
            readonly string path;
            readonly int w, h;
            readonly BlockingCollection<(byte[] d, int n)> queue = new BlockingCollection<(byte[], int)>();
            readonly Thread thread;
            public readonly RenderTexture rt;
            readonly RenderTexture flat;
            public int asked;
            long written;
            /// <summary>Images brutes sur disque pendant la prise (un tube vers ffmpeg perd des données sous Mono), compressées à la fin.</summary>
            public Recorder(string p, int width, int height)
            {
                path = p; w = width; h = height;
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                flat = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
                thread = new Thread(() => { using var f = new FileStream(path + ".raw", FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20); foreach (var (d, n) in queue.GetConsumingEnumerable()) for (int i = 0; i < n; i++) { f.Write(d, 0, d.Length); written += d.Length; } });
                thread.Start();
            }
            public int distinct;
            public void Grab(int upTo)
            {
                int n = upTo - asked;
                if (n <= 0) return;
                asked = upTo;
                distinct++;
                Graphics.Blit(rt, flat);
                var r = AsyncGPUReadback.Request(flat, 0, TextureFormat.RGBA32);
                r.WaitForCompletion();                                       // sans fenêtre, une lecture différée rend du noir
                var d = r.GetData<byte>().ToArray();
                if (distinct % 30 == 1) { long sum = 0; for (int i = 0; i < d.Length; i += 40) sum += d[i]; Assert.Greater(sum / (d.Length / 40), 5, "image noire"); }
                queue.Add((d, n));
            }
            public void Finish()
            {
                AsyncGPUReadback.WaitAllRequests();
                queue.CompleteAdding();
                thread.Join();
                Assert.AreEqual((long)asked * w * h * 4, written, "images perdues");
                UnityEngine.Debug.Log($"TOURNAGE {path} : {asked} images dont {distinct} distinctes");
                using var ff = Process.Start(new ProcessStartInfo("/opt/homebrew/bin/ffmpeg", $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {w}x{h} -r 30 -i \"{path}.raw\" -vf vflip -c:v h264_videotoolbox -b:v 40M -pix_fmt yuv420p \"{path}\"") { UseShellExecute = false });
                ff.WaitForExit();
                Assert.AreEqual(0, ff.ExitCode, "ffmpeg");
                File.Delete(path + ".raw");
            }
        }

        class Sound : MonoBehaviour
        {
            public readonly ConcurrentQueue<float[]> blocks = new ConcurrentQueue<float[]>();
            public volatile bool on;
            public int channels;
            void OnAudioFilterRead(float[] d, int c) { channels = c; if (on) blocks.Enqueue((float[])d.Clone()); }
            public void Save(string path)
            {
                using var f = new BinaryWriter(File.Create(path));
                while (blocks.TryDequeue(out var b)) foreach (float x in b) f.Write(x);
            }
        }

        void Tick()
        {
            foreach (var e in extras) e.Tick();
            if (rolling && Time.unscaledDeltaTime > 0.25f) Mark($"gel de {Time.unscaledDeltaTime:0.00} s");
            at = Vector3.SmoothDamp(at, atGoal, ref atVel, 0.45f, 1.3f);
            look = Vector3.SmoothDamp(look, lookGoal, ref lookVel, 0.2f, 9f);
            float t = Time.time;
            float N(float s, float f) => Mathf.PerlinNoise(s, t * f) - 0.5f;
            Cam.position = at + new Vector3(N(1, 0.7f), N(2, 0.9f), N(3, 0.6f)) * 0.05f;
            Cam.rotation = Quaternion.LookRotation(look - Cam.position) * Quaternion.Euler(N(4, 1.1f) * 1.4f, N(5, 0.9f) * 1.6f, N(6, 0.6f) * 2f);
            if (wide) wide.transform.SetPositionAndRotation(Cam.position, Cam.rotation);
            if (film == null || !rolling) return;
            int frame = Mathf.FloorToInt((Time.realtimeSinceStartup - t0) * 30f);
            if (frame <= film.asked) return;
            Canvas.ForceUpdateCanvases();
            app.Ar.Camera.Render();                                          // sans fenêtre, Unity ne dessine pas de lui-même
            wide.Render();
            film.Grab(frame);
            back.Grab(frame);
        }

        IEnumerator Run(float seconds) { float end = Time.time + seconds; while (Time.time < end) { yield return null; Tick(); } }
        IEnumerator Until(Func<bool> ok, float max, string what)
        {
            float end = Time.realtimeSinceStartup + max;
            while (!ok()) { if (Time.realtimeSinceStartup > end) Assert.Fail("Délai dépassé : " + what); yield return null; Tick(); }
        }
        void Mark(string what) { log.WriteLine(string.Format(Inv, "{0:0.00} {1}", Time.realtimeSinceStartup - t0, what)); log.Flush(); }

        void Record(string name)
        {
            film = new Recorder($"{dir}/{name}_ecran.mp4", 1480, 666);
            back = new Recorder($"{dir}/{name}_piece.mp4", 640, 360);
            app.Ar.Camera.targetTexture = film.rt;
            wide.targetTexture = back.rt;
            log = new StreamWriter($"{dir}/{name}.txt");
            sound = app.Ar.Camera.gameObject.AddComponent<Sound>();
        }

        bool rolling;
        void Roll() { rolling = true; t0 = Time.realtimeSinceStartup; sound.on = true; film.asked = back.asked = 0; }

        void Cut(string name)
        {
            sound.on = rolling = false;
            Mark($"fin audio={AudioSettings.outputSampleRate}x{sound.channels}");
            app.Ar.Camera.targetTexture = null;
            wide.targetTexture = null;
            film.Finish();
            back.Finish();
            sound.Save($"{dir}/{name}.f32");
            log.Close();
            film = back = null;
        }

        // ------------------------------------------------------------------ décor

        GameObject Load(string name, int size, int layer)
        {
            var b = File.ReadAllBytes($"{dir}/{name}.mesh");
            int nv = BitConverter.ToInt32(b, 0), ni = BitConverter.ToInt32(b, 4);
            var f = new float[nv * 5];
            Buffer.BlockCopy(b, 8, f, 0, nv * 20);
            var idx = new int[ni];
            Buffer.BlockCopy(b, 8 + nv * 20, idx, 0, ni * 4);
            var v = new Vector3[nv];
            var uv = new Vector2[nv];
            for (int i = 0; i < nv; i++) { v[i] = new Vector3(f[i * 5], f[i * 5 + 1], f[i * 5 + 2]); uv[i] = new Vector2(f[i * 5 + 3], f[i * 5 + 4]); }
            var m = new Mesh { indexFormat = IndexFormat.UInt32, vertices = v, uv = uv, triangles = idx };
            m.RecalculateBounds();
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { filterMode = FilterMode.Trilinear, anisoLevel = 16 };
            tex.SetPixelData(File.ReadAllBytes($"{dir}/{name}.rgba"), 0);
            tex.Apply(true);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Cull", 0f);
            var g = new GameObject(name) { layer = layer };
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }

        [UnitySetUp]
        public IEnumerator Setup()
        {
            dir = Environment.GetEnvironmentVariable("VIDEO");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("tournage : définir VIDEO");
            port = 18091;
            var info = new ProcessStartInfo(Environment.GetEnvironmentVariable("NODE") ?? "node", "server.mjs") { WorkingDirectory = Path.GetFullPath("../../ar-server"), UseShellExecute = false, RedirectStandardOutput = true };
            info.EnvironmentVariables["PORT"] = port.ToString();
            server = Process.Start(info);
            server.StandardOutput.ReadLine();
            PlayerPrefs.DeleteAll();
            Application.targetFrameRate = 60;
            yield return SceneManager.LoadSceneAsync("ChameleoAR");
            app = ChameleoARApp.Instance;
            app.Net.SetServer("localhost:" + port);

            foreach (Transform t in app.Ar.SimulatedRoom)
            {
                t.GetComponent<Renderer>().enabled = false;
                if (t.name == "Mur") { t.position = new Vector3(-1.3f, 0.875f, 0.9f); t.localScale = new Vector3(1.2f, 1.75f, 0.3f); }
                if (t.name == "Table") { t.SetPositionAndRotation(new Vector3(2.35f, 0.22f, 1.35f), Quaternion.Euler(0f, -11.5f, 0f)); t.localScale = new Vector3(1f, 0.44f, 0.6f); }
            }
            Load("coque", 4096, RoomLayer);
            Load("meubles", 4096, RoomLayer);
            var marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
            marker.layer = RoomLayer;
            marker.transform.SetPositionAndRotation(new Vector3(0f, 0.016f, 0f), Quaternion.Euler(90f, 0f, 0f));
            marker.transform.localScale = Vector3.one * 0.24f;
            var png = new Texture2D(2, 2);
            png.LoadImage(File.ReadAllBytes("Assets/ChameleoAR/Marker/repere.png"));
            marker.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { mainTexture = png };
            UnityEngine.Object.FindFirstObjectByType<Light>().transform.rotation = Quaternion.Euler(48f, 80f, 0f);

            var cam = app.Ar.Camera;
            cam.fieldOfView = Fov;
            cam.backgroundColor = new Color(0.8f, 0.9f, 1f);                     // le ciel derrière la fenêtre
            if (Environment.GetEnvironmentVariable("SANS_PERSONNE") == "1") cam.cullingMask &= ~(1 << PersonLayer);
            wide = new GameObject("Autour du téléphone").AddComponent<Camera>();
            wide.gameObject.AddComponent<UniversalAdditionalCameraData>();
            wide.cullingMask = (1 << RoomLayer) | (1 << PersonLayer);
            wide.clearFlags = CameraClearFlags.SolidColor;
            wide.backgroundColor = cam.backgroundColor;
            float m11 = 1f / (1080f / 666f * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad));
            var p = Matrix4x4.Perspective(60f, 16f / 9f, 0.05f, 30f);
            p.m11 = m11; p.m00 = m11 / (16f / 9f); p.m12 = -70f / 540f;                       // l'écran du téléphone est à 70 px au-dessus du centre
            wide.projectionMatrix = p;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Down()
        {
            if (film != null) Cut("interrompu");
            foreach (var e in extras) e.Close();
            extras.Clear();
            if (app) app.Net.Close();
            if (server != null && !server.HasExited) server.Kill();
            yield return null;
        }

        IEnumerator Join(string name, Vector3 where, int ch)
        {
            var e = new Extra { pos = where, goal = where, aim = Vector3.up * 1.2f + Vector3.back * 2f };
            var t = e.Open(port, name, app.Net.Hello.code);
            while (!t.IsCompleted) { yield return null; Tick(); }
            e.body = Load("personne", 1024, PersonLayer).transform;
            extras.Add(e);
            e.Send("{\"t\":\"aligned\",\"ok\":true}");
            e.Send($"{{\"t\":\"char\",\"c\":\"{Cast.Keys[ch]}\"}}");
        }

        IEnumerator Enter()
        {
            at = atGoal = new Vector3(0.35f, 1.5f, -2.1f);
            look = lookGoal = new Vector3(-0.6f, 0.5f, 0.6f);
            app.UI.SetName("Marwan");
            app.UI.Enter("");
            yield return Until(() => app.UI.Screen == "arena", 8f, "écran d'arène");
        }

        void Press(string label)
        {
            foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
            {
                var t = b.GetComponentInChildren<TMPro.TextMeshProUGUI>();
                if (t && t.text == label) { b.onClick.Invoke(); return; }
            }
            Assert.Fail("bouton introuvable : " + label);
        }

        Vector3 Chest(int id) { var a = C.Avatar(id); return a ? a.Chest : lookGoal; }
        IEnumerator Fire(bool grab = false) => Until(() => C.Abilities.Use(Slot.Tongue, grab), 1.2f, "langue rechargée");

        // ------------------------------------------------------------------ scènes

        [UnityTest, Timeout(120000)]
        public IEnumerator Duel()
        {
            Record("duel");
            yield return Enter();
            yield return Run(1f);
            Roll();
            Mark("scan");
            yield return Run(1.4f);
            lookGoal = new Vector3(0.1f, 0f, 0.1f);
            yield return Run(1.5f);
            Mark("pose");
            C.Lobby.SendArena(C.Lobby.Survey(2.75f, Vector3.zero, out _));
            yield return Until(() => C.Lobby.Arena != null, 3f, "arène");
            lookGoal = new Vector3(0.2f, 0.85f, 1.4f);
            var custom = C.Lobby.Custom;
            custom.hp = 70; custom.score = 1; custom.respawn = false; custom.time = 90;
            C.Lobby.SetMode("creatif");
            yield return Join("Léa", new Vector3(0.75f, 1.3f, 1.25f), 0);
            var lea = extras[0];
            Mark("salon");
            for (int i = 1; i < 4; i++) { yield return Run(0.55f); C.Lobby.SetChar(i); }
            yield return Run(0.5f);
            lea.Send("{\"t\":\"ready\",\"ok\":true}");
            C.Lobby.SetReady(true);
            yield return Until(() => string.IsNullOrEmpty(C.Lobby.State.block), 4f, "prêts : " + C.Lobby.State.block);
            yield return Run(0.4f);
            C.Lobby.StartMatch();
            yield return Until(() => C.Match.Phase == "countdown", 4f, "compte à rebours");
            Mark("compte");
            int foe = -1;
            foreach (var p in C.Lobby.State.players) if (p.id != C.MyId) foe = p.id;
            lookGoal = new Vector3(0.75f, 0.8f, 1.25f);
            yield return Until(() => { if (C.Avatar(foe) && C.Avatar(foe).Visible) lookGoal = Chest(foe); lea.aim = Cam.position + Vector3.down * 0.25f; return C.Match.Phase == "live"; }, 8f, "combat");

            float live = Time.time;
            bool Hold() { if (C.Avatar(foe) && C.Avatar(foe).Visible) lookGoal = Chest(foe); lea.aim = Cam.position + Vector3.down * 0.25f; return true; }
            IEnumerator For(float s) => Until(() => Hold() && Time.time - live >= s, 20f, "plan");

            yield return For(0.7f); Mark("langue"); yield return Fire();
            yield return For(1.25f); lea.Act("tongue");
            lea.goal = new Vector3(0.35f, 1.3f, 1.35f);
            yield return For(2.75f); Mark("bouclier"); lea.Act("shield");
            yield return For(2.95f); yield return Fire();
            yield return For(3.85f); Mark("grappin"); yield return Fire(true);
            yield return For(5.2f); Mark("abri");
            lea.speed = 1.5f; lea.goal = new Vector3(-0.35f, 1.3f, 2.0f);
            yield return For(5.75f); lea.goal = new Vector3(-1.6f, 1.3f, 1.95f);
            yield return For(7.6f);
            Mark("prisme"); Assert.IsTrue(C.Abilities.Use(Slot.Power), "Prisme refusé");
            lookGoal = new Vector3(-1.45f, 0.75f, 1.9f);
            yield return Run(1.3f);
            atGoal = new Vector3(1.65f, 1.45f, -0.5f);
            Mark("contourne");
            yield return Until(() => { lookGoal = new Vector3(lea.pos.x, 0.75f, lea.pos.z); return C.Avatar(foe).Visible && !C.Avatar(foe).State.hid; }, 6f, "revoir l'adversaire");
            float next = Time.time + 0.45f;
            Mark("final");
            yield return Until(() =>
            {
                Hold();
                if (C.Match.Phase != "live") return true;
                if (Time.time >= next && C.Abilities.Use(Slot.Tongue)) next = Time.time + 1.05f;
                return false;
            }, 9f, "victoire");
            Mark("victoire");
            yield return Run(3.2f);
            Cut("duel");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Equipes()
        {
            yield return Enter();
            C.Lobby.SendArena(C.Lobby.Survey(3f, Vector3.zero, out _));
            C.Lobby.SetMode("equipe");
            C.Lobby.SetChar(2);
            yield return Join("Léa", new Vector3(0.95f, 1.3f, 1.5f), 0);
            yield return Join("Noé", new Vector3(-1.0f, 1.3f, -0.35f), 1);
            yield return Join("Sam", new Vector3(-0.15f, 1.25f, 1.95f), 3);
            Extra lea = extras[0], noe = extras[1], sam = extras[2];
            noe.Send("{\"t\":\"team\",\"n\":0}"); lea.Send("{\"t\":\"team\",\"n\":1}"); sam.Send("{\"t\":\"team\",\"n\":1}"); C.Lobby.SetTeam(0);
            yield return Run(0.4f);
            foreach (var e in extras) e.Send("{\"t\":\"ready\",\"ok\":true}");
            C.Lobby.SetReady(true);
            yield return Until(() => string.IsNullOrEmpty(C.Lobby.State.block), 4f, "prêts");
            C.Lobby.StartMatch();
            int Id(string n) { foreach (var p in C.Lobby.State.players) if (p.name == n) return p.id; return -1; }
            int idL = Id("Léa"), idS = Id("Sam");
            Vector3 foes = new Vector3(0.35f, 1.0f, 1.7f);
            void Aims() { noe.aim = foes; lea.aim = sam.aim = Cam.position + Vector3.down * 0.25f; }
            at = atGoal = new Vector3(0.25f, 1.5f, -2.2f);
            lookGoal = new Vector3(0.1f, 0.7f, 1.2f);
            yield return Until(() => { Aims(); return C.Match.Phase == "live"; }, 9f, "combat");
            Record("equipes");
            yield return Run(0.3f);
            Roll();
            float live = Time.time;
            Vector3 focus = lookGoal;
            IEnumerator For(float s) => Until(() => { Aims(); lookGoal = focus; return Time.time - live >= s; }, 20f, "plan");
            Mark("equipe");
            focus = new Vector3(0.15f, 0f, -0.1f);
            yield return For(0.8f); Mark("plante"); Assert.IsTrue(C.Abilities.Use(Slot.Power), "mur végétal refusé");
            focus = new Vector3(0.1f, 0.65f, 1.0f);
            yield return For(1.8f); lea.Act("tongue");
            yield return For(2.2f); sam.Act("tongue");
            atGoal = new Vector3(0.75f, 1.5f, -2.0f);
            yield return For(3.0f); Mark("onde"); noe.aim = new Vector3(0.4f, 0f, 1.7f); noe.Act("power");
            yield return For(4.2f); focus = Chest(idS); yield return For(4.6f); yield return Fire(); noe.aim = new Vector3(sam.pos.x, 1f, sam.pos.z); noe.Act("tongue");
            yield return For(5.6f); Mark("dome"); lea.Act("power");
            focus = Chest(idL);
            yield return For(6.3f); yield return Fire();
            yield return For(8.3f);
            Cut("equipes");
        }

        // ------------------------------------------------------------------ nouveautés : chaque effet est confirmé par le serveur

        readonly List<string> seen = new List<string>();
        void Listen()
        {
            seen.Clear();
            C.HitLanded += (n, blocked) => { seen.Add(C.LastHit); Mark($"coup {C.LastHit} {n:0}"); };
            C.Noticed += n => { seen.Add(n); Mark("avis " + n); };
            C.Net.Snapshot += s => { foreach (var e in s.ev) { seen.Add(e.k); Mark($"serveur {e.k} {e.s} de {e.a} vers {e.b} en {e.p}"); } };
        }

        /// <summary>Les premiers rendus figent l'image assez longtemps pour déclencher la pause de sécurité : on les fait avant de tourner.</summary>
        IEnumerator Warm()
        {
            app.Ar.Camera.Render();
            wide.Render();
            yield return Run(1f);
            yield return Until(() => !C.Last.paused, 6f, "reprise");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Nouveautes()
        {
            yield return Enter();
            C.Lobby.SendArena(C.Lobby.Survey(2.75f, Vector3.zero, out _));
            C.Lobby.Custom.hp = 120; C.Lobby.Custom.score = 0; C.Lobby.Custom.respawn = true; C.Lobby.Custom.time = 120;
            C.Lobby.SetMode("creatif");
            C.Lobby.SetChar(3);
            yield return Join("Léa", new Vector3(0.75f, 1.3f, 1.25f), 0);
            var lea = extras[0];
            yield return Run(0.4f);
            lea.Send("{\"t\":\"ready\",\"ok\":true}");
            C.Lobby.SetReady(true);
            yield return Until(() => string.IsNullOrEmpty(C.Lobby.State.block), 4f, "prêts : " + C.Lobby.State.block);
            C.Lobby.StartMatch();
            int foe = -1;
            foreach (var p in C.Lobby.State.players) if (p.id != C.MyId) foe = p.id;
            lookGoal = new Vector3(0.75f, 0.8f, 1.25f);
            bool Hold() { if (C.Avatar(foe) && C.Avatar(foe).Visible) lookGoal = Chest(foe); lea.aim = Cam.position + Vector3.down * 0.25f; return true; }
            yield return Until(() => Hold() && C.Match.Phase == "live", 9f, "combat");
            Record("nouveau");
            yield return Warm();
            float live = Time.time;
            IEnumerator For(float s) => Until(() => Hold() && Time.time - live >= s, 20f, "plan");
            Roll();
            Listen();
            yield return For(0.9f); Mark("contre");
            yield return For(1.5f); lea.Act("tongue");
            yield return Run(0.05f); C.Abilities.Use(Slot.Shield);
            yield return For(2.7f); yield return Fire();
            yield return For(4.0f); Mark("surprise"); Assert.IsTrue(C.Abilities.Use(Slot.Camo), "camouflage refusé");
            lea.speed = 0.7f; lea.goal = new Vector3(0.2f, 1.3f, 1.4f);
            yield return For(5.7f); yield return Fire();
            yield return For(7.3f);
            Mark("luciole");
            yield return Until(() => Hold() && C.Firefly.Shown, 8f, "luciole");
            Mark("apparue");
            float since = Time.time;
            lea.Act("tongue");
            yield return Until(() =>
            {
                if (!C.Firefly.Shown) return true;
                lookGoal = C.Firefly.Position;
                if (Time.time - since > 1.7f && C.Firefly.Aimed) C.Abilities.Use(Slot.Tongue);
                return false;
            }, 11f, "luciole prise");
            Mark("prise");
            yield return Run(1.7f);
            Cut("nouveau");
            CollectionAssert.Contains(seen, "Contre parfait !");
            CollectionAssert.Contains(seen, "ambush");
            Assert.IsTrue(seen.Exists(x => x.StartsWith("Luciole")), "luciole prise par la langue");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator NouveauxCombos()
        {
            yield return Enter();
            C.Lobby.SendArena(C.Lobby.Survey(3f, Vector3.zero, out _));
            C.Lobby.SetMode("equipe");
            C.Lobby.SetChar(2);
            yield return Join("Léa", new Vector3(1.05f, 1.3f, 1.5f), 0);
            yield return Join("Noé", new Vector3(-1.0f, 1.3f, -0.55f), 1);
            yield return Join("Sam", new Vector3(-0.05f, 1.25f, 1.95f), 2);
            yield return Join("Zoé", new Vector3(1.75f, 1.3f, -0.55f), 3);
            Extra lea = extras[0], noe = extras[1], sam = extras[2], zoe = extras[3];
            C.Lobby.SetTeam(0);
            noe.Send("{\"t\":\"team\",\"n\":0}"); zoe.Send("{\"t\":\"team\",\"n\":0}"); lea.Send("{\"t\":\"team\",\"n\":1}"); sam.Send("{\"t\":\"team\",\"n\":1}");
            yield return Run(0.4f);
            foreach (var e in extras) e.Send("{\"t\":\"ready\",\"ok\":true}");
            C.Lobby.SetReady(true);
            yield return Until(() => string.IsNullOrEmpty(C.Lobby.State.block), 4f, "prêts : " + C.Lobby.State.block);
            C.Lobby.StartMatch();
            int idS = -1;
            foreach (var p in C.Lobby.State.players) if (p.name == "Sam") idS = p.id;
            Vector3 ally = new Vector3(0.35f, 1.0f, 1.7f), focus = new Vector3(0.1f, 0.7f, 1.2f);
            void Aims() { noe.aim = zoe.aim = ally; lea.aim = sam.aim = Cam.position + Vector3.down * 0.25f; lookGoal = focus; }
            at = atGoal = new Vector3(0.25f, 1.5f, -2.2f);
            yield return Until(() => { Aims(); return C.Match.Phase == "live"; }, 9f, "combat");
            Record("combos");
            yield return Warm();
            float live = Time.time;
            IEnumerator For(float s) => Until(() => { Aims(); return Time.time - live >= s; }, 20f, "plan");
            Roll();
            Listen();
            yield return For(0.7f); Mark("onde"); ally = noe.aim = new Vector3(0.15f, 0f, 0.3f); yield return Run(0.1f); noe.Act("power");
            focus = new Vector3(0.15f, 0f, -0.1f);
            yield return For(2.0f); Mark("mur"); Assert.IsTrue(C.Abilities.Use(Slot.Power), "mur végétal refusé");
            focus = new Vector3(0.1f, 0.65f, 1.0f);
            yield return For(3.1f); sam.Act("tongue");
            yield return For(5.4f); Mark("cache"); sam.Act("camo"); ally = new Vector3(0.35f, 1.0f, 1.7f);
            focus = new Vector3(sam.pos.x, 0.75f, sam.pos.z);
            yield return For(6.3f); Mark("prisme"); zoe.Act("power");
            yield return For(7.4f); yield return Fire();
            yield return For(9.6f);
            Cut("combos");
            CollectionAssert.Contains(seen, "thorns");
            foreach (var v in C.Avatars) if (v.Visible) Assert.AreEqual(C.TeamOf(v.Id) == C.MyTeam, v.SeeThrough, "seuls les équipiers proches sont transparents : " + v.name);
            CollectionAssert.Contains(seen, "combo");
        }
    }
}
