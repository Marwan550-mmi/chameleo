using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo.Canopee
{
    /// <summary>
    /// « À toi, maintenant » : pendant le combat, le pictogramme du pouvoir attendu se pose à l'endroit même où il agit (la gueule, le
    /// front, la boule de venin). Seuls les pouvoirs attendus en ce moment sont montrés, jamais la suite : ce n'est pas un panneau.
    /// L'anneau se vide avec le temps qui reste ; le sceau éclate quand le joueur a répondu.
    /// </summary>
    public class SceauxCombat : MonoBehaviour
    {
        const float Size = 92f, Margin = 90f, Low = 210f, Apart = 112f, ShowSpeed = 7f, DoneTime = 0.45f, GaugeWide = 580f, GaugeTall = 250f;

        class Sceau
        {
            public RectTransform root;
            public CanvasGroup group;
            public Image halo, ring;
            public TMP_Text icon;
            public Func<Vector3> at;
            public bool on;
            public float doneAt = -9f;
            public Vector2 place;
        }

        readonly Sceau[] all = new Sceau[4];
        RectTransform layer;

        /// <summary>Part du temps qui reste (1 : tout, 0 : trop tard).</summary>
        public float Left { get; set; } = 1f;

        public static SceauxCombat Create(Transform parent)
        {
            var canvas = UIFactory.ScreenCanvas("Sceaux_Combat", 7, parent);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            var s = canvas.gameObject.AddComponent<SceauxCombat>();
            s.layer = (RectTransform)canvas.transform;
            for (int i = 0; i < 4; i++) s.all[i] = s.Build((CharacterId)i);
            return s;
        }

        Sceau Build(CharacterId id)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            Color c = Cue.Of(id);
            var s = new Sceau { root = UIFactory.Node(layer, "Sceau_" + id, Vector2.zero, Vector2.zero, new Vector2(Size, Size)) };
            s.root.pivot = mid;
            s.group = UIFactory.Group(s.root);
            s.group.alpha = 0f;
            s.halo = UIFactory.Disc(s.root, "Halo", Size * 1.35f, UITheme.WithAlpha(c, 0.35f), mid, Vector2.zero);
            UIFactory.Disc(s.root, "Pastille", Size * 0.84f, c, mid, Vector2.zero);
            s.ring = UIFactory.RadialGauge(s.root, "Temps", Size, 0.13f, UITheme.Paper, mid, Vector2.zero);
            s.icon = UIFactory.Icon(s.root, "Icone", GameText.PowerIcon(id), Size * 0.5f, UITheme.Paper, mid, Vector2.zero);
            return s;
        }

        public bool Shown(CharacterId id) => all[(int)id].on;

        public void Show(CharacterId id, Func<Vector3> at)
        {
            var s = all[(int)id];
            s.at = at;
            s.on = true;
            s.icon.text = GameText.PowerIcon(id);
            s.place = Vector2.negativeInfinity;
        }

        public void Done(CharacterId id)
        {
            var s = all[(int)id];
            if (!s.on) return;
            s.on = false;
            s.doneAt = Time.unscaledTime;
            s.icon.text = UIIcon.CheckFat;
        }

        /// <summary>L'occasion est passée : ce sceau s'efface, les autres restent.</summary>
        public void Withdraw(CharacterId id) => all[(int)id].on = false;

        public void Hide()
        {
            foreach (var s in all) s.on = false;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (!cam || layer.lossyScale.x <= 0f) return;
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime, unit = 1f / layer.lossyScale.x;
            Vector2 screen = new Vector2(Screen.width, Screen.height) * unit;
            for (int i = 0; i < all.Length; i++)
            {
                var s = all[i];
                float gone = (now - s.doneAt) / DoneTime;
                bool bursting = !s.on && gone < 1f;
                s.group.alpha = bursting ? 1f - gone * gone : Mathf.MoveTowards(s.group.alpha, s.on ? 1f : 0f, dt * ShowSpeed);
                if (s.group.alpha <= 0f || s.at == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(s.at());
                Vector2 p = sp.z > 0f ? new Vector2(sp.x, sp.y) * unit : screen * 0.5f;
                p = new Vector2(Mathf.Clamp(p.x, Margin, screen.x - Margin), Mathf.Clamp(p.y, Low, screen.y - Margin * 1.6f));
                if (p.x > screen.x - GaugeWide) p.y = Mathf.Min(p.y, screen.y - GaugeTall);          // jamais sous la jauge d'attachement
                for (int j = 0; j < i; j++)                                     // deux sceaux ne se recouvrent jamais
                {
                    if (all[j].group.alpha <= 0f) continue;
                    Vector2 d = p - all[j].place;
                    if (d.magnitude < Apart) p = all[j].place + (d.sqrMagnitude > 1f ? d.normalized : Vector2.right) * Apart;
                }
                s.place = float.IsInfinity(s.place.x) ? p : Vector2.Lerp(s.place, p, 1f - Mathf.Exp(-14f * dt));
                s.root.anchoredPosition = s.place;
                float beat = UIMotion.Reduced ? 0f : Mathf.Sin(now * (Left < 0.35f ? 16f : 8f));
                s.root.localScale = Vector3.one * (bursting ? 1f + 0.6f * gone : 1f + 0.07f * beat);
                s.halo.color = UITheme.WithAlpha(Cue.Of((CharacterId)i), 0.34f + 0.14f * beat);
                s.ring.fillAmount = Mathf.Clamp01(Left);
            }
        }
    }
}
