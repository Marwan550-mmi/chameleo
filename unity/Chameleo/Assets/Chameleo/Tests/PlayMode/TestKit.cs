using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Tests
{
    /// <summary>Terrain d'essai et caméléons pilotés par des commandes programmées (comme un joueur humain).</summary>
    public static class TestKit
    {
        public static readonly List<GameObject> Created = new List<GameObject>();
        static CharacterRoster roster;

        public static void Setup()
        {
            AudioManager.Muted = true;
            GameSession.NetworkEnabled = false;
            LevelDirector.DefaultHumanWhenAlone = false;
            AffectionGauge.Reset();
            TrialTeaser.ForgetSeen();
            Time.timeScale = 1f;
            Application.targetFrameRate = 120;
            roster = CharacterRoster.CreateDefault();
            Physics.IgnoreLayerCollision(Layers.Character, Layers.Character, true);
        }

#if UNITY_EDITOR
        static bool screenChanged;
        static uint savedWidth, savedHeight;
#endif

        /// <summary>
        /// Écran de télévision (16:9 par défaut) au lieu des 640x480 de l'éditeur en mode batch : les portraits de l'équipe relèvent
        /// le bas de l'image comme dans le navigateur, donc les blocages de cadrage propres au navigateur se voient aussi en test.
        /// </summary>
        public static IEnumerator TvScreen(int width = 1280, int height = 720)
        {
#if UNITY_EDITOR
            if (!screenChanged)
            {
                // taille réellement rendue (l'éditeur en mode batch annonce une autre résolution que les 640x480 utilisés)
                savedWidth = (uint)Screen.width;
                savedHeight = (uint)Screen.height;
                screenChanged = true;
            }
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "Chameleo TV");
#endif
            yield return null;
            yield return null;
            Debug.Log($"ECRAN_TEST {Screen.width}x{Screen.height} (demandé {width}x{height})");
        }

        /// <summary>
        /// Photo de l'écran entier, interface comprise (Logs/Critique, hors du dépôt), à la vraie place de la caméra de jeu : l'éditeur en mode
        /// batch ne sait pas photographier l'écran, l'interface passe donc par la caméra le temps d'une image.
        /// </summary>
        public static void Photo(string name)
        {
            var cam = Camera.main;
            var target = new RenderTexture(Screen.width, Screen.height, 24);
            var canvases = new System.Collections.Generic.List<Canvas>();
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) canvases.Add(c);
            cam.targetTexture = target;
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + 0.05f; }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = target;
            var shot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            cam.targetTexture = null;
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
            Canvas.ForceUpdateCanvases();
            System.IO.Directory.CreateDirectory("Logs/Critique");
            System.IO.File.WriteAllBytes($"Logs/Critique/{name}.jpg", shot.EncodeToJPG(88));
            UnityEngine.Object.Destroy(shot);
            UnityEngine.Object.Destroy(target);
        }

        /// <summary>Rend à l'éditeur la résolution d'avant TvScreen (les tests des autres maps gardent leur format).</summary>
        public static void RestoreScreen()
        {
#if UNITY_EDITOR
            if (!screenChanged) return;
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(savedWidth, savedHeight, "Chameleo TV");
            screenChanged = false;
            Debug.Log($"ECRAN_TEST rendu {savedWidth}x{savedHeight}");
#endif
        }

        public static void Teardown()
        {
            foreach (var go in Created) if (go) UnityEngine.Object.Destroy(go);
            Created.Clear();
            foreach (var c in ChameleonCharacter.All.ToArray()) if (c) UnityEngine.Object.Destroy(c.gameObject);
            Time.timeScale = 1f;
        }

        public static GameObject Ground(Vector3 center, Vector3 size)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "Sol_Test";
            g.layer = Layers.Ground;
            g.transform.position = center;
            g.transform.localScale = size;
            Created.Add(g);
            return g;
        }

        public static GameObject FlatGround(float size = 80f) => Ground(new Vector3(0f, -0.5f, 0f), new Vector3(size, 1f, size));

        public static ChameleonCharacter Spawn(CharacterId id, Vector3 position, out ProgrammableInputSource input)
        {
            var c = LevelDirector.CreateCharacter(roster.Get(id), roster.stats);
            c.Teleport(position, Quaternion.identity);
            input = new ProgrammableInputSource(ControllerKind.Scripted);
            c.SetHumanInput(input);
            Created.Add(c.gameObject);
            return c;
        }

        public static GameObject Empty(string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            Created.Add(go);
            return go;
        }

        public static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        public static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            float end = Time.time + timeout;
            while (!condition() && Time.time < end) yield return null;
        }

        /// <summary>Maintient un bouton deux images puis le relâche (un appui, comme un doigt sur l'écran).</summary>
        public static IEnumerator Press(Action<bool> button)
        {
            button(true);
            yield return null;
            yield return null;
            button(false);
            yield return null;
        }

        public static float Horizontal(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
