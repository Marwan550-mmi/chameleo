using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>Pause (Échap ou P sur le clavier de la télévision) : le jeu s'arrête, Entrée reprend, A revient à l'accueil.</summary>
    public class PauseMenu : MonoBehaviour
    {
        GameObject overlay;
        public bool Paused { get; private set; }

        void Start()
        {
            var canvas = UIFactory.ScreenCanvas("Pause", 40, transform);
            overlay = UIFactory.Panel(canvas.transform, "Voile", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.06f, 0.7f), false).gameObject;
            var card = UITheme.Card(overlay.transform, "Carte", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 330f));
            UIFactory.Label(card.transform, "Titre", "Pause", 80, UITheme.Gold, TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -90f), new Vector2(0f, 100f), FontStyle.Bold);
            UIFactory.Label(card.transform, "Aide", "Entrée : reprendre\nA : revenir à l'accueil", 32, UITheme.Text, TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0.6f), Vector2.zero, Vector2.zero);
            overlay.SetActive(false);
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (!Paused && (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame)) Set(true);
            else if (Paused && (k.enterKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame)) Set(false);
            else if (Paused && k.aKey.wasPressedThisFrame) { Set(false); SceneManager.LoadScene("Accueil"); }
        }

        void Set(bool on)
        {
            Paused = on;
            overlay.SetActive(on);
            Time.timeScale = on ? 0f : 1f;
            AudioListener.pause = on;
        }

        void OnDestroy() { if (Paused) { Time.timeScale = 1f; AudioListener.pause = false; } }
    }
}
