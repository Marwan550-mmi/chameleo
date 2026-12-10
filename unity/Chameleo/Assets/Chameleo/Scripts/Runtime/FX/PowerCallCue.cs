using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>
    /// Appel d'un pouvoir de perception (Caléa, Caléane) : tant que le pouvoir « sent » quelque chose, une gemme de sa couleur flotte
    /// au-dessus de la tête du caméléon sur la télé (l'équipe voit qu'il a perçu quelque chose, pas quoi) et une onde discrète part de
    /// ses pieds. Au début de chaque appel, une seule vibration « battement de cœur » sur sa manette (jamais plus d'une toutes les 8 s).
    /// </summary>
    public class PowerCallCue : MonoBehaviour
    {
        const float Height = 1.3f, Size = 0.2f, RingEvery = 1.4f, VibrateGap = 8f;

        PowerAbility power;
        Transform gem;
        Material material;
        Renderer gemRenderer;
        bool calling;
        float shown, lastRing, lastVibration = -99f;

        public static int CallCount { get; private set; }
        public bool Calling => calling;

        public void Init(PowerAbility p)
        {
            power = p;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.name = "Appel_Pouvoir";
            go.transform.SetParent(transform, false);
            gem = go.transform;
            gemRenderer = go.GetComponent<Renderer>();
            material = new Material(MaterialLibrary.Unlit(Color.white));
            MaterialLibrary.MakeTransparent(material, true);
            gemRenderer.sharedMaterial = material;
            gemRenderer.shadowCastingMode = ShadowCastingMode.Off;
            gemRenderer.enabled = false;
        }

        void Update()
        {
            if (!power || !power.Owner || !gem) return;
            var owner = power.Owner;
            bool now = !owner.IsRespawning && power.Senses;
            if (now && !calling) Begin(owner);
            calling = now;
            shown = Mathf.MoveTowards(shown, now ? 1f : 0f, Time.deltaTime * 3f);
            gemRenderer.enabled = shown > 0.01f;
            if (!gemRenderer.enabled) return;
            Color c = owner.Definition ? owner.Definition.color : Color.white;
            float t = Time.time;
            gem.position = owner.Center + Vector3.up * (Height + 0.08f * Mathf.Sin(t * 3f));
            gem.rotation = Quaternion.Euler(45f, t * 90f, 45f);
            gem.localScale = Vector3.one * Size * shown * (0.85f + 0.15f * Mathf.Sin(t * 6f));
            material.color = new Color(c.r, c.g, c.b, shown);
            if (now && t - lastRing >= RingEvery)
            {
                lastRing = t;
                FxFactory.Pulse(owner.Feet, 1.1f, c);
            }
        }

        void Begin(ChameleonCharacter owner)
        {
            CallCount++;
            if (Time.time - lastVibration < VibrateGap) return;
            lastVibration = Time.time;
            PhoneFeedback.Send(owner, PhoneFeedback.Strength.Medium, "appel-pouvoir", PhoneFeedback.Call, urgent: true);   // texte jamais affiché sur le téléphone
        }

        void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
