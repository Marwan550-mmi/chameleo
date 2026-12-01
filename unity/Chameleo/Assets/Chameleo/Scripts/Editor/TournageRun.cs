using UnityEditor;

namespace Chameleo.EditorTools
{
    public static class TournageRun
    {
        /// <summary>Scènes de tournage puis application de tournage, en une commande.</summary>
        public static void BuildEverything()
        {
            TournageBuilder.BuildAll();
            TournageBuilder.BuildPlayer();
        }
    }
}
