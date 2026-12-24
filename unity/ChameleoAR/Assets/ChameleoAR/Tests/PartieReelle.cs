using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace Chameleo.AR.Tests
{
    /// <summary>
    /// Le vrai client contre le vrai serveur (ar-server/server.mjs), dans la pièce factice : accueil → arène → salon → combat.
    /// Captures dans Logs/captures. Ne remplace pas un essai sur téléphones : la caméra, ARCore et le repère n'y sont pas.
    /// </summary>
    public class PartieReelle
    {
        const int Port = 18090;
        Process server;
        ChameleoARApp app;
        ARCombatManager C => app.Combat;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            string node = Environment.GetEnvironmentVariable("NODE") ?? "node";
            var info = new ProcessStartInfo(node, "server.mjs") { WorkingDirectory = Path.GetFullPath("../../ar-server"), UseShellExecute = false, RedirectStandardOutput = true };
            info.EnvironmentVariables["PORT"] = Port.ToString();
            server = Process.Start(info);
            server.StandardOutput.ReadLine();
            PlayerPrefs.DeleteAll();
            yield return SceneManager.LoadSceneAsync("ChameleoAR");
            app = ChameleoARApp.Instance;
            app.Net.SetServer("localhost:" + Port);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Down() { if (app) app.Net.Close(); if (!server.HasExited) server.Kill(); yield return null; }

        static IEnumerator Until(Func<bool> ok, float max, string what)
        {
            float end = Time.realtimeSinceStartup + max;
            while (!ok()) { if (Time.realtimeSinceStartup > end) Assert.Fail("Délai dépassé : " + what); yield return null; }
        }

        IEnumerator Shot(string name)
        {
            yield return null;
            var cam = app.Ar.Camera;
            var rt = new RenderTexture(1920, 864, 24) { antiAliasing = 4 };              // 20:9, comme un téléphone à l'horizontale
            cam.targetTexture = rt;
            yield return null;
            yield return null;
            cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            Directory.CreateDirectory("Logs/captures");
            File.WriteAllBytes($"Logs/captures/{name}.png", t.EncodeToPNG());
            UnityEngine.Object.Destroy(t);
            UnityEngine.Object.Destroy(rt);
        }

        void LookAt(Vector3 world) => app.Ar.Camera.transform.rotation = Quaternion.LookRotation(world - app.Ar.Camera.transform.position);
        ChameleonAvatar Foe() { foreach (var a in C.Avatars) if (a.Visible && a.State.alive && C.TeamOf(a.Id) != C.MyTeam) return a; return null; }

        IEnumerator ToLobby()
        {
            app.UI.SetName("Marwan");
            app.UI.Enter("");
            yield return Until(() => app.UI.Screen == "arena", 8f, "écran d'arène");
            app.Ar.Camera.transform.position = new Vector3(0f, 1.4f, -2.1f);
            LookAt(new Vector3(0f, 0.6f, 1f));
        }

        IEnumerator Place()
        {
            C.Lobby.SendArena(C.Lobby.Survey(2.5f, Vector3.zero, out _));
            yield return Until(() => app.UI.Screen == "lobby", 4f, "salon");
        }

        IEnumerator Go()
        {
            C.Lobby.SetReady(true);
            yield return Until(() => string.IsNullOrEmpty(C.Lobby.State.block), 4f, "prêts");
            C.Lobby.StartMatch();
            yield return Until(() => C.Match.Phase == "countdown", 4f, "compte à rebours");
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator Duel_ContreUnRobot()
        {
            yield return Until(() => app.UI.Screen == "home", 5f, "accueil");
            yield return Shot("1_accueil");
            yield return ToLobby();
            yield return Shot("2_arene");
            yield return Place();
            Assert.Greater(C.Lobby.Arena.rects.Length, 0, "le mur et la table sont relevés");
            C.Lobby.SetChar(1);
            C.Lobby.AddBot(true);
            yield return Until(() => C.Lobby.State.players.Length == 2, 4f, "robot");
            yield return Shot("3_salon");
            yield return Go();
            yield return new WaitForSeconds(1f);
            yield return Shot("4_compte_a_rebours");
            yield return Until(() => C.Match.Phase == "live", 8f, "combat");
            yield return Until(() => Foe(), 4f, "adversaire visible");

            LookAt(Foe().transform.position);
            Assert.IsTrue(C.Abilities.Use(Slot.Power), "onde de lenteur");
            yield return Until(() => C.Last.areas.Length > 0, 2f, "onde posée");
            yield return new WaitForSeconds(0.6f);
            LookAt(C.Shared.TransformPoint(C.Last.areas[0].p) + Vector3.up * 0.4f);
            yield return Shot("5b_onde");
            float landed = 0f;
            C.HitLanded += (n, _) => landed += n;
            bool shot = false;
            float end = Time.time + 22f;
            while (Time.time < end && landed < 40f && C.Match.Phase == "live")
            {
                var f = Foe();
                if (f) { LookAt(f.Chest); if (C.Abilities.Use(Slot.Tongue) && !shot) { shot = true; yield return new WaitForSeconds(0.12f); yield return Shot("5_langue"); } }
                yield return null;
            }
            Assert.IsTrue(shot, "la langue est partie");
            Assert.Greater(landed, 0f, "au moins un coup validé par le serveur");
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator Equipes_QuatrePouvoirsEtPause()
        {
            yield return ToLobby();
            yield return Place();
            C.Lobby.SetMode("equipe");
            for (int i = 0; i < 7; i++) C.Lobby.AddBot(true);
            yield return Until(() => C.Lobby.State.players.Length == 8, 4f, "huit joueurs");
            yield return Shot("6_salon_huit");
            yield return Go();
            yield return Until(() => C.Match.Phase == "live", 8f, "combat");
            var seen = new HashSet<string>();
            float end = Time.time + 26f;
            while (Time.time < end && seen.Count < 3)
            {
                var s = C.Last;
                var f = Foe();
                if (f) LookAt(f.Chest);
                foreach (var a in s.areas) if (a.left > 2.5f && a.left < 8f && !seen.Contains(a.k))
                {
                    seen.Add(a.k);
                    yield return new WaitForSeconds(0.6f);
                    LookAt(C.Shared.TransformPoint(a.p) + Vector3.up * 0.7f);
                    yield return Shot("7_" + a.k);
                    break;
                }
                yield return null;
            }
            Assert.GreaterOrEqual(seen.Count, 2, "les pouvoirs des robots apparaissent : " + string.Join(", ", seen));
            app.Ar.SimulateLoss = true;                                          // je suis le seul humain : tout s'arrête
            yield return Until(() => C.Last.paused, 3f, "pause automatique");
            yield return Shot("8_pause");
            app.Ar.SimulateLoss = false;
            yield return Until(() => !C.Last.paused, 5f, "reprise");
            C.Lobby.BackToLobby();
            yield return Until(() => app.UI.Screen == "lobby", 4f, "retour au salon");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Luciole_AttrapeeAvecLaLangue()
        {
            yield return ToLobby();
            yield return Place();
            C.Lobby.SetMode("equipe");
            C.Lobby.AddBot(true);
            yield return Until(() => C.Lobby.State.players.Length == 2, 4f, "robot");
            yield return Go();
            yield return Until(() => C.Match.Phase == "live", 8f, "combat");
            bool shot = false, mine = false;
            C.Noticed += n => mine |= n.StartsWith("Luciole");
            float end = Time.realtimeSinceStartup + 40f;
            while (!mine && Time.realtimeSinceStartup < end)
            {
                if (C.Firefly.Shown)
                {
                    LookAt(C.Firefly.Position);
                    if (!shot) { shot = true; yield return new WaitForSeconds(0.5f); yield return Shot("10_luciole"); }
                    if (C.Firefly.Shown && C.Firefly.Aimed) C.Abilities.Use(Slot.Tongue);
                }
                yield return null;
            }
            Assert.IsTrue(shot, "la luciole apparaît dans la pièce");
            Assert.IsTrue(mine, "la langue l'attrape, sur décision du serveur");
            yield return Until(() => !C.Firefly.Shown, 3f, "elle disparaît une fois prise");
            LookAt(C.Ar.Camera.transform.position + Vector3.forward);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Scan_SilhouetteDerriereLeMur()
        {
            yield return ToLobby();
            C.Lobby.SendArena(C.Lobby.Survey(3f, Vector3.zero, out _));
            yield return Until(() => app.UI.Screen == "lobby", 4f, "salon");
            C.Lobby.SetChar(3);                                                      // Caléane : Prisme
            C.Lobby.AddBot(true);
            yield return Until(() => C.Lobby.State.players.Length == 2, 4f, "robot");
            yield return Go();
            yield return Until(() => C.Match.Phase == "live", 8f, "combat");
            var wall = new Vector3(-1.75f, 1.2f, 0.2f);
            float nextMove = 0f;
            yield return Until(() =>
            {
                bool hidden = C.Last.players[0].hid || C.Last.players[1].hid;
                if (hidden) return C.Abilities.Use(Slot.Power);                               // refusé tant que la sécurité ou une entrave l'interdit
                var f = Foe();
                if (f && Time.time > nextMove)                                              // je me place pour que le mur nous sépare
                {
                    nextMove = Time.time + 2.5f;
                    var d = wall - f.transform.position; d.y = 0f;
                    app.Ar.Camera.transform.position = wall + d.normalized * 0.9f;
                    LookAt(wall);
                }
                return false;
            }, 40f, "adversaire masqué par le mur, puis Prisme");
            yield return Until(() => C.Last.marks.Length > 0, 3f, "marque reçue");
            yield return new WaitForSeconds(0.4f);
            LookAt(C.Shared.TransformPoint(C.Last.marks[0].p) - Vector3.up * 0.5f);
            yield return Shot("9_prisme");
        }
    }
}
