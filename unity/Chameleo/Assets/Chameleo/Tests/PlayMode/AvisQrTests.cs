using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Chameleo.Tests
{
    /// <summary>
    /// QR code des avis des joueurs : l'image tirée du fichier fourni est chargée et affichée dans son panneau (« Donnez-nous votre
    /// avis ! »), distinct du QR code de connexion des manettes. Le rendu est enregistré (Logs/qr_avis_mac.png) pour vérifier,
    /// hors d'Unity, qu'il reste lisible par un téléphone.
    /// </summary>
    public class AvisQrTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() => TestKit.Teardown();

        [UnityTest]
        public IEnumerator Le_QR_code_des_avis_s_affiche_lisible_et_distinct_des_manettes()
        {
            var image = FeedbackQrPanel.Image;
            Assert.IsNotNull(image, "image du QR code des avis présente dans le jeu (Resources/Chameleo/Avis)");
            Assert.AreEqual(512, image.width, "image tirée du SVG fourni, 512 px");

            var camGo = TestKit.Empty("Camera_Avis", new Vector3(0f, 0f, -10f));
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.1f, 0.09f);
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            var canvasGo = TestKit.Empty("Canevas_Avis", Vector3.zero);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var panel = FeedbackQrPanel.Create(canvas.transform, new Vector2(0.5f, 0.5f), Vector2.zero, 300f);
            Assert.IsNotNull(panel, "panneau d'avis créé");
            var qr = panel.GetComponentInChildren<RawImage>();
            Assert.AreSame(image, qr.texture, "le panneau affiche l'image du fichier fourni");
            var title = panel.GetComponentInChildren<TMP_Text>();
            StringAssert.Contains("Donnez-nous votre avis", title.text);
            Assert.IsNull(panel.GetComponent<JoinQrPanel>(), "ce n'est pas le QR code de connexion des manettes");
            Assert.IsNull(panel.GetComponentInChildren<JoinQrPanel>());

            yield return null;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            shot.Apply();
            RenderTexture.active = previous;
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes("Logs/qr_avis_mac.png", shot.EncodeToPNG());
            Object.Destroy(shot);
            cam.targetTexture = null;
            rt.Release();
        }
    }
}
