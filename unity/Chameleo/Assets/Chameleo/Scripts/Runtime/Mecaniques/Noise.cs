using UnityEngine;

namespace Chameleo
{
    /// <summary>Créature qui écoute les bruits du monde (serpent sentinelle « à l'oreille »).</summary>
    public interface INoiseListener
    {
        /// <summary>Un bruit vient de retentir en <paramref name="position"/>, audible jusqu'à <paramref name="radius"/> mètres.</summary>
        void Hear(Vector3 position, float radius, ChameleonCharacter by);
    }

    /// <summary>
    /// Bruits du monde : un coup de Force sur une souche creuse, un objet qui tombe. Les créatures qui écoutent vont voir d'où ça vient :
    /// c'est ce qui permet de faire diversion pendant qu'un camarade traverse.
    /// </summary>
    public static class Noise
    {
        public static int Count { get; private set; }

        public static void Emit(Vector3 position, float radius, ChameleonCharacter by)
        {
            Count++;
            var listeners = Registry<INoiseListener>.All;
            for (int i = listeners.Count - 1; i >= 0; i--) listeners[i]?.Hear(position, radius, by);
        }
    }
}
