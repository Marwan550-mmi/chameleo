using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// HUD de la map 1 avec les pièces du kit Forêt (<see cref="HudKit"/>) : jauge d'attachement, progression des paliers, bandeau
    /// de palier, alertes et badges des joueurs. Chaque élément reprend la disposition de la maquette (coordonnées de hud-foret.svg,
    /// en commentaire) ; le comportement (valeurs, animations, tests) reste celui de <see cref="HUD"/>.
    /// </summary>
    public static class HudForet
    {
        // ------------------------------------------------------------------ jauge d'attachement (maquette : x 1220 → 1631, y 50,8 → 160)

        public sealed class Gauge
        {
            public RectTransform box, knot;
            public Image fill;
            public CanvasGroup emptyStar, fullStar;
            public TMP_Text label;
            bool full;

            /// <summary>Étoile pleine (jaune, plus grande) à 100 %, vide sinon.</summary>
            public void SetFull(bool value, bool animate = true)
            {
                if (full == value && animate) return;
                full = value;
                if (animate)
                {
                    UIMotion.Fade(fullStar, value ? 1f : 0f, UITheme.Base);
                    UIMotion.Fade(emptyStar, value ? 0f : 1f, UITheme.Base);
                    if (value) UIMotion.Punch(fullStar.transform, 0.25f);
                    return;
                }
                fullStar.alpha = value ? 1f : 0f;
                emptyStar.alpha = value ? 0f : 1f;
            }
        }

        static readonly Vector2 GaugeOrigin = new Vector2(1220f, 50.8f);
        // la boîte couvre l'emblème, la gorge et l'étoile jusqu'au bas de la gorge (y 126) : l'étiquette « ATTACHEMENT » est dessous
        static readonly Vector2 GaugeBox = new Vector2(411f, 75.2f);
        static readonly Rect FillRect = new Rect(1316f, 88f, 282f, 28f);

        public static Gauge BuildGauge(RectTransform root, Vector2 position, float value)
        {
            var g = new Gauge();
            g.box = UIFactory.Node(root, "Affection", new Vector2(1f, 1f), position, GaugeBox);
            HudKit.Place(g.box, "embleme", GaugeOrigin);
            HudKit.Place(g.box, "gorge", GaugeOrigin);
            var track = UIFactory.Rect(g.box, "Piste", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Local(FillRect.position), FillRect.size);
            // remplissage : le dégradé de la maquette reste fixe (orange à gauche, violet à droite) ; la jauge en découvre une part,
            // dans une découpe arrondie (rayon 14)
            g.fill = UIFactory.Panel(track, "Jauge", Vector2.zero, new Vector2(Mathf.Clamp01(value), 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, Color.white);
            g.fill.sprite = UISprites.Rounded(14f);
            g.fill.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var gradient = HudKit.Pose(g.fill.transform, "remplissage", new Vector2(0f, 0.5f), Vector2.zero, FillRect.size);
            gradient.rectTransform.anchorMin = new Vector2(0f, 0f);
            gradient.rectTransform.anchorMax = new Vector2(0f, 1f);
            gradient.rectTransform.sizeDelta = new Vector2(FillRect.width, 0f);
            foreach (float k in new[] { 0.25f, 0.5f, 0.75f })                 // repères 25, 50, 75 % (trait vert foncé, opacité 0,45)
                UIFactory.Panel(track, "Repere_" + Mathf.RoundToInt(k * 100f), new Vector2(k, 0.5f), new Vector2(k, 0.5f), new Vector2(0.5f, 0.5f),
                                Vector2.zero, new Vector2(2f, 20f), UITheme.WithAlpha(HudKit.Ink, 0.45f), false);
            var knot = HudKit.Place(g.box, "noeud", GaugeOrigin);
            g.knot = Centered(knot.rectTransform);                              // le nœud tourne sur lui-même quand l'attachement change
            var empty = HudKit.Place(g.box, "etoile", GaugeOrigin);
            var full = HudKit.Pose(g.box, "etoile_pleine", new Vector2(0f, 1f), Vector2.zero);
            full.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            full.rectTransform.anchoredPosition = Centered(empty.rectTransform).anchoredPosition;   // même centre, plus grande
            g.emptyStar = UIFactory.Group(empty);
            g.fullStar = UIFactory.Group(full);
            var tagShape = new Rect(1312f, 134f, 150f, 22f);
            HudKit.Place(g.box, "etiquette_jauge", GaugeOrigin).name = "Etiquette";
            g.label = UIFactory.Text(g.box, "Libelle", "ATTACHEMENT", TextRole.Kicker, HudKit.Ink, TextAlignmentOptions.Center,
                                     new Vector2(0f, 1f), Local(tagShape.position), tagShape.size);
            g.label.fontSize = 13f;
            g.label.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            g.label.characterSpacing = 6f;
            g.label.raycastTarget = false;
            g.SetFull(value >= 0.999f, false);
            return g;
        }

        static Vector2 Local(Vector2 svg) => new Vector2(svg.x - GaugeOrigin.x, -(svg.y - GaugeOrigin.y));

        /// <summary>Même place, pivot au centre (rotation, battement). L'élément doit être ancré en haut à gauche.</summary>
        static RectTransform Centered(RectTransform rt)
        {
            var size = rt.sizeDelta;
            var topLeft = rt.anchoredPosition - new Vector2(rt.pivot.x * size.x, (rt.pivot.y - 1f) * size.y);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = topLeft + new Vector2(size.x * 0.5f, -size.y * 0.5f);
            return rt;
        }

        // ------------------------------------------------------------------ progression des paliers (maquette : x 760 → 1120, y 96 → 152)

        const float DotStep = 34f, FirstDot = 34f, FlagGap = 47f, DiamondGap = 39f, PillHeight = 56f;
        static readonly Rect PillShape = new Rect(760f, 96f, 360f, 56f);

        /// <summary>
        /// Pilule crème cerclée de vert : un point par palier (fait : jaune, en cours : blanc cerclé, à venir : beige), le drapeau de
        /// la finale, puis le losange des éclats et leur compte. Renvoie les points (le drapeau en dernier).
        /// </summary>
        public static List<Graphic> BuildProgress(RectTransform box, int zones, bool shards, out TMP_Text shardText)
        {
            var dots = new List<Graphic>();
            shardText = null;
            int paliers = Mathf.Max(0, zones - 1);
            float flagX = FirstDot + (paliers - 1) * DotStep + FlagGap;
            float diamondX = flagX + DiamondGap;
            float width = shards ? diamondX + 16f + 48f + 20f : flagX + FirstDot;
            var pill = UIFactory.Rect(box, "Fond", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, PillHeight));
            HudKit.Fill(pill, "pilule", HudKit.Outset("pilule", PillShape));
            for (int i = 0; i < paliers; i++) dots.Add(At(box, "point_avenir", "Palier_" + (i + 1), FirstDot + i * DotStep));
            dots.Add(At(box, "drapeau", "Finale", flagX));
            if (shards)
            {
                At(box, "losange", "Eclats_Icone", diamondX);
                shardText = UIFactory.Text(box, "Eclats", "", TextRole.Label, HudKit.Ink, TextAlignmentOptions.Left,
                                           new Vector2(0f, 0.5f), new Vector2(diamondX + 16f, 0f), new Vector2(52f, 30f));
                shardText.rectTransform.pivot = new Vector2(0f, 0.5f);
                shardText.fontStyle = FontStyles.Bold;
                shardText.fontSize = 20f;
            }
            return dots;
        }

        static Image At(RectTransform box, string piece, string name, float x)
        {
            var img = HudKit.Pose(box, piece, new Vector2(0f, 0.5f), Vector2.zero);
            img.name = name;
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            img.rectTransform.anchoredPosition = new Vector2(x, 0f);
            return img;
        }

        /// <summary>Paliers faits, en cours, à venir : la pièce de la maquette qui correspond ; la finale garde son drapeau.</summary>
        public static void RefreshProgress(List<Graphic> dots, int index)
        {
            for (int i = 0; i < dots.Count; i++)
            {
                int n = i + 1;
                var img = dots[i] as Image;
                if (!img) continue;
                if (i == dots.Count - 1)
                {
                    UIMotion.Scale(img.transform, n == index ? 1.2f : 1f, UITheme.Base, Ease.OutBack);
                    continue;
                }
                string piece = n < index ? "point_fait" : n == index ? "point_courant" : "point_avenir";
                img.sprite = HudKit.Sprite(piece);
                img.rectTransform.sizeDelta = HudKit.Size(piece);
            }
        }

        // ------------------------------------------------------------------ bandeau de palier (maquette : planche x 60 → 700, y 54 → 190)

        static readonly Vector2 BannerOrigin = new Vector2(56f, 50f);
        public static readonly Vector2 BannerSize = new Vector2(648f, 152f);

        /// <summary>Planche de bois feuillue, étiquette crème posée dessus (« Palier 2 sur 7 »), titre du palier sur la planche.</summary>
        public static RectTransform BuildBanner(RectTransform root, Vector2 home, out TMP_Text kicker, out TMP_Text title)
        {
            var box = UIFactory.Node(root, "Annonce", new Vector2(0.5f, 1f), home, BannerSize);
            HudKit.Place(box, "bandeau", BannerOrigin);
            var tagShape = new Rect(270f, 54f, 220f, 34f);
            HudKit.Place(box, "bandeau_etiquette", BannerOrigin).name = "Etiquette";
            kicker = UIFactory.Text(box, "Etape", "", TextRole.Label, HudKit.Ink, TextAlignmentOptions.Center, new Vector2(0f, 1f),
                                    new Vector2(tagShape.x - BannerOrigin.x, -(tagShape.y - BannerOrigin.y)), tagShape.size);
            kicker.fontSize = 18f;
            kicker.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            kicker.characterSpacing = 6f;
            var titleShape = new Rect(86f, 110f, 588f, 62f);                     // le panneau plus sombre au milieu de la planche
            title = UIFactory.Text(box, "Titre", "", TextRole.Title, HudKit.Cream, TextAlignmentOptions.Center, new Vector2(0f, 1f),
                                   new Vector2(titleShape.x - BannerOrigin.x, -(titleShape.y - BannerOrigin.y)), titleShape.size, TextFx.Shadow);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true;                                       // une fois par palier : jamais de titre coupé
            title.fontSizeMin = 30f;
            title.fontSizeMax = 44f;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            return box;
        }

        // ------------------------------------------------------------------ esprit plongeant derrière un élément du HUD

        static readonly Vector3[] boxCorners = new Vector3[4];

        /// <summary>
        /// L'esprit plongeant (palier 4) est-il à l'écran derrière cet élément (marge de 40 px) ? Vu dans Chrome le 17/12 : il planait
        /// au-dessus de l'équipe, juste sous la consigne « Camouflez-vous… », et restait caché.
        /// </summary>
        public static bool SpiritBehind(RectTransform box)
        {
            var cam = Camera.main;
            if (!cam) return false;
            var area = ScreenArea(box, 0f, 40f);
            foreach (var danger in Registry<IDanger>.All)
            {
                if (!(danger is DivingPredator spirit) || !spirit.body || !spirit.IsDangerActive) continue;
                var p = cam.WorldToScreenPoint(spirit.body.position);
                if (p.z > 0f && area.Contains(new Vector2(p.x, p.y))) return true;
            }
            return false;
        }

        /// <summary>
        /// Repères du décor que le message central ne doit pas cacher : leurs enfants actifs comptent (cases et gemmes du jeu de mémoire
        /// du gardien, palier 7 ; vu dans Chrome le 22/12 : la consigne cachait les signes de la toute première démonstration).
        /// </summary>
        public static readonly HashSet<Transform> KeepInView = new HashSet<Transform>();

        /// <summary>Un enfant actif d'un repère de <see cref="KeepInView"/> est-il à l'écran dans cette zone (pixels d'écran) ?</summary>
        public static bool KeptBehind(Rect area)
        {
            var cam = Camera.main;
            if (!cam || KeepInView.Count == 0) return false;
            foreach (var keeper in KeepInView)
            {
                if (!keeper || !keeper.gameObject.activeInHierarchy) continue;
                foreach (Transform child in keeper)
                {
                    if (!child.gameObject.activeInHierarchy) continue;
                    var p = cam.WorldToScreenPoint(child.position);
                    if (p.z > 0f && area.Contains(new Vector2(p.x, p.y))) return true;
                }
            }
            return false;
        }

        /// <summary>Emprise d'un élément en pixels d'écran (calque en surimpression), décalée de <paramref name="dy"/> px et élargie d'une marge.</summary>
        public static Rect ScreenArea(RectTransform box, float dy, float margin)
        {
            box.GetWorldCorners(boxCorners);
            return Rect.MinMaxRect(boxCorners[0].x - margin, boxCorners[0].y + dy - margin, boxCorners[2].x + margin, boxCorners[2].y + dy + margin);
        }

        // ------------------------------------------------------------------ alerte (maquette : x 60 → 760, y 270 → 346)

        public const float AlertWidth = 440f, AlertHeight = 76f, AlertFont = 23f;
        static readonly Rect AlertShape = new Rect(60f, 270f, 700f, 76f);

        /// <summary>Longue pilule crème cerclée de vert, pastille d'icône à gauche (disque vert foncé, couleur de l'alerte, anneau crème).</summary>
        public static RectTransform BuildAlert(RectTransform layer, string text, string glyph, Color color, out float height)
        {
            var box = UIFactory.Node(layer, "Notification", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(AlertWidth, AlertHeight));
            HudKit.Fill(box, "alerte", HudKit.Outset("alerte", AlertShape));
            const float BadgeX = 46f;                                            // centre de la pastille : 46 unités du bord gauche
            var back = HudKit.Pose(box, "alerte_pastille", new Vector2(0f, 0.5f), new Vector2(BadgeX, 0f));
            back.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var disc = UIFactory.Disc(box, "Couleur", 50f, color, new Vector2(0f, 0.5f), new Vector2(BadgeX, 0f));
            disc.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            HudKit.Pose(disc.transform, "alerte_anneau", new Vector2(0.5f, 0.5f), Vector2.zero);
            UIFactory.Icon(disc.transform, "Icone", glyph, 26f, HudKit.Cream, new Vector2(0.5f, 0.5f), Vector2.zero);
            var label = UIFactory.TextFill(box, "Texte", text, TextRole.Label, HudKit.Ink, TextAlignmentOptions.Left, new Vector4(90f, 8f, 34f, 8f));
            label.fontSize = AlertFont;
            height = Mathf.Max(AlertHeight, label.GetPreferredValues(text, AlertWidth - 124f, 0f).y + 28f);
            box.sizeDelta = new Vector2(AlertWidth, height);
            return box;
        }

        // ------------------------------------------------------------------ badges des joueurs (maquette : anneau 112, plaque 140 × 36)

        public const float BadgeSpacing = 150f, BadgeWidth = 140f, BadgeHeight = 156f, Ring = 112f, RingWidth = 9f;

        /// <summary>Disque crème (94) entre l'anneau de couleur (112) et le portrait (86, fond beige).</summary>
        public static void CreamDisc(RectTransform chip)
        {
            var disc = UIFactory.Disc(chip, "Creme", Ring - RingWidth * 2f, HudKit.Cream, new Vector2(0.5f, 1f), new Vector2(0f, -RingWidth));
            disc.rectTransform.pivot = new Vector2(0.5f, 1f);
        }

        /// <summary>Plaque du nom : pilule crème cerclée de vert foncé, prénom en vert foncé.</summary>
        public static void NamePlate(RectTransform chip, string name)
        {
            var shape = new Rect(80f, 854f, 140f, 36f);
            var plate = UIFactory.Rect(chip, "Nom_Fond", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, shape.size);
            HudKit.Fill(plate, "plaque", HudKit.Outset("plaque", shape));
            var label = UIFactory.TextFill(plate, "Nom", name, TextRole.Caption, HudKit.Ink, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            plate.sizeDelta = new Vector2(Mathf.Max(shape.width, label.GetPreferredValues(name).x + 32f), shape.height);
        }
    }
}
