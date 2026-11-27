using System;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Les quatre caméléons et la base commune. Chargé depuis Resources/Chameleo/CharacterRoster.</summary>
    [CreateAssetMenu(menuName = "Chaméléo/Groupe", fileName = "CharacterRoster")]
    public class CharacterRoster : ScriptableObject
    {
        public const string ResourcePath = "Chameleo/CharacterRoster";
        public CharacterStats stats;
        public CharacterDefinition[] characters = new CharacterDefinition[4];

        static CharacterRoster cached;

        public CharacterDefinition Get(CharacterId id)
        {
            foreach (var c in characters)
                if (c != null && c.id == id) return c;
            return null;
        }

        public static CharacterRoster Load()
        {
            if (cached) return cached;
            cached = Resources.Load<CharacterRoster>(ResourcePath);
            if (!cached) cached = CreateDefault();
            return cached;
        }

        /// <summary>Groupe en mémoire avec les valeurs officielles (tests, scène ouverte sans données).</summary>
        public static CharacterRoster CreateDefault()
        {
            var roster = CreateInstance<CharacterRoster>();
            roster.stats = CreateInstance<CharacterStats>();
            for (int i = 0; i < 4; i++)
            {
                var d = CreateInstance<CharacterDefinition>();
                d.id = (CharacterId)i;
                OfficialValues.Apply(d);
                roster.characters[i] = d;
            }
            return roster;
        }
    }
}
