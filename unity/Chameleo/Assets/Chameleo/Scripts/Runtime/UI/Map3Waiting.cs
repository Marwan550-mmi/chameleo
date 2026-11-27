using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>Scène d'arrivée de la transition : la map 3 n'est pas encore construite (en attente des deux GLB).</summary>
    public class Map3Waiting : MonoBehaviour
    {
        void Start()
        {
            StartCoroutine(ScreenFader.Instance.Fade(0f, 1.2f));
            var canvas = UIFactory.ScreenCanvas("Map3", 5, transform);
            UIFactory.Panel(canvas.transform, "Fond", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.05f, 0.04f, 0.12f, 1f), false);
            UIFactory.Label(canvas.transform, "Titre", "Map 3 — Les grottes de cristal", 80, new Color(0.7f, 0.8f, 1f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1600f, 120f), FontStyle.Bold);
            UIFactory.Label(canvas.transform, "Texte", "Cette map sera construite à partir des deux modèles GLB, une fois la map 2 validée.\nEntrée : retour à l'accueil", 34, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1600f, 120f));
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k != null && k.enterKey.wasPressedThisFrame && Application.CanStreamedLevelBeLoaded("Accueil")) SceneManager.LoadScene("Accueil");
        }
    }
}
