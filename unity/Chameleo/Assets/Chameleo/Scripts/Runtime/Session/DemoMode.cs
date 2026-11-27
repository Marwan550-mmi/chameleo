using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>
    /// Mode démo (présentation sur la télévision, vérification) : lancé avec « -chameleo-demo », la partie démarre seule
    /// avec quatre bots. Options : « -chameleo-palier N » (reprise au palier N, 1 à 8), « -chameleo-captures DOSSIER »
    /// (une capture d'écran toutes les 4 s), « -chameleo-quitter S » (ferme le jeu après S secondes).
    /// </summary>
    public class DemoMode : MonoBehaviour
    {
        const string Level = "Niveau02_ChutesEmeraude";
        string captures;
        int palier;
        float quitAfter;
        int shot;
        bool autostart;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            bool demo = System.Array.IndexOf(args, "-chameleo-demo") >= 0;
            if (!demo && Arg(args, "-chameleo-captures") == null) return;
            var go = new GameObject("ModeDemo");
            DontDestroyOnLoad(go);
            var d = go.AddComponent<DemoMode>();
            d.autostart = demo;
            d.captures = Arg(args, "-chameleo-captures");
            int.TryParse(Arg(args, "-chameleo-palier") ?? "1", out d.palier);
            float.TryParse(Arg(args, "-chameleo-quitter") ?? "0", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d.quitAfter);
            if (demo) LevelDirector.DefaultHumanWhenAlone = false;
        }

        static string Arg(string[] args, string key)
        {
            int i = System.Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        IEnumerator Start()
        {
            if (!string.IsNullOrEmpty(captures)) { Directory.CreateDirectory(captures); StartCoroutine(Shots()); }
            if (quitAfter > 0f) StartCoroutine(QuitLater());
            if (!autostart) yield break;
            yield return new WaitForSeconds(2f);
            if (SceneManager.GetActiveScene().name != Level) SceneManager.LoadScene(Level);
            yield return null;
            yield return new WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4);
            if (palier > 1) LevelDirector.Current.JumpToZone(Mathf.Clamp(palier - 1, 0, 7), true);
            if (ScreenFader.Instance) StartCoroutine(ScreenFader.Instance.Fade(0f, 0.3f));
        }

        IEnumerator Shots()
        {
            while (true)
            {
                yield return new WaitForSeconds(4f);
                ScreenCapture.CaptureScreenshot(Path.Combine(captures, $"demo_{shot++:000}.png"));
            }
        }

        IEnumerator QuitLater()
        {
            yield return new WaitForSecondsRealtime(quitAfter);
            Application.Quit();
        }
    }
}
