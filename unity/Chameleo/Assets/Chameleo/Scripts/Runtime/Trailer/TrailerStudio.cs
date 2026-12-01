using UnityEngine;

namespace Chameleo.Trailer
{
    /// <summary>Plateau de présentation des personnages (scène Tournage_Studio) : les quatre caméléons y sont créés avec des
    /// commandes scénarisées, sans niveau ni bots.</summary>
    public static class TrailerStudio
    {
        public static readonly Vector3[] Stages = { new Vector3(-9f, 0f, 0f), new Vector3(-3f, 0f, 0f), new Vector3(3f, 0f, 0f), new Vector3(9f, 0f, 0f) };

        public static void SpawnParty()
        {
            if (ChameleonCharacter.All.Count > 0) return;
            var roster = CharacterRoster.Load();
            for (int i = 0; i < 4; i++)
            {
                var def = roster.Get((CharacterId)i);
                var c = LevelDirector.CreateCharacter(def, roster.stats);
                c.SetHumanInput(new ProgrammableInputSource(ControllerKind.Scripted));
                c.Teleport(Stages[i] + Vector3.up * 0.05f, Quaternion.identity);
            }
        }

        /// <summary>Aligne les quatre caméléons face à la caméra (plan de groupe).</summary>
        public static void LineUp(Vector3 center, float spacing = 1.5f)
        {
            for (int i = 0; i < 4; i++)
            {
                var c = ChameleonCharacter.Find((CharacterId)i);
                c.Teleport(center + new Vector3((1.5f - i) * spacing, 0.05f, 0f), Quaternion.identity);
            }
        }

        public static void Place(CharacterId id, Vector3 position, float yaw) =>
            ChameleonCharacter.Find(id).Teleport(position + Vector3.up * 0.05f, Quaternion.Euler(0f, yaw, 0f));
    }
}
