using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Éléments du HUD des quatre maps, montés avec les pièces de l'habillage de la map (<see cref="HudKit"/> : forêt, cristal, canopée) :
    /// jauge d'attachement, progression des paliers, bandeau de palier, alertes et badges des joueurs. Chaque élément reprend la
    /// disposition de la maquette (coordonnées de hud-foret.svg, en commentaire) ; le comportement reste celui de <see cref="HUD"/>.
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
        const float GaugeHeight = 75.2f;
        static readonly Rect ForestFill = new Rect(1316f, 88f, 282f, 28f);
        /// <summary>Hauteur, depuis le haut de la jauge, de la ligne sur laquelle s'alignent la jauge, la progression et l'annonce.</summary>
        public const float GaugeAxis = 51.2f;

        public static Gauge BuildGauge(RectTransform root, Vector2 position, float value)
        {
            var g = new Gauge();
            g.box = UIFactory.Node(root, "Affection", new Vector2(1f, 1f), position, new Vector2(HudKit.Box("etoile").xMax - GaugeOrigin.x, GaugeHeight));
            HudKit.Place(g.box, "embleme", GaugeOrigin);
            HudKit.Place(g.box, "gorge", GaugeOrigin);
            g.fill = HudKit.Segments > 0 ? SegmentedFill(g.box, value) : SmoothFill(g.box, value);
            var knot = HudKit.Place(g.box, "noeud", GaugeOrigin);
            g.knot = Centered(knot.rectTransform);                              // le nœud tourne sur lui-même quand l'attachement change
            var empty = HudKit.Place(g.box, "etoile", GaugeOrigin);
            var full = HudKit.Pose(g.box, "etoile_pleine", new Vector2(0f, 1f), Vector2.zero);
            full.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            full.rectTransform.anchoredPosition = Centered(empty.rectTransform).anchoredPosition;   // même centre, plus grande
            g.emptyStar = UIFactory.Group(empty);
            g.fullStar = UIFactory.Group(full);
            var tagBox = HudKit.Box("etiquette_jauge");
            var tagShape = new Rect(tagBox.x + 4f, tagBox.y + 4f, 150f, 22f);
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

        /// <summary>Forêt : dégradé continu, découvert dans une découpe arrondie, avec ses repères.</summary>
        static Image SmoothFill(RectTransform box, float value)
        {
            var track = UIFactory.Rect(box, "Piste", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Local(ForestFill.position), ForestFill.size);
            // remplissage : le dégradé de la maquette reste fixe (orange à gauche, violet à droite) ; la jauge en découvre une part,
            // dans une découpe arrondie (rayon 14)
            var fill = UIFactory.Panel(track, "Jauge", Vector2.zero, new Vector2(Mathf.Clamp01(value), 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, Color.white);
            fill.sprite = UISprites.Rounded(14f);
            fill.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var gradient = HudKit.Pose(fill.transform, "remplissage", new Vector2(0f, 0.5f), Vector2.zero, ForestFill.size);
            gradient.rectTransform.anchorMin = new Vector2(0f, 0f);
            gradient.rectTransform.anchorMax = new Vector2(0f, 1f);
            gradient.rectTransform.sizeDelta = new Vector2(ForestFill.width, 0f);
            foreach (float k in new[] { 0.25f, 0.5f, 0.75f })                 // repères 25, 50, 75 % (trait vert foncé, opacité 0,45)
                UIFactory.Panel(track, "Repere_" + Mathf.RoundToInt(k * 100f), new Vector2(k, 0.5f), new Vector2(k, 0.5f), new Vector2(0.5f, 0.5f),
                                Vector2.zero, new Vector2(2f, 20f), UITheme.WithAlpha(HudKit.Ink, 0.45f), false);
            return fill;
        }

        /// <summary>Cristal et canopée : des segments entiers s'allument (<see cref="SegmentFill"/>) ; les segments vides sont dans la gorge.</summary>
        static Image SegmentedFill(RectTransform box, float value)
        {
            var area = HudKit.Box("remplissage");
            var lit = UIFactory.Rect(box, "Segments", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Local(area.position), area.size)
                               .gameObject.AddComponent<SegmentFill>();
            if (HudKit.Hexagonal) lit.gameObject.AddComponent<CanvasRenderer>();   // sans lui, rien n'est dessiné (vu le 25/12 : jauge toujours vide). Map 4 (canopée) : même défaut, laissé à Marwan
            lit.sprite = HudKit.Sprite("remplissage");
            lit.segments = HudKit.Segments;
            lit.step = HudKit.SegmentStep;
            lit.slant = HudKit.SegmentSlant;
            lit.raycastTarget = false;
            // les couleurs de la fusion (FusionGauge) se posent dans la jauge : la piste les découpe à la forme des segments
            var track = HudKit.Place(box, "remplissage", GaugeOrigin);
            track.name = "Piste";
            track.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var fill = UIFactory.Panel(track.transform, "Jauge", Vector2.zero, new Vector2(Mathf.Clamp01(value), 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, Color.white);
            fill.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            lit.source = fill.rectTransform;
            return fill;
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
            var titleShape = HudKit.TitleShape;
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

        /// <summary>
        /// Repères au sol à garder visibles, avec leur rayon (m) : les pierres du gardien. Vu le 24/12 : l'indice écrit cachait la pierre
        /// verte et une partie de l'orange, celles où il dit de marcher. Tant qu'il y en a, les caméléons ne bavardent pas (bulles).
        /// </summary>
        public static readonly Dictionary<Transform, float> KeepSpots = new Dictionary<Transform, float>();

        /// <summary>
        /// Points à viser que l'indice écrit laisse visibles, le temps de leur palier (map 2, palier 3 ; vu le 25/12 : « Lance ta langue vers
        /// l'accroche » se posait sur l'accroche).
        /// </summary>
        public static readonly HashSet<Transform> KeepPoints = new HashSet<Transform>();

        /// <summary>Place d'un disque posé au sol, en pixels d'écran ; faux s'il est derrière la caméra.</summary>
        public static bool SpotOnScreen(Camera cam, Vector3 center, float radius, out Rect area)
        {
            Vector3 c = cam.WorldToScreenPoint(center);
            float halfX = Mathf.Abs(cam.WorldToScreenPoint(center + cam.transform.right * radius).x - c.x);
            var ahead = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            float halfY = Mathf.Abs(cam.WorldToScreenPoint(center + ahead * radius).y - c.y);
            area = Rect.MinMaxRect(c.x - halfX, c.y - halfY, c.x + halfX, c.y + halfY);
            return c.z > 0f;
        }

        /// <summary>Un enfant actif d'un repère de <see cref="KeepInView"/>, ou un disque de <see cref="KeepSpots"/>, est-il dans cette zone (pixels d'écran) ?</summary>
        public static bool KeptBehind(Rect area)
        {
            var cam = Camera.main;
            if (!cam) return false;
            foreach (var spot in KeepSpots)
                if (spot.Key && SpotOnScreen(cam, spot.Key.position, spot.Value, out var disc) && area.Overlaps(disc)) return true;
            foreach (var point in KeepPoints)
            {
                if (!point || !point.gameObject.activeInHierarchy) continue;
                var p = cam.WorldToScreenPoint(point.position);
                if (p.z > 0f && area.Contains(new Vector2(p.x, p.y))) return true;
            }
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

        /// <summary>
        /// Tant qu'un palier a des <see cref="KeepPoints"/> : un caméléon est-il dans cette zone (pixels d'écran) ? L'indice, en descendant
        /// pour libérer l'accroche, se posait sur ceux qui attendent sur l'autre rive.
        /// </summary>
        public static bool TeamBehind(Rect area)
        {
            var cam = Camera.main;
            if (!cam || KeepPoints.Count == 0) return false;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning) continue;
                var p = cam.WorldToScreenPoint(c.Center);
                if (p.z > 0f && area.Contains(new Vector2(p.x, p.y))) return true;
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
        /// <summary>Indice du palier : taille « corps » du cahier des charges, lisible depuis le canapé.</summary>
        public const float HintFont = 30f;
        static readonly Rect AlertShape = new Rect(60f, 270f, 700f, 76f);

        /// <summary>Longue pilule crème cerclée de vert, pastille d'icône à gauche (disque vert foncé, couleur de l'alerte, anneau crème).</summary>
        public static RectTransform BuildAlert(RectTransform layer, string text, string glyph, Color color, out float height, float font = AlertFont)
        {
            var box = UIFactory.Node(layer, "Notification", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(AlertWidth, AlertHeight));
            HudKit.Fill(box, "alerte", HudKit.Outset("alerte", AlertShape));
            const float BadgeX = 46f;                                            // centre de la pastille : 46 unités du bord gauche
            var disc = AlertBadge(box, new Vector2(BadgeX, 0f), color);
            UIFactory.Icon(disc, "Icone", glyph, 26f, HudKit.LightCards ? HudKit.Cream : HudKit.Shade, new Vector2(0.5f, 0.5f), Vector2.zero);
            var label = UIFactory.TextFill(box, "Texte", text, TextRole.Label, HudKit.Ink, TextAlignmentOptions.Left, new Vector4(90f, 8f, 34f, 8f));
            label.fontSize = font;
            height = Mathf.Max(AlertHeight, label.GetPreferredValues(text, AlertWidth - 124f, 0f).y + 28f);
            box.sizeDelta = new Vector2(AlertWidth, height);
            return box;
        }

        /// <summary>Pastille de l'alerte, à sa couleur : disque cerclé (forêt), hexagone (cristal), disque sur bois (canopée).</summary>
        static Transform AlertBadge(RectTransform box, Vector2 at, Color color)
        {
            if (!HudKit.DrawnBadges)
            {
                Middle(HudKit.Pose(box, "alerte_pastille", new Vector2(0f, 0.5f), at));
                var disc = Middle(UIFactory.Disc(box, "Couleur", 50f, color, new Vector2(0f, 0.5f), at));
                HudKit.Pose(disc, "alerte_anneau", new Vector2(0.5f, 0.5f), Vector2.zero);
                return disc;
            }
            // les deux autres kits ont une pastille blanche, à teinter ; l'anneau de la canopée est un disque plein, dessous
            var ring = Middle(HudKit.Pose(box, "alerte_anneau", new Vector2(0f, 0.5f), at));
            var badge = HudKit.Pose(box, "alerte_pastille", new Vector2(0f, 0.5f), at);
            badge.color = color;
            if (HudKit.Hexagonal) ring.SetAsLastSibling();
            return Middle(badge);
        }

        static Transform Middle(Image img)
        {
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            return img.transform;
        }

        // ------------------------------------------------------------------ badges des joueurs (maquette : anneau 112, plaque 140 × 36)

        public const float BadgeSpacing = 184f, BadgeWidth = 140f, BadgeHeight = 156f + PlayerTag.Row, Ring = 112f, RingWidth = 9f;

        static readonly Vector2 BadgeTop = new Vector2(0.5f, 1f);

        /// <summary>
        /// Anneau dessiné du kit (cristal, canopée) : la pièce entière, assombrie, sert de piste ; la même, découverte en tournant, est
        /// la recharge du pouvoir ; le cœur du badge est posé dessus. Renvoie la recharge.
        /// </summary>
        public static Image DrawnRing(RectTransform chip, CharacterId id)
        {
            string piece = "badge_" + id.ToString().ToLowerInvariant();
            var center = new Vector2(0f, -Ring * 0.5f);
            var track = HudKit.Pose(chip, piece, BadgeTop, center);
            track.name = "Piste";
            track.color = new Color(0.45f, 0.45f, 0.5f, 1f);
            Middle(track);
            var gauge = HudKit.Pose(chip, piece, BadgeTop, center);
            gauge.name = "Pouvoir";
            gauge.type = Image.Type.Filled;
            gauge.fillMethod = Image.FillMethod.Radial360;
            gauge.fillOrigin = (int)Image.Origin360.Top;
            Middle(gauge);
            if (HudKit.Hexagonal)
            {
                var heart = HudKit.Pose(chip, "alerte_pastille", BadgeTop, center, null, 1.8f);
                heart.name = "Coeur";
                heart.color = HudKit.Shade;
                Middle(heart);
            }
            else Middle(UIFactory.Disc(chip, "Coeur", Ring - RingWidth * 2f, HudKit.Cream, BadgeTop, center));
            return gauge;
        }

        /// <summary>Portrait à six côtés (cristal) : le fond et la découpe prennent la forme du badge.</summary>
        public static void HexagonalPortrait(Image portrait)
        {
            var size = HudKit.Size("badge_fond");
            portrait.color = Color.white;
            portrait.sprite = HudKit.Sprite("badge_fond");
            portrait.rectTransform.sizeDelta = size;
            portrait.rectTransform.anchoredPosition = new Vector2(0f, -(Ring - size.y) * 0.5f);
            var mask = portrait.transform.Find("Masque");
            if (!mask) return;
            var shape = mask.GetComponent<Image>();
            shape.sprite = portrait.sprite;
            shape.color = Color.white;
            shape.rectTransform.sizeDelta = size;
            var picture = mask.Find("Image");
            if (picture) picture.GetComponent<Image>().preserveAspect = true;
        }

        /// <summary>Disque crème (94) entre l'anneau de couleur (112) et le portrait (86, fond beige).</summary>
        public static void CreamDisc(RectTransform chip)
        {
            var disc = UIFactory.Disc(chip, "Creme", Ring - RingWidth * 2f, HudKit.Cream, new Vector2(0.5f, 1f), new Vector2(0f, -RingWidth));
            disc.rectTransform.pivot = new Vector2(0.5f, 1f);
        }

        /// <summary>Plaque du nom (pilule crème, cristal ou bois), prénom dans la teinte qui s'y lit.</summary>
        public static void NamePlate(RectTransform chip, string name)
        {
            var shape = new Rect(80f, 854f, 140f, 36f);
            var plate = UIFactory.Rect(chip, "Nom_Fond", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, PlayerTag.Row), shape.size);
            HudKit.Fill(plate, "plaque", HudKit.Outset("plaque", shape));
            var label = UIFactory.TextFill(plate, "Nom", name, TextRole.Caption, HudKit.PlateInk, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            plate.sizeDelta = new Vector2(Mathf.Max(shape.width, label.GetPreferredValues(name).x + 32f), shape.height);
        }
    }
}
