using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo.AR
{
    /// <summary>
    /// HUD de combat : centre toujours libre. Pouce droit = langue, bouclier, pouvoir ; pouce gauche = scan, camouflage. Les deux mains tiennent
    /// le téléphone à l'horizontale, aucun bouton ne demande de les déplacer.
    /// </summary>
    public class CombatHud : MonoBehaviour
    {
        class Action { public Btn b; public Image fill; public TextMeshProUGUI icon, time; public Slot slot; public bool wasReady = true; public Color color; }

        ARCombatManager combat;
        RectTransform root, crossRoot, hitArrow, menu, fly;
        Image flyLeft;
        Image hpFill, hpBack, vignette, cross, warnBack, teamBack, charge;
        TextMeshProUGUI hpText, time, scoreMine, scoreOther, warn, big, sub, feed, marker, team;
        readonly List<Action> actions = new List<Action>();
        const float WarnMax = 1100f;                                  // au-delà, l'avis toucherait la liste d'équipe sur un écran 16:9
        float hurt, noticeUntil, hitUntil, feedUntil;
        Vector3 hurtDir;
        string notice = "", teamList;

        static readonly Vector2 C = Vector2.one * 0.5f, TL = new Vector2(0, 1), T = new Vector2(0.5f, 1), TR = Vector2.one, BL = Vector2.zero, B = new Vector2(0.5f, 0), BR = new Vector2(1, 0);

        public void Build(ARCombatManager c, RectTransform safe, Transform full)
        {
            combat = c;
            root = Ui.Fill(safe, "Combat");
            vignette = Ui.Paint(Ui.Fill(root, "Dégâts"), Ui.A(Ui.Danger, 0f), Ui.Vignette);

            var hp = Ui.Box(root, "Vie", TL, new Vector2(36, -30), new Vector2(430, 62));
            hpBack = Ui.Paint(hp, Ui.A(Ui.Deep, 0.7f), Ui.Round);
            var bar = Ui.Box(hp, "Barre", new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(414, 46));
            hpFill = Ui.Paint(bar, Ui.Success, Ui.Round);
            hpText = Ui.Text(hp, "", 40f, Ui.Cream, C, Vector2.zero, new Vector2(300, 60), TextAlignmentOptions.Center, true);
            teamBack = Ui.Paint(Ui.Box(root, "Équipe", TL, new Vector2(36, -104), Vector2.zero), Ui.A(Ui.Deep, 0.7f), Ui.Round);
            team = Ui.Text(teamBack.transform, "", 38f, Ui.Cream, TL, new Vector2(20, -10), new Vector2(520, 200), TextAlignmentOptions.TopLeft);
            team.textWrappingMode = TextWrappingModes.NoWrap;

            var top = Ui.Box(root, "Score", T, new Vector2(0, -26), new Vector2(430, 84));
            Ui.Paint(top, Ui.A(Ui.Deep, 0.7f), Ui.Round);
            time = Ui.Text(top, "", 42f, Ui.Cream, C, Vector2.zero, new Vector2(180, 70), TextAlignmentOptions.Center, true);
            scoreMine = Ui.Text(top, "", 52f, Ui.Sun, new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(110, 70), TextAlignmentOptions.Center, true);
            scoreOther = Ui.Text(top, "", 52f, Cast.Enemy, new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(110, 70), TextAlignmentOptions.Center, true);
            feed = Ui.Text(root, "", 36f, Ui.Cream, TR, new Vector2(-140, -26), new Vector2(520, 96), TextAlignmentOptions.MidlineRight);

            crossRoot = Ui.Box(root, "Viseur", C, Vector2.zero, Vector2.one * 92f);
            cross = Ui.Paint(crossRoot, Ui.A(Ui.Cream, 0.75f), Ui.RingSprite);
            Ui.Paint(Ui.Box(crossRoot, "Point", C, Vector2.zero, Vector2.one * 9f), Ui.Cream, Ui.Disc);
            charge = Ui.Paint(Ui.Box(crossRoot, "Charge", C, Vector2.zero, Vector2.one * 128f), Ui.Danger, Ui.RingSprite);
            charge.type = Image.Type.Filled;
            charge.fillMethod = Image.FillMethod.Radial360;
            marker = Ui.Text(crossRoot, "", 80f, Ui.Cream, C, new Vector2(0, 118), new Vector2(800, 100), TextAlignmentOptions.Center, true);
            hitArrow = Ui.Box(root, "Direction", C, Vector2.zero, Vector2.one * 460f);
            Ui.Text(hitArrow, UIIcon.CaretUp, 84f, Ui.Danger, T, Vector2.zero, new Vector2(100, 90), TextAlignmentOptions.Center, false, true);

            Make(Slot.Tongue, new Vector2(-48, 54), 250f, BR, UIIcon.Target, new Color(1f, 0.42f, 0.58f));
            Make(Slot.Shield, new Vector2(-322, 40), 158f, BR, UIIcon.Shield, new Color(0.45f, 0.95f, 0.7f));
            Make(Slot.Power, new Vector2(-72, 326), 172f, BR, UIIcon.Star, Color.white);
            Make(Slot.Scan, new Vector2(48, 54), 172f, BL, UIIcon.Eye, Ui.Sun);
            Make(Slot.Camo, new Vector2(66, 250), 140f, BL, UIIcon.EyeSlash, new Color(0.7f, 0.95f, 0.85f));
            actions[0].b.Released = h => combat.Abilities.Use(Slot.Tongue, h >= combat.Rules.tongue.charge);
            for (int i = 1; i < actions.Count; i++) { var s = actions[i].slot; actions[i].b.Click = () => combat.Abilities.Use(s); }

            var w = Ui.Box(root, "Alerte", new Vector2(0.5f, 0.825f), Vector2.zero, new Vector2(WarnMax, 104), C);
            warnBack = Ui.Paint(w, Ui.A(Ui.Deep, 0.85f), Ui.Round);
            warn = Ui.Text(w, "", 56f, Ui.Cream, C, Vector2.zero, new Vector2(WarnMax - 60f, 96), TextAlignmentOptions.Center, true);
            warn.enableAutoSizing = true;                                                 // les longs avis de sécurité tiennent dans la même hauteur
            warn.fontSizeMin = 36f;
            warn.fontSizeMax = 56f;
            big = Ui.Text(root, "", 150f, Ui.Cream, C, new Vector2(0, 150), new Vector2(1500, 190), TextAlignmentOptions.Center, true);
            sub = Ui.Text(root, "", 52f, Ui.Sun, C, new Vector2(0, 40), new Vector2(1300, 60), TextAlignmentOptions.Center, true);

            Ui.Shadow(big);
            Ui.Shadow(sub);
            Ui.Shadow(team, false);
            Ui.Shadow(feed, false);
            Ui.Outline(marker);

            fly = Ui.Box(root, "Luciole", C, Vector2.zero, Vector2.one * 84f);              // au bord de l'écran, seulement si elle est hors champ
            Ui.Paint(fly, Ui.A(Ui.Deep, 0.7f), Ui.Disc);
            flyLeft = Ui.Paint(Ui.Fill(fly, "Temps"), Ui.Sun, Ui.RingSprite);
            flyLeft.type = Image.Type.Filled;
            flyLeft.fillMethod = Image.FillMethod.Radial360;
            Ui.Text(fly, UIIcon.Sparkle, 46f, Ui.Sun, C, Vector2.zero, Vector2.one * 84f, TextAlignmentOptions.Center, false, true);
            fly.gameObject.SetActive(false);

            var m = Ui.Button(root, "", TR, new Vector2(-36, -30), new Vector2(84, 84), () => menu.gameObject.SetActive(!menu.gameObject.activeSelf));
            Ui.Text(m.transform, UIIcon.Pause, 42f, Ui.Ink, C, Vector2.zero, new Vector2(80, 80), TextAlignmentOptions.Center, false, true);
            menu = Ui.Box(root, "Menu", TR, new Vector2(-36, -128), new Vector2(380, 330));
            Ui.Paint(menu, Ui.A(Ui.Deep, 0.95f), Ui.Round, true);
            Ui.Button(menu, "Recaler le repère", T, new Vector2(0, -20), new Vector2(340, 86), () => { menu.gameObject.SetActive(false); combat.Space.Restart(); }, false, 28f);
            Ui.Button(menu, "Retour au salon", T, new Vector2(0, -120), new Vector2(340, 86), () => { menu.gameObject.SetActive(false); if (combat.Lobby.IsHost) combat.Lobby.BackToLobby(); else combat.Notice("Seul l'hôte peut arrêter la partie"); }, false, 28f);
            Ui.Button(menu, "Continuer", T, new Vector2(0, -220), new Vector2(340, 86), () => menu.gameObject.SetActive(false), true, 28f);
            menu.gameObject.SetActive(false);

            combat.Noticed += n => { notice = n; noticeUntil = Time.time + 1.6f; };
            combat.Hurt += (n, dir) => { hurt = 1f; hurtDir = dir; };
            combat.HitLanded += (n, blocked) => { string kind = combat.LastHit; marker.text = kind == "parry" ? "Contré" : blocked ? "Bloqué" : (kind == "ambush" ? "Surprise −" : kind == "combo" ? "Combo −" : "−") + n; marker.color = blocked ? Ui.PaperSoft : Ui.Sun; hitUntil = Time.time + 1f; };
            combat.Killed += (a, b) => { feed.text = a == 0 ? $"{combat.NameOf(b)} : hors-jeu" : $"{combat.NameOf(a)} élimine {(b == combat.MyId ? "toi" : combat.NameOf(b))}"; feedUntil = Time.time + 4f; };
        }

        void Make(Slot slot, Vector2 pos, float size, Vector2 corner, string icon, Color color)
        {
            var r = Ui.Box(root, slot.ToString(), corner, pos, Vector2.one * size);
            var a = new Action { slot = slot, color = color, b = r.gameObject.AddComponent<Btn>() };
            a.b.Back = Ui.Paint(r, Ui.A(Ui.Deep, 0.62f), Ui.Disc, true);
            Ui.Paint(Ui.Fill(r, "Bord"), Ui.A(color, 0.35f), Ui.RingSprite);
            a.fill = Ui.Paint(Ui.Fill(r, "Recharge"), color, Ui.RingSprite);
            a.fill.type = Image.Type.Filled;
            a.fill.fillMethod = Image.FillMethod.Radial360;
            a.fill.fillOrigin = (int)Image.Origin360.Top;
            a.icon = Ui.Text(r, icon, size * 0.42f, Color.white, C, Vector2.zero, Vector2.one * size, TextAlignmentOptions.Center, false, true);
            a.time = Ui.Text(r, "", size * 0.3f, Color.white, C, Vector2.zero, Vector2.one * size, TextAlignmentOptions.Center, true);
            actions.Add(a);
        }

        public Btn Button(Slot s) => actions.Find(a => a.slot == s).b;
        public void Show(bool on) { if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on); }

        void Update()
        {
            if (!combat || !root.gameObject.activeSelf) return;
            var s = combat.Last;
            var l = combat.Lobby.State;
            if (s == null || l == null) return;
            float max = Mathf.Max(1, l.hp), k = Mathf.Clamp01(s.hp / max);
            hpFill.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(hpFill.rectTransform.sizeDelta.x, Mathf.Max(46f, 414f * k), 0.2f), 46f);
            hpFill.color = k > 0.5f ? Ui.Success : k > 0.25f ? Ui.Alert : Ui.Danger;
            hpText.text = Mathf.CeilToInt(s.hp).ToString();
            bool live = s.phase == "live";
            time.text = live ? $"{(int)s.left / 60}:{(int)s.left % 60:00}" : $"M{Mathf.Max(1, s.round)}";
            time.color = live && s.left < 10f ? Ui.Danger : Ui.Cream;
            scoreMine.text = ScoreManager.Shown(combat.Score.Of(combat.MyTeam), l.respawn).ToString();
            scoreOther.text = ScoreManager.Shown(combat.Score.BestOther(combat.MyTeam), l.respawn).ToString();
            TickTeam(s, l);
            TickActions(s);
            TickCenter(s, l, live);
            TickFly(s, live);

            hurt = Mathf.MoveTowards(hurt, 0f, Time.deltaTime * 1.3f);
            float low = k < 0.3f && s.alive && live ? 0.25f + 0.12f * Mathf.Sin(Time.time * 6f) : 0f;
            vignette.color = Ui.A(s.camo > 0f ? new Color(0.5f, 1f, 0.8f) : Ui.Danger, Mathf.Max(hurt * 0.85f, low, s.camo > 0f ? 0.35f : 0f, s.alive ? 0f : 0.6f));
            bool arrow = hurt > 0.15f && hurtDir != Vector3.zero;
            hitArrow.gameObject.SetActive(arrow);
            if (arrow)
            {
                var d = combat.Ar.Camera.transform.InverseTransformDirection(hurtDir);
                hitArrow.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            }
            feed.alpha = Mathf.Clamp01(feedUntil - Time.time);
        }

        void TickTeam(Snapshot s, LobbyMsg l)
        {
            var t = new System.Text.StringBuilder();
            foreach (var p in l.players)
            {
                if (p.id == combat.MyId || l.teams == 0 || p.team != combat.MyTeam) continue;
                var st = s.Find(p.id);
                if (st == null) continue;
                t.Append($"<color=#{ColorUtility.ToHtmlStringRGB(Cast.Colors[Cast.Index(p.@char)])}>{p.name}</color>  {(st.lost ? "suivi perdu" : st.alive ? Mathf.CeilToInt(st.hp) + " PV" : "hors-jeu")}\n");
            }
            if (combat.Net.State != MultiplayerManager.Link.On) t.Append("<color=#FF9F2E>Reconnexion…</color>");
            else if (combat.Net.Rtt > 150) t.Append($"<color=#FF9F2E>Connexion lente ({combat.Net.Rtt} ms)</color>");
            string list = t.ToString().TrimEnd();
            if (list == teamList) return;
            teamList = list;
            team.text = list;
            teamBack.gameObject.SetActive(list.Length > 0);
            teamBack.rectTransform.sizeDelta = team.GetPreferredValues(list) + new Vector2(40f, 20f);
        }

        void TickActions(Snapshot s)
        {
            int me = Cast.Index(combat.Lobby.Me?.@char);
            bool can = s.phase == "live" && !s.paused && s.alive && string.IsNullOrEmpty(s.warn);
            foreach (var a in actions)
            {
                var off = combat.Lobby.State.off;
                string key = a.slot == Slot.Power ? "power" : a.slot == Slot.Shield ? "shield" : a.slot == Slot.Scan ? "scan" : a.slot == Slot.Camo ? "camo" : "";
                a.b.gameObject.SetActive(off == null || System.Array.IndexOf(off, key) < 0);
                if (a.slot == Slot.Power) { a.icon.text = Cast.PowerIcons[me]; a.color = Cast.Colors[me]; a.fill.color = a.color; }
                float left = combat.Abilities.Left(a.slot);
                bool ready = left <= 0.05f, usable = ready && can && (s.held <= 0f || a.slot == Slot.Tongue);
                a.fill.fillAmount = 1f - combat.Abilities.Ratio(a.slot);
                a.icon.alpha = usable ? 1f : !ready && left > 1f ? 0f : 0.3f;
                a.time.text = !ready && left > 1f ? Mathf.CeilToInt(left).ToString() : "";
                if (ready && !a.wasReady && a.slot != Slot.Tongue) AudioManager.PlayUI(Sfx.UiMove, 0.5f);
                a.wasReady = ready;
            }
            var tongue = actions[0].b;
            float c = Mathf.Clamp01((tongue.Held - 0.15f) / (combat.Rules.tongue.charge - 0.15f));
            charge.fillAmount = can ? c : 0f;
            charge.color = c >= 1f ? Ui.Danger : Ui.A(Ui.Cream, 0.8f);
        }

        /// <summary>Repère de la luciole : collé au bord, du côté où tourner la tête. Il disparaît dès qu'elle est à l'image.</summary>
        void TickFly(Snapshot s, bool live)
        {
            bool on = live && s.alive && !s.paused && combat.Firefly.Shown;
            if (on)
            {
                Vector3 d = combat.Ar.Camera.transform.InverseTransformPoint(combat.Firefly.Position);
                var view = combat.Ar.Camera.WorldToViewportPoint(combat.Firefly.Position);
                on = d.z <= 0f || view.x < 0.04f || view.x > 0.96f || view.y < 0.04f || view.y > 0.96f;
                if (on)
                {
                    var dir = new Vector2(d.x, d.y);
                    if (dir.sqrMagnitude < 1e-4f) dir = Vector2.right;
                    var half = root.rect.size * 0.5f - new Vector2(330f, 150f);                 // hors des boutons, des scores et de la vie
                    dir *= Mathf.Min(half.x / Mathf.Max(1e-4f, Mathf.Abs(dir.x)), half.y / Mathf.Max(1e-4f, Mathf.Abs(dir.y)));
                    fly.anchoredPosition = Vector2.Lerp(fly.anchoredPosition, dir, fly.gameObject.activeSelf ? 0.3f : 1f);
                    flyLeft.fillAmount = Mathf.Clamp01(s.fly.left / combat.Rules.firefly.life);
                }
            }
            if (fly.gameObject.activeSelf != on) fly.gameObject.SetActive(on);
        }

        void TickCenter(Snapshot s, LobbyMsg l, bool live)
        {
            var aim = live && s.alive ? combat.Player.Aimed() : null;
            cross.color = aim ? Cast.Enemy : live && s.alive && combat.Firefly.Aimed ? Ui.Sun : Ui.A(Ui.Cream, 0.7f);
            crossRoot.localScale = Vector3.Lerp(crossRoot.localScale, Vector3.one * (aim ? 1.18f : 1f), 0.3f);
            crossRoot.gameObject.SetActive(live && s.alive);
            marker.alpha = Mathf.Clamp01((hitUntil - Time.time) * 2f);

            string w = s.paused ? (string.IsNullOrEmpty(s.warn) ? "Partie en pause : un joueur a perdu le suivi" : ARCombatManager.Explain(s.warn))
                : !combat.Ar.Tracking ? combat.Ar.TrackingAdvice() : live && s.alive && !string.IsNullOrEmpty(s.warn) ? ARCombatManager.Explain(s.warn) : "";
            bool alert = w.Length > 0;
            if (!alert && s.held > 0f) w = "Entravé !";
            if (w.Length == 0 && Time.time < noticeUntil) w = notice;
            warnBack.gameObject.SetActive(w.Length > 0);
            warnBack.color = alert ? Ui.A(Ui.Danger, 0.92f) : Ui.A(Ui.Deep, 0.85f);
            if (warn.text != w)
            {
                warn.text = w;
                warnBack.rectTransform.sizeDelta = new Vector2(Mathf.Min(WarnMax, w.Length * 31f + 110f), 104f);
            }

            big.text = sub.text = "";
            if (s.paused) return;
            if (s.phase == "countdown") { big.text = Mathf.CeilToInt(s.left).ToString(); sub.text = "Garde tes pieds sur place et vise"; }
            else if (live && !s.alive) { big.text = "Hors-jeu"; sub.text = l.respawn ? $"Retour dans {Mathf.CeilToInt(s.back)} s" : "Attends la prochaine manche"; }
            else if (s.phase == "roundEnd" || s.phase == "over")
            {
                bool over = s.phase == "over";
                int win = combat.Match.Winner;
                if (over) { var mine = combat.Score.Of(combat.MyTeam); var other = combat.Score.BestOther(combat.MyTeam); win = mine.wins > other.wins ? combat.MyTeam : mine.wins < other.wins ? other.team : -1; }
                big.text = win < 0 ? "Égalité" : win == combat.MyTeam ? (over ? "Victoire !" : "Manche gagnée") : over ? "Défaite" : "Manche perdue";
                big.color = win == combat.MyTeam ? Ui.Sun : Ui.Cream;
                if (over)
                {
                    var p = s.Find(combat.MyId);
                    sub.text = $"{p.kills} élimination(s) · {p.deaths} chute(s) · {p.blocks} blocage(s)";
                }
                return;
            }
            big.color = Ui.Cream;
        }
    }
}
