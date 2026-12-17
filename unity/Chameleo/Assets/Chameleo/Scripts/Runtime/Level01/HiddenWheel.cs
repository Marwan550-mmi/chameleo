using System;
using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Roue de pierre cachée qui commande la porte de ronces (map 1). Invisible et intouchable tant que le prisme de Caléane ne l'a
    /// pas trouvée : la révélation allume d'abord la rune de la porte, puis une veine de lumière court le long du sol de la porte
    /// jusqu'à la roue, qui apparaît enfin (indices progressifs, reliés entre eux). Trouvée, elle reste visible ; seule la Force
    /// de Caléo la fait tourner. Elle ne s'ouvre pas seule : c'est la zone qui décide (tenue, menace, retour en arrière).
    /// </summary>
    public class HiddenWheel : MonoBehaviour, IRevealable, IForceInteractable
    {
        const float VeinTime = 1.4f, AppearTime = 0.6f, TurnSpeed = 120f, SpringBack = 300f, HandOver = 0.8f;

        public Transform wheel;
        public Collider body;
        [Tooltip("Rune sur la porte : premier indice allumé par le prisme")] public Renderer gateRune;
        [Tooltip("Veine de lumière tracée de la porte à la roue")] public LineRenderer vein;
        public Vector3[] veinPath = new Vector3[0];
        public Color color = new Color(0.66f, 0.38f, 0.98f);
        [Tooltip("Couleur du pouvoir qu'il faut ensuite : la Force de Caléo")] public Color forceColor = new Color(1f, 0.55f, 0.15f);
        [Tooltip("Rune de la roue : violette quand le prisme la trouve, puis orange (c'est au tour de Caléo)")] public Renderer wheelRune;

        Renderer[] parts = new Renderer[0];
        float foundAt = -1f, angle;
        bool sparkled;
        Vector3 wheelScale = Vector3.one;
        MaterialPropertyBlock block;

        public bool Found => foundAt >= 0f;
        /// <summary>La roue est entièrement apparue (la veine a fini de courir jusqu'à elle).</summary>
        public bool Visible => Found && Time.time - foundAt >= VeinTime + AppearTime;
        public bool Turning { get; set; }
        public int RevealCount { get; private set; }
        public int Pushes { get; private set; }
        public event Action Revealed;
        public event Action<ChameleonCharacter> Pushed;

        void Awake()
        {
            parts = wheel ? wheel.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            if (wheel) wheelScale = wheel.localScale;
            if (body) body.enabled = false;
            Apply(0f, 0f);
        }

        void OnEnable() { Registry<IRevealable>.Add(this); Registry<IForceInteractable>.Add(this); }
        void OnDisable() { Registry<IRevealable>.Remove(this); Registry<IForceInteractable>.Remove(this); }

        // ------------------------------------------------------------------ prisme de Caléane

        public Vector3 RevealPosition => (wheel ? wheel.position : transform.position) + Vector3.up * 0.5f;
        public bool IsRevealRelevant => isActiveAndEnabled && !Found;
        public int RevealPriority => 3;

        public void Reveal(float duration, ChameleonCharacter by)
        {
            RevealCount++;
            if (Found) return;
            foundAt = Time.time;
            if (body) body.enabled = true;
            AudioManager.Play(Sfx.Reveal, gateRune ? gateRune.transform.position : transform.position);
            if (gateRune) FxFactory.Burst(FxKind.Sparkle, gateRune.transform.position, color, 1f);
            Revealed?.Invoke();
        }

        /// <summary>Trouvée sans jeu (reprise, tests).</summary>
        public void MarkFound()
        {
            if (Found) return;
            foundAt = Time.time - VeinTime - AppearTime;
            sparkled = true;
            if (body) body.enabled = true;
        }

        void Update()
        {
            if (!Found) return;
            float t = Time.time - foundAt;
            float vein01 = Mathf.Clamp01(t / VeinTime), appear = Mathf.Clamp01((t - VeinTime) / AppearTime);
            if (appear > 0f && !sparkled)
            {
                sparkled = true;                                                    // la veine touche la roue : elle apparaît
                FxFactory.Burst(FxKind.Sparkle, RevealPosition, color, 1.2f);
                FxFactory.Pulse(transform.position + Vector3.up * 0.05f, 1.6f, color);
            }
            if (Turning) angle += TurnSpeed * Time.deltaTime;
            else angle = Mathf.MoveTowards(angle, Mathf.Round(angle / 360f) * 360f, SpringBack * Time.deltaTime);
            Apply(vein01, appear);
        }

        /// <summary>Veine qui court jusqu'à la roue, roue qui grandit, rune de la porte qui pulse.</summary>
        void Apply(float vein01, float appear)
        {
            foreach (var r in parts) if (r) r.enabled = appear > 0.01f;
            if (wheel)
            {
                float s = appear >= 1f ? 1f : Mathf.SmoothStep(0f, 1f, appear) * (1f + 0.15f * Mathf.Sin(appear * Mathf.PI));
                wheel.localScale = wheelScale * Mathf.Max(0.001f, s);
                wheel.localRotation = Quaternion.Euler(0f, angle, 0f);
            }
            float pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 4f);
            block ??= new MaterialPropertyBlock();
            if (gateRune)
            {
                block.Clear();
                block.SetColor("_BaseColor", color);
                block.SetColor("_EmissionColor", color * ((Found ? 1.8f : 0f) * pulse));
                gateRune.SetPropertyBlock(block);
                gateRune.enabled = Found;
            }
            if (wheelRune)
            {
                // relais des pouvoirs : la roue apparaît dans le violet de Caléane, puis passe à l'orange de Caléo qui doit la tourner
                float handOver = Found ? Mathf.Clamp01((Time.time - foundAt - VeinTime - AppearTime) / HandOver) : 0f;
                Color c = Color.Lerp(color, forceColor, handOver);
                block.Clear();
                block.SetColor("_BaseColor", c);
                block.SetColor("_EmissionColor", c * (Turning ? 2.2f : 1.6f * pulse));
                wheelRune.SetPropertyBlock(block);
            }
            if (!vein || veinPath.Length < 2) return;
            vein.enabled = vein01 > 0f;
            if (!vein.enabled) return;
            float span = vein01 * (veinPath.Length - 1);
            int n = Mathf.Max(2, Mathf.CeilToInt(span) + 1);
            vein.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float k = Mathf.Min(i, span);
                int a = Mathf.Min(Mathf.FloorToInt(k), veinPath.Length - 2);
                vein.SetPosition(i, Vector3.Lerp(veinPath[a], veinPath[a + 1], k - a));
            }
            float glow = Turning ? 1f : 0.55f + 0.35f * pulse;
            Color veinColor = Turning ? forceColor : color;                         // la veine prend l'orange quand Caléo tourne
            vein.startColor = vein.endColor = new Color(veinColor.r, veinColor.g, veinColor.b, glow);
        }

        // ------------------------------------------------------------------ Force de Caléo

        public bool IsForceAvailable => Visible && !Turning;
        public Vector3 ClosestPoint(Vector3 from) => body && body.enabled ? body.ClosestPoint(from) : RevealPosition;

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (!IsForceAvailable) return false;
            Pushes++;
            AudioManager.Play(Sfx.Rumble, transform.position);
            FxFactory.Burst(FxKind.Dust, transform.position, new Color(0.72f, 0.66f, 0.58f), 1f);
            Pushed?.Invoke(by);
            return true;
        }
    }
}
