using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Limite de déplacement liée au cadrage réel de la caméra de groupe (décembre 2026). Aucun caméléon ne sort de l'image :
    ///  - l'emprise au sol de l'image est calculée à chaque image depuis la vraie caméra (champ, format, inclinaison, recul) au zoom
    ///    que la caméra peut atteindre (le zoom actuel plus une petite avance, plafonné par le recul maximal) ; elle est centrée comme
    ///    la caméra se centre (milieu du groupe, plus l'anticipation de sa marche) ;
    ///  - un caméléon qui s'approche d'un bord voit seulement la part de son déplacement qui le ferait sortir ralentir puis s'annuler ;
    ///    il garde toujours les autres directions (longer le bord, revenir) : pas de blocage complet, pas de téléportation ;
    ///  - comme le centre de l'image suit le groupe, s'éloigner des autres finit par pousser un coéquipier vers le bord opposé :
    ///    on ne peut donc pas abandonner le groupe, et la caméra ne recule jamais au-delà de son recul maximal pour un isolé ;
    ///  - au bord : petit voile lumineux à la couleur du caméléon devant lui (télé) et légère vibration de sa manette (téléphone) ;
    ///  - les bots qui atteignent le bord attendent le groupe (ils ne glissent pas le long du bord et n'abandonnent pas leur but).
    /// Sans caméra de groupe (tests sur terrain nu), la laisse coopérative à rayon reste la règle.
    /// </summary>
    public static class CameraFrameLimit
    {
        /// <summary>Marges de l'image (part de la largeur ou de la hauteur) que les pieds ne franchissent pas : côtés, bas (portraits de l'équipe), haut (le corps reste visible).</summary>
        public const float SideMargin = 0.07f, BottomMargin = 0.13f, TopMargin = 0.14f;
        /// <summary>Largeur (part de l'écran) de la zone douce avant le bord : la part sortante du déplacement y diminue progressivement.</summary>
        public const float Soft = 0.07f;
        /// <summary>La caméra recule dès qu'un caméléon passe à moins de CameraInset du bord (avant la limite) : on « pousse » le cadre.</summary>
        public const float CameraInset = 0.06f;
        /// <summary>Point du corps suivi à l'écran (m au-dessus des pieds).</summary>
        public const float BodyLift = 0.4f;
        /// <summary>Marge au-dessus des portraits de l'équipe (part de l'écran) et largeur du raccord sur leurs côtés.</summary>
        public const float HudClearance = 0.04f, HudFeather = 0.06f;
        /// <summary>Part du déplacement retenue au-delà de laquelle on considère le caméléon « au bord » (retours, bots qui attendent).</summary>
        public const float HeldThreshold = 0.35f;
        const float Probe = 0.05f, HeldMemory = 0.25f, VibrationGap = 2.5f;

        /// <summary>Un caméléon vient d'atteindre le bord (direction sortante, au sol).</summary>
        public static event Action<ChameleonCharacter, Vector3> Pressed;

        public struct Footprint
        {
            public Vector3 right, forward;
            /// <summary>Bords de l'image au sol, relatifs au centre du cadrage (m) : bas (négatif), haut ; demi-largeurs en bas et en haut.</summary>
            public float near, far, halfNear, halfFar, zoom;
            public float HalfWidthAt(float v) => Mathf.Lerp(halfNear, halfFar, Mathf.InverseLerp(near, far, v));
        }

        struct HeldState { public float amount, at, vibratedAt; public Vector3 outward; }
        static readonly Dictionary<ChameleonCharacter, HeldState> held = new Dictionary<ChameleonCharacter, HeldState>();
        static readonly List<ChameleonCharacter> members = new List<ChameleonCharacter>();
        static readonly List<float> f0 = new List<float>(), fxp = new List<float>(), fxm = new List<float>(), fzp = new List<float>(), fzm = new List<float>();

        /// <summary>Recul maximal du cadrage et de la limite : réglage commun, un peu plus pendant une énigme qui demande de s'écarter.</summary>
        public static float LimitZoom
        {
            get
            {
                var d = LevelDirector.Current;
                var z = d ? d.CurrentZone : null;
                return GameplayTuning.CameraMaxZoom + (z ? z.CoopSpreadBonus * GameplayTuning.CameraZoomPerSpread : 0f);
            }
        }

        /// <summary>Part du déplacement retenue par le bord (0 = libre), mémorisée un court instant.</summary>
        public static float Held(ChameleonCharacter c) =>
            c && held.TryGetValue(c, out var h) && Time.time - h.at <= HeldMemory ? h.amount : 0f;

        public static bool IsHeld(ChameleonCharacter c) => Held(c) >= HeldThreshold;

        /// <summary>Direction sortante (au sol) du dernier appui sur le bord.</summary>
        public static Vector3 Outward(ChameleonCharacter c) => c && held.TryGetValue(c, out var h) ? h.outward : Vector3.zero;

        /// <summary>Pose d'une caméra (réelle ou virtuelle) pour projeter un point à l'écran.</summary>
        struct View
        {
            public Vector3 eye;
            public Quaternion inverse;
            public float tanX, tanY;

            public Vector2 Project(Vector3 p)
            {
                Vector3 q = inverse * (p - eye);
                float z = Mathf.Max(q.z, 0.05f);
                return new Vector2(0.5f + 0.5f * q.x / (z * tanX), 0.5f + 0.5f * q.y / (z * tanY));
            }
        }

        static View MakeView(GroupCamera rig, Vector3 center, float zoom)
        {
            var cam = rig.View;
            float tanY = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return new View
            {
                eye = center + rig.offset * zoom,
                inverse = Quaternion.Inverse(Quaternion.LookRotation(-rig.offset.normalized, Vector3.up)),
                tanY = tanY,
                tanX = tanY * Mathf.Max(0.5f, cam.aspect)
            };
        }

        /// <summary>Vrai si le point (corps) est dans la zone que la caméra garde (limite resserrée de CameraInset) pour ce recul.</summary>
        public static bool InsideCameraFrame(Camera cam, Vector3 feet, float inset = CameraInset)
        {
            var v = cam.WorldToViewportPoint(feet + Vector3.up * BodyLift);
            float side = SideMargin + inset;
            return v.z > 0f && v.x >= side && v.x <= 1f - side && v.y >= BottomAt(v.x) + inset && v.y <= 1f - TopMargin - inset;
        }

        /// <summary>
        /// Cadre plus large, pour un joueur renvoyé derrière qui remonte : il est bien dans l'image, même au-dessus des portraits
        /// (ils deviennent transparents devant lui, voir HUD).
        /// </summary>
        public static bool InsideWideFrame(Camera cam, Vector3 feet)
        {
            var v = cam.WorldToViewportPoint(feet + Vector3.up * BodyLift);
            return v.z > 0f && v.x >= WideMargin && v.x <= 1f - WideMargin && v.y >= WideMargin + 0.02f && v.y <= 1f - TopMargin;
        }
        const float WideMargin = 0.06f;

        /// <summary>
        /// Bord bas de l'image à cette abscisse (part de l'écran) : au-dessus des portraits de l'équipe là où ils couvrent l'image,
        /// avec un raccord doux sur leurs côtés (on contourne les portraits au lieu d'y disparaître).
        /// </summary>
        public static float BottomAt(float x)
        {
            var hud = HUD.TeamArea;
            if (hud.width <= 0f) return BottomMargin;
            float lift = hud.yMax + HudClearance - BottomMargin;
            if (lift <= 0f) return BottomMargin;
            float outside = Mathf.Max(hud.xMin - x, x - hud.xMax);                 // < 0 : au-dessus des portraits
            return BottomMargin + lift * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, HudFeather, outside)));
        }

        /// <summary>Lance les rayons des coins de l'image (marges comprises) sur le plan du sol, pour un recul donné.</summary>
        public static Footprint Compute(GroupCamera rig, float zoom)
        {
            var cam = rig.View;
            Quaternion rot = Quaternion.LookRotation(-rig.offset.normalized, Vector3.up);
            Vector3 eye = rig.offset * zoom;
            float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), aspect = Mathf.Max(0.5f, cam.aspect);
            Vector3 right = rot * Vector3.right;
            right.y = 0f;
            right = right.sqrMagnitude > 1e-4f ? right.normalized : Vector3.right;
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            Vector2 Hit(float vx, float vy)
            {
                Vector3 dir = rot * new Vector3((2f * vx - 1f) * tanV * aspect, (2f * vy - 1f) * tanV, 1f);
                dir.y = Mathf.Min(dir.y, -0.02f);                                  // jamais au-dessus de l'horizon
                Vector3 p = eye + dir * (-eye.y / dir.y);
                return new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, forward));
            }
            Vector2 bottom = Hit(SideMargin, BottomMargin), top = Hit(SideMargin, 1f - TopMargin);
            return new Footprint { right = right, forward = forward, near = bottom.y, far = top.y, halfNear = Mathf.Abs(bottom.x), halfFar = Mathf.Abs(top.x), zoom = zoom };
        }

        /// <summary>Plus grande distance au centre du cadrage atteignable au recul maximal (sert à la caméra pour ne lâcher personne).</summary>
        public static float Reach(GroupCamera rig)
        {
            if (!rig || !rig.View) return 0f;
            var f = Compute(rig, rig.MaxZoomLimit);
            return Mathf.Max(Mathf.Max(-f.near, f.far), Mathf.Max(f.halfNear, f.halfFar));
        }

        /// <summary>
        /// Déplacement voulu (monde, horizontal), privé de sa part qui ferait sortir de l'image ce caméléon ou un coéquipier.
        /// Deux cadres sont tenus : l'image actuelle (personne n'en sort maintenant) et l'image au recul maximal recentrée sur le
        /// groupe comme la caméra le fera (personne n'en sortira quand elle aura suivi).
        /// </summary>
        public static Vector3 Limit(ChameleonCharacter c, Vector3 wish)
        {
            if (!c || c.IsRespawning || wish.sqrMagnitude < 1e-4f) return wish;
            var rig = GroupCamera.Main;
            if (!rig || !rig.isActiveAndEnabled || !rig.View) return CoopGroup.Limit(c, wish);
            if (rig.IsReleased(c)) return wish;                                 // il rejoint le groupe : aucun frein, même pour un détour
            members.Clear();
            foreach (var m in ChameleonCharacter.All)
                if (m && !m.IsRespawning && !rig.Stragglers.Contains(m)) members.Add(m);
            if (rig.Stragglers.Contains(c)) return Record(c, wish, TowardGroup(c, wish), wish);    // déjà hors cadre (chute, catapulte) : il ne peut que revenir
            if (!members.Contains(c)) return wish;

            var live = MakeView(rig, rig.ShownFocus, rig.ShownZoom);           // l'image affichée (y compris un regard vers un élément)
            Vector3 p = c.Feet;
            Evaluate(rig, live, c, p, f0);
            Evaluate(rig, live, c, p + Vector3.right * Probe, fxp);
            Evaluate(rig, live, c, p - Vector3.right * Probe, fxm);
            Evaluate(rig, live, c, p + Vector3.forward * Probe, fzp);
            Evaluate(rig, live, c, p - Vector3.forward * Probe, fzm);
            Vector3 result = wish, strongest = Vector3.zero;
            float strongestShare = 0f;
            for (int pass = 0; pass < 2; pass++)                                  // deux passes : les coins (deux bords à la fois)
                for (int k = 0; k < f0.Count; k++)
                {
                    if (f0[k] <= -Soft) continue;
                    var g = new Vector3(fxp[k] - fxm[k], 0f, fzp[k] - fzm[k]) / (2f * Probe);
                    if (g.sqrMagnitude < 1e-6f) continue;
                    Vector3 n = g.normalized;
                    float outward = Vector3.Dot(result, n);
                    if (outward <= 0f) continue;
                    float share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-Soft, 0f, f0[k]));
                    result -= n * outward * share;
                    if (share > strongestShare) { strongestShare = share; strongest = n; }
                }
            if (strongestShare <= 0f) return wish;
            return Record(c, wish, result, strongest);
        }

        /// <summary>Hors cadre : seul le retour vers le groupe (ou le long) est permis.</summary>
        static Vector3 TowardGroup(ChameleonCharacter c, Vector3 wish)
        {
            Vector3 away = c.Feet - CoopGroup.Center;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) return wish;
            away.Normalize();
            float outward = Vector3.Dot(wish, away);
            return outward > 0f ? wish - away * outward : wish;
        }

        static Vector3 Record(ChameleonCharacter c, Vector3 wish, Vector3 result, Vector3 outwardDir)
        {
            float amount = Mathf.Clamp01(1f - result.magnitude / Mathf.Max(wish.magnitude, 1e-4f));
            held.TryGetValue(c, out var h);
            bool wasHeld = Time.time - h.at <= HeldMemory && h.amount >= HeldThreshold;
            h.amount = amount;
            h.at = Time.time;
            h.outward = outwardDir;
            if (amount >= HeldThreshold)
            {
                if (!wasHeld) Pressed?.Invoke(c, outwardDir);
                FrameEdgeCue.Show(c, outwardDir, amount);
                if (c.IsHuman && Time.time - h.vibratedAt >= VibrationGap)
                {
                    h.vibratedAt = Time.time;
                    PhoneFeedback.Send(c, PhoneFeedback.Strength.Light, "", PhoneFeedback.Info);
                }
                if (!c.IsHuman && amount >= 0.6f) result = Vector3.zero;          // un bot attend le groupe au lieu de glisser le long du bord
            }
            held[c] = h;
            return result;
        }

        /// <summary>
        /// Valeur de chaque contrainte (part de l'écran ; positive = hors de l'image) si c était en p : bords gauche, droit, bas et haut
        /// de c dans l'image actuelle, puis de chaque caméléon dans l'image au recul maximal centrée sur le milieu du groupe (avec p).
        /// </summary>
        static void Evaluate(GroupCamera rig, in View live, ChameleonCharacter c, Vector3 p, List<float> into)
        {
            into.Clear();
            if (c) Edges(live.Project(p + Vector3.up * BodyLift), into);
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            foreach (var m in members)
            {
                Vector3 q = m == c ? p : m.Feet;
                lo = Vector3.Min(lo, q);
                hi = Vector3.Max(hi, q);
            }
            var settled = MakeView(rig, (lo + hi) * 0.5f, rig.MaxZoomLimit);
            foreach (var m in members) Edges(settled.Project((m == c ? p : m.Feet) + Vector3.up * BodyLift), into);
        }

        static void Edges(Vector2 v, List<float> into)
        {
            into.Add(SideMargin - v.x);
            into.Add(v.x - (1f - SideMargin));
            into.Add(BottomAt(v.x) - v.y);
            into.Add(v.y - (1f - TopMargin));
        }

        /// <summary>Plus grand débordement (part de l'écran) du groupe hors de l'image au recul maximal recentrée (≤ 0 : tout le monde tient).</summary>
        public static float Overflow()
        {
            var rig = GroupCamera.Main;
            if (!rig || !rig.View) return float.NegativeInfinity;
            members.Clear();
            foreach (var m in ChameleonCharacter.All) if (m && !m.IsRespawning && !rig.Stragglers.Contains(m)) members.Add(m);
            if (members.Count == 0) return float.NegativeInfinity;
            Evaluate(rig, default, null, Vector3.zero, f0);
            float worst = float.NegativeInfinity;
            foreach (var v in f0) worst = Mathf.Max(worst, v);
            return worst;
        }
    }
}
