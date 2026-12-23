using UnityEngine;

namespace Chameleo.AR
{
    /// <summary>Déroulé d'une partie, tel que le serveur l'annonce : compte à rebours, manches, pause, fin. Aucune règle ici.</summary>
    public class MatchManager : MonoBehaviour
    {
        public string Phase { get; private set; } = "lobby";
        public float Left { get; private set; }
        public int Round { get; private set; }
        public bool Paused { get; private set; }
        public int Winner { get; private set; } = -1;
        public bool InMatch => Phase != "lobby";
        public event System.Action<string> PhaseChanged;
        int beat;

        public void Apply(Snapshot s)
        {
            Left = s.left;
            Round = s.round;
            Paused = s.paused;
            foreach (var e in s.ev) if (e.k == "round") Winner = e.n;
            if (s.phase == "countdown" || s.phase == "live" && s.left < 5.5f)
            {
                int b = Mathf.CeilToInt(s.left);
                if (b != beat && b > 0) AudioManager.PlayUI(Sfx.Drum);
                beat = b;
            }
            if (s.phase == Phase) return;
            Phase = s.phase;
            if (Phase == "live") AudioManager.PlayUI(Sfx.Launch);
            else if (Phase == "roundEnd") AudioManager.PlayUI(Sfx.PalierComplete);
            else if (Phase == "over") AudioManager.PlayUI(Sfx.Success);
            PhaseChanged?.Invoke(Phase);
        }

        public void ResetState() { Phase = "lobby"; Paused = false; PhaseChanged?.Invoke(Phase); }
    }

    /// <summary>Scores reçus du serveur, prêts à afficher.</summary>
    public class ScoreManager : MonoBehaviour
    {
        public ScoreMsg[] Scores { get; private set; } = System.Array.Empty<ScoreMsg>();
        public void Apply(Snapshot s) => Scores = s.scores;

        public ScoreMsg Of(int team) => System.Array.Find(Scores, x => x.team == team) ?? new ScoreMsg { team = team };
        /// <summary>Meilleur adversaire de mon équipe (mêlée : meilleur autre joueur).</summary>
        public ScoreMsg BestOther(int team)
        {
            ScoreMsg best = null;
            foreach (var s in Scores) if (s.team != team && (best == null || s.wins * 1000 + s.score > best.wins * 1000 + best.score)) best = s;
            return best ?? new ScoreMsg { team = -1 };
        }
        /// <summary>Points à montrer : manches gagnées quand on s'élimine, sinon éliminations.</summary>
        public static int Shown(ScoreMsg s, bool respawn) => respawn ? s.score : s.wins;
    }
}
