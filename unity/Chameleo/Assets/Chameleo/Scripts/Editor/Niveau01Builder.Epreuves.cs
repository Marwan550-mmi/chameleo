using System.Collections.Generic;
using System.Linq;
using Chameleo.Level01;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Les deux épreuves coopératives ajoutées au parcours existant de la map 1, sur ses passages obligés :
    /// « La porte de ronces » (mécanisme caché) dans le couloir étroit entre les pierres de couleur et la branche,
    /// « Le gué invisible » (passage invisible) sur le ruisseau entre la clairière de l'esprit et les trois leviers.
    /// </summary>
    public static partial class Niveau01Builder
    {
        static readonly Color Ronce = new Color(0.2f, 0.17f, 0.09f), Epine = new Color(0.42f, 0.12f, 0.1f);

        // ------------------------------------------------------------------ palier 2 : la porte de ronces (couloir x 14 → 21)

        const float GateBx = 19.6f;

        static PuzzleZone PorteRonces()
        {
            var z = Zone<PorteDeRonces>("PorteRonces", 2, "La porte de ronces",
                "Une porte de ronces ferme le couloir : Caléane trouve le mécanisme caché, Caléa les pièges ; Caléo tourne la roue sous le dôme de Caléon.");
            z.transform.position = W(15.5f, 0f);
            z.checkpoint = Spawns("Palier2", gameplay, WG(11.4f, 2.4f), WG(11.4f, 0.8f), WG(12.8f, 1.6f), WG(12.8f, 0f));
            var gate = BrambleGate(z.transform, out var gateCollider, out var obstacle, out var buds);
            z.gate = gate;
            z.gateCollider = gateCollider;
            z.gateObstacle = obstacle;

            var violet = new Color(0.66f, 0.38f, 0.98f);
            var glyph = Niveau03Builder.Glow("M1_Glyphe_Porte", violet, 1.8f);
            var rune = Niveau03Builder.MeshAt("Rune_De_La_Porte", gate, SaveMesh(ProceduralMeshes.Ring(0.62f, 1f, 6), "Rune_Porte_M1"), glyph,
                W(GateBx - 0.5f, 0f, 1.5f), new Vector3(0.9f, 0.9f, 0.02f), Quaternion.Euler(-90f, 0f, 0f), gameplayLayer);
            rune.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            z.wheel = Wheel(z.transform, WG(11.2f, -4.4f), violet, rune.GetComponent<Renderer>());
            z.snares = new[] { Snare("Piege_1", z.transform, WG(11.5f, -2.7f), 1), Snare("Piege_2", z.transform, WG(12.8f, -4.3f), 2) };
            LeafPile("Feuilles_Leurre_1", z.transform, WG(10.3f, -2.8f));     // tas de feuilles inoffensifs : seule Caléa sait lesquels sont piégés
            LeafPile("Feuilles_Leurre_2", z.transform, WG(13.9f, -4.7f));
            z.thorns = Thorns(z.transform, buds);

            z.head = Empty("Devant_La_Porte", z.transform, WG(18.0f, 0f)).transform;
            z.revealStand = Empty("Place_Revelation", z.transform, WG(13.2f, -1.2f)).transform;
            z.scoutStand = Empty("Place_Vigilance", z.transform, WG(12.6f, -1.0f)).transform;
            z.caleoStand = Empty("Place_Caleo", z.transform, WG(10.0f, -4.4f)).transform;
            z.caleonStand = Empty("Place_Caleon", z.transform, WG(9.5f, -3.4f)).transform;
            z.safeApproach = Empty("Passage_Sur", z.transform, WG(9.6f, -1.6f)).transform;
            Exit(z, 21.0f, WG(23.5f, 0f));

            var teaser = Empty("Teaser_2", z.transform, gate.position).AddComponent<TrialTeaser>();
            teaser.zone = z;
            teaser.style = TrialTeaser.Style.Revelation;
            teaser.featured = CharacterId.Caleane;
            teaser.title = "La porte de ronces";
            teaser.line = "Un mécanisme caché ouvre la porte de ronces : Caléane le révèle, Caléa voit les pièges, Caléo tourne la roue sous le dôme de Caléon.";
            teaser.focus = gate;
            teaser.glow = buds;
            Debug.Log($"NIVEAU01_PORTE porte {gate.position} roue {z.wheel.transform.position} pièges {z.snares.Length}");
            return z;
        }

        /// <summary>Mur de tiges de ronce entrelacées hérissées d'épines, qui ferme le couloir (calque gameplay, hors NavMesh).</summary>
        static Transform BrambleGate(Transform parent, out Collider collider, out NavMeshObstacle obstacle, out Renderer[] buds)
        {
            var root = Empty("Porte_De_Ronces", parent, W(GateBx, 0f));
            root.layer = gameplayLayer;
            var stem = Mat("M1_Ronce", Ronce);
            var thorn = Mat("M1_Epine", Epine);
            var leaf = Mat("M_Feuille_Ronce", new Color(0.2f, 0.42f, 0.16f));
            var rng = new System.Random(19);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int i = 0; i < 13; i++)
            {
                float by = -2.4f + i * 0.4f, h = R(2.2f, 3f);
                Prim(PrimitiveType.Cylinder, "Tige_" + (i + 1), root.transform, W(GateBx + R(-0.2f, 0.2f), by, h * 0.5f), new Vector3(R(0.24f, 0.34f), h * 0.5f, R(0.24f, 0.34f)), stem, gameplayLayer, false,
                     Quaternion.Euler(R(-8f, 8f), 0f, R(-14f, 14f)));
            }
            for (int i = 0; i < 10; i++)
            {
                float by = R(-1.8f, 1.8f), bz = R(0.5f, 2.3f);
                Prim(PrimitiveType.Cylinder, "Tige_Croisee_" + (i + 1), root.transform, W(GateBx - R(0f, 0.25f), by, bz), new Vector3(0.2f, 1.6f, 0.2f), stem, gameplayLayer, false,
                     Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 55f : -55f) + R(-10f, 10f)));
            }
            for (int i = 0; i < 48; i++)
            {
                var pos = W(GateBx - R(0.15f, 0.35f), R(-2.3f, 2.3f), R(0.3f, 2.6f));
                Prim(PrimitiveType.Cube, "Epine_" + (i + 1), root.transform, pos, new Vector3(0.05f, 0.05f, 0.26f), thorn, gameplayLayer, false,
                     Quaternion.Euler(R(-30f, 30f), 180f + R(-35f, 35f), 45f));
            }
            for (int i = 0; i < 22; i++)
                Prim(PrimitiveType.Sphere, "Feuilles_" + (i + 1), root.transform, W(GateBx + R(-0.3f, 0.3f), R(-2.4f, 2.4f), R(0.3f, 2.9f)), new Vector3(R(0.5f, 0.8f), R(0.3f, 0.45f), R(0.45f, 0.7f)), leaf, gameplayLayer, false,
                     Quaternion.Euler(R(-20f, 20f), R(0f, 180f), R(-20f, 20f)));
            var budMat = Niveau03Builder.Glow("M1_Bourgeon_Ronce", new Color(0.95f, 0.28f, 0.18f), 0.4f);
            buds = new Renderer[3];
            for (int i = 0; i < 3; i++)
            {
                var b = Prim(PrimitiveType.Sphere, "Bourgeon_" + (i + 1), root.transform, W(GateBx - 0.3f, -1.4f + i * 1.4f, 2.55f + (i == 1 ? 0.25f : 0f)), Vector3.one * 0.26f, budMat, gameplayLayer, false);
                b.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                buds[i] = b.GetComponent<Renderer>();
            }
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.45f, 0f);
            box.size = new Vector3(5.4f, 2.9f, 0.8f);
            collider = box;
            obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = box.center;
            obstacle.size = box.size;
            obstacle.carving = true;
            return root.transform;
        }

        /// <summary>Roue de pierre couchée au sol, gravée d'une rune : cachée jusqu'au prisme, reliée à la porte par une veine de lumière.</summary>
        static HiddenWheel Wheel(Transform parent, Vector3 at, Color color, Renderer gateRune)
        {
            var root = Empty("Roue_Cachee", parent, at);
            root.layer = gameplayLayer;
            var stone = Mat("M1_Roue_Pierre", new Color(0.5f, 0.49f, 0.45f));
            var disc = Empty("Roue", root.transform, at).transform;
            Prim(PrimitiveType.Cylinder, "Meule", disc, at + Vector3.up * 0.14f, new Vector3(1.4f, 0.14f, 1.4f), stone, gameplayLayer, false);
            Prim(PrimitiveType.Cylinder, "Moyeu", disc, at + Vector3.up * 0.32f, new Vector3(0.36f, 0.1f, 0.36f), stone, gameplayLayer, false);
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cube, "Manette_" + (i + 1), disc, at + Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0f, 0.34f, 0.48f), new Vector3(0.14f, 0.16f, 0.62f), stone, gameplayLayer, false,
                     Quaternion.Euler(0f, i * 90f, 0f));
            var glyph = Niveau03Builder.MeshAt("Rune_Roue", disc, SaveMesh(ProceduralMeshes.Ring(0.7f, 0.86f, 6), "Rune_Roue_M1"), Niveau03Builder.Glow("M1_Glyphe_Roue", color, 1.6f),
                at + Vector3.up * 0.29f, new Vector3(1.15f, 0.01f, 1.15f), null, gameplayLayer);
            glyph.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var body = root.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0f, 0.25f, 0f);
            body.radius = 0.72f;
            body.height = 0.5f;
            var w = root.AddComponent<HiddenWheel>();
            w.wheel = disc;
            w.body = body;
            w.gateRune = gateRune;
            w.color = color;
            var veinGo = new GameObject("Veine_De_Lumiere");
            veinGo.transform.SetParent(root.transform, false);
            var vein = veinGo.AddComponent<LineRenderer>();
            vein.useWorldSpace = true;
            vein.widthMultiplier = 0.14f;
            vein.numCapVertices = 3;
            vein.shadowCastingMode = ShadowCastingMode.Off;
            vein.sharedMaterial = Niveau03Builder.Glow("M1_Veine_Lumiere", color, 2f);
            vein.enabled = false;
            w.vein = vein;
            w.veinPath = new[] { WG(GateBx - 0.4f, 0.3f), WG(17.4f, -0.6f), WG(15.2f, 0.4f), WG(13.9f, -0.9f), WG(12.9f, -2.0f), WG(11.6f, -3.7f) }
                .Select(p => p + Vector3.up * 0.06f).ToArray();
            return w;
        }

        /// <summary>Piège de ronces : une plaque de feuilles mortes, quelques épines couchées qui se dressent en rouge.</summary>
        static ThornSnare Snare(string name, Transform parent, Vector3 at, int seed)
        {
            var root = Empty(name, parent, at);
            var s = root.AddComponent<ThornSnare>();
            s.radius = 0.75f;
            LeafPile("Feuilles_Mortes", root.transform, at);
            var thorns = Empty("Epines", root.transform, at).transform;
            var mat = Mat("M1_Epine_Piege", Epine);
            var list = new List<Renderer>();
            var rng = new System.Random(seed * 7);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 40f + (float)rng.NextDouble() * 15f, r = 0.15f + (float)rng.NextDouble() * 0.45f;
                var p = at + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.18f, r);
                var t = Niveau03Builder.MeshAt("Epine_" + (i + 1), thorns, Niveau03Builder.coneMesh, mat, p, new Vector3(0.1f, 0.36f, 0.1f), Quaternion.Euler(0f, a, (float)rng.NextDouble() * 20f - 10f));
                t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                list.Add(t.GetComponent<Renderer>());
            }
            s.thorns = thorns;
            s.thornRenderers = list.ToArray();
            return s;
        }

        /// <summary>Tas de feuilles mortes au ras du sol (piège ou leurre, impossible à distinguer sans la Vigilance de Caléa).</summary>
        static void LeafPile(string name, Transform parent, Vector3 at)
        {
            var mat = Mat("M1_Feuilles_Mortes", new Color(0.4f, 0.4f, 0.2f));
            var pile = Prim(PrimitiveType.Cylinder, name, parent, at + Vector3.up * 0.015f, new Vector3(1.5f, 0.012f, 1.5f), mat, 0, false);
            pile.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 5; i++)
                Prim(PrimitiveType.Sphere, "Feuille_" + (i + 1), pile.transform, at + Quaternion.Euler(0f, i * 72f + name.Length * 11f, 0f) * new Vector3(0f, 0.04f, 0.3f + i * 0.08f),
                     new Vector3(0.34f, 0.05f, 0.22f), mat, 0, false, Quaternion.Euler(0f, i * 50f, 0f)).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Ronces tireuses : la porte elle-même crache des épines vers la roue pendant qu'elle s'ouvre (endormies sinon).</summary>
        static StoneGuardian Thorns(Transform parent, Renderer[] buds)
        {
            var go = Empty("Ronces_Tireuses", parent, W(GateBx, 0f));
            go.transform.rotation = Quaternion.LookRotation(W(11.2f, -4.4f) - W(GateBx, 0f));
            var muzzle = Empty("Bouche", go.transform, W(GateBx - 0.4f, 0f, 2.5f)).transform;
            var g = go.AddComponent<StoneGuardian>();
            g.muzzle = muzzle;
            g.eyes = buds;
            g.glow = new Color(0.95f, 0.28f, 0.18f);
            g.label = "Ronces tireuses";
            g.sendToCheckpoint = true;
            g.volley = 2;
            g.interval = 1.6f;
            g.chargeTime = 0.8f;
            g.wakeDelay = 0.4f;
            g.shotSpeed = 9f;
            g.arcHeight = 2.4f;
            g.watchCenter = W(11.0f, -3.9f, 1.0f);
            g.watchSize = new Vector3(4.8f, 6f, 4.8f);                    // la roue et ses abords seulement : l'équipe qui attend à la porte est à l'abri
            g.Silenced = true;
            return g;
        }

        // ------------------------------------------------------------------ palier 5 : le gué invisible (ruisseau x 61,2 → 65,8)

        static readonly float[] FordRows = { 61.95f, 63.5f, 65.05f };
        static readonly float[] FordColumns = { 1.55f, 0f, -1.55f };
        // de la rive de l'esprit vers les leviers, de gauche à droite : un seul chemin sûr en zigzag (0 → 3 → 4 → 7)
        static readonly bool[] FordFragile = { false, true, true, false, false, true, true, false, true };

        static PuzzleZone Gue()
        {
            var z = Zone<GueInvisible>("Gue", 5, "Le gué invisible",
                "La passerelle est tombée : le prisme de Caléane fait surgir le gué, Caléa repère les pierres fragiles, on traverse un par un.");
            z.transform.position = W(63.5f, 0f);
            z.checkpoint = Spawns("Palier5", gameplay, WG(59.2f, -2.4f), WG(59.2f, -0.8f), WG(59.2f, 0.8f), WG(59.2f, 2.4f));
            z.startEdge = Empty("Bord_Du_Gue", z.transform, WG(60.9f, 0f)).transform;
            z.revealStand = Empty("Place_Revelation", z.transform, WG(60.3f, 1.6f)).transform;
            z.columns = FordColumns.Length;
            var stone = Mat("M1_Pierre_Gue", new Color(0.45f, 0.47f, 0.42f));
            var runeMat = Niveau03Builder.Glow("M1_Rune_Gue", new Color(0.66f, 0.38f, 0.98f), 1.6f);
            var runeMesh = SaveMesh(ProceduralMeshes.Ring(0.62f, 0.8f, 6), "Rune_Gue_M1");
            var crackMat = ChameleoSetup.SaveMaterial("M1_Fissure_Gue", CollapsingTile.CrackRest, 0.1f, true);
            crackMat.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(crackMat);
            z.stones = new FordStone[FordRows.Length * FordColumns.Length];
            for (int i = 0; i < z.stones.Length; i++)
            {
                int r = i / FordColumns.Length, c = i % FordColumns.Length;
                z.stones[i] = FordStoneAt($"Pierre_{r + 1}_{"GCD"[c]}", z.transform, W(FordRows[r], FordColumns[c]), FordFragile[i], stone, runeMat, runeMesh, crackMat, i);
            }
            Exit(z, 66.6f, WG(68.2f, 0f));

            var focus = Empty("Centre_Du_Gue", z.transform, W(63.5f, 0f, 0.5f)).transform;
            var teaser = Empty("Teaser_5", z.transform, focus.position).AddComponent<TrialTeaser>();
            teaser.zone = z;
            teaser.style = TrialTeaser.Style.Fissures;
            teaser.featured = CharacterId.Calea;
            teaser.title = "Le gué invisible";
            teaser.line = "La passerelle est tombée : le prisme de Caléane fait surgir un gué invisible, la vigilance de Caléa montre les pierres qui cèdent.";
            teaser.focus = focus;
            Debug.Log($"NIVEAU01_GUE {z.stones.Length} pierres, {FordFragile.Count(f => f)} fragiles, de {W(FordRows[0], 0f)} à {W(FordRows[FordRows.Length - 1], 0f)}");
            return z;
        }

        /// <summary>Pilier de pierre du gué : le dessus au niveau des rives, une rune hexagonale gravée, des fissures s'il est fragile.
        /// Collider et rendu coupés à la construction : la pierre dort au fond de la gorge et n'entre pas dans le NavMesh.</summary>
        static FordStone FordStoneAt(string name, Transform parent, Vector3 top, bool fragile, Material stone, Material runeMat, Mesh runeMesh, Material crackMat, int seed)
        {
            const float Size = 1.4f, Depth = 7f;
            var s = Empty(name, parent, top).AddComponent<FordStone>();
            s.fragile = fragile;
            s.size = new Vector2(Size, Size);
            var body = Prim(PrimitiveType.Cube, "Pilier", s.transform, top + Vector3.down * (Depth * 0.5f), new Vector3(Size, Depth, Size), stone, ground, true,
                            Quaternion.Euler(0f, seed * 7f % 9f - 4f, 0f));
            s.slab = body.transform;
            s.solid = body.GetComponent<Collider>();
            var rune = Niveau03Builder.MeshAt("Rune", body.transform, runeMesh, runeMat, top + Vector3.up * 0.012f, new Vector3(1.05f, 0.01f, 1.05f));
            rune.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            s.rune = rune.GetComponent<Renderer>();
            if (fragile)
            {
                var cracks = SalleTemoinMeshes.Show("Fissures", body.transform, SalleTemoinMeshes.Cracks(seed + 3, Size * 0.45f), crackMat,
                                                    top + Vector3.up * 0.02f, Quaternion.identity, Vector3.one);
                cracks.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                s.cracks = cracks.GetComponent<MeshRenderer>();
            }
            s.solid.enabled = false;
            foreach (var r in body.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            return s;
        }

        /// <summary>
        /// La passerelle du ruisseau s'est effondrée : la pièce Blender (conservée) pend dans la gorge depuis la rive des leviers,
        /// sa collision est retirée. C'est le gué invisible qui remplace le passage.
        /// </summary>
        static void CollapseFootbridge(GameObject env)
        {
            var deck = env.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Z3_Passerelle");
            if (deck) deck.RotateAround(W(66.3f, 0f, 0.1f), Vector3.right, -62f);
            int lowered = 0;
            foreach (var r in env.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.StartsWith("FOR_Colonne")) continue;
                var b = r.bounds;
                if (b.center.z < 60.8f || b.center.z > 66.2f || Mathf.Abs(b.center.x) > 6f || b.max.y < -1.6f) continue;
                r.transform.position += Vector3.down * 2.4f;              // colonnes sans collision : leur sommet ne doit pas passer pour un gué
                lowered++;
            }
            var col = C("COL_Z3_Passerelle");
            if (col) col.gameObject.SetActive(false);
            Debug.Log($"NIVEAU01_PASSERELLE effondrée : décor {(deck ? "incliné dans la gorge" : "absent")}, collision {(col ? "retirée" : "absente")}, {lowered} colonnes descendues dans la gorge");
        }

        // ------------------------------------------------------------------ serpents gardiens des éclats (décembre 2026)

        enum SnakeRole { Camoufle, Embuscade, Gardien, Chasseur }

        /// <summary>
        /// Quatre serpents aux comportements différents, chacun avec un rôle : ils gardent les éclats de couleur cachés (recoins hors
        /// du chemin obligatoire, la progression n'en dépend pas). Camouflé : invisible, il balaie l'abord de l'éclat (Caléa le repère,
        /// Caléane le révèle). Embuscade : invisible, tapi tout près, il bondit très vite mais renonce vite. Gardien : visible, il
        /// regarde l'éclat en balayant large (Caléo l'assomme, le dôme de Caléon repousse son attaque). Chasseur : il fait sa ronde
        /// autour de l'éclat et poursuit plus longtemps. Caléa ralentit leur repérage de toute l'équipe.
        /// </summary>
        static void PlaceSnakes()
        {
            var shards = Object.FindObjectsByType<ColorShard>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(s => s.transform.position.z).ToArray();
            if (shards.Length == 0) { Debug.LogWarning("NIVEAU01_SERPENTS aucun éclat à garder"); return; }
            var root = new GameObject("Serpents_Gardiens").transform;
            var roles = new[] { SnakeRole.Camoufle, SnakeRole.Embuscade, SnakeRole.Gardien, SnakeRole.Chasseur };
            int placed = 0;
            for (int i = 0; i < roles.Length; i++)
                if (Guard(root, shards[i % shards.Length].transform.position, roles[i], i)) placed++;
            Debug.Log($"NIVEAU01_SERPENTS {placed} serpents pour {shards.Length} éclats");
        }

        static bool Guard(Transform root, Vector3 shard, SnakeRole role, int seed)
        {
            float radius = role == SnakeRole.Embuscade ? 1.8f : role == SnakeRole.Chasseur ? 3.6f : 2.6f;
            if (!FindSnakeSpot(shard, radius, seed * 3, out var spot)) { Debug.LogWarning($"NIVEAU01_SERPENTS pas de place pour le serpent {role} près de {shard}"); return false; }
            Vector3 look = shard - spot;
            look.y = 0f;
            float yaw = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look).eulerAngles.y : 0f;
            bool hidden = role == SnakeRole.Camoufle || role == SnakeRole.Embuscade;
            var s = Snake(root, spot, yaw, hidden, x => Tune(x, role));
            if (!s) return false;
            s.name = "Serpent_" + role;
            s.transform.position = spot;                                   // posé sur le NavMesh (le rayon vers le sol peut toucher un feuillage)
            if (role == SnakeRole.Chasseur)
            {
                var pts = new List<Transform>();
                for (int k = 0; k < 3; k++)
                    if (FindSnakeSpot(shard, radius, seed * 3 + 2 + k * 3, out var p)) pts.Add(Empty($"Ronde_{k + 1}", root, p).transform);
                s.patrol = pts.ToArray();
            }
            Debug.Log($"NIVEAU01_SERPENT {role} en {spot} (éclat {shard}) caché={hidden}");
            return true;
        }

        static void Tune(Level02.SnakeSentinel s, SnakeRole role)
        {
            switch (role)
            {
                case SnakeRole.Camoufle: s.viewDistance = 6f; s.viewAngle = 70f; s.sweepAngle = 90f; s.detectTime = 0.35f; break;
                case SnakeRole.Embuscade: s.viewDistance = 3.5f; s.viewAngle = 150f; s.sweepAngle = 40f; s.detectTime = 0.12f; s.chaseSpeed = 6.5f; s.chaseDuration = 1.1f; s.leash = 4f; break;
                case SnakeRole.Gardien: s.viewDistance = 6.5f; s.viewAngle = 80f; s.sweepAngle = 140f; s.sweepPeriod = 5f; s.leash = 5f; s.hearsNoise = true; break;
                case SnakeRole.Chasseur: s.viewDistance = 6f; s.patrolSpeed = 1.6f; s.chaseSpeed = 4.4f; s.chaseDuration = 3.8f; s.leash = 10f; break;
            }
        }

        /// <summary>Place libre sur le NavMesh, à cette distance de l'éclat et à sa hauteur (8 directions, en partant de <paramref name="start"/>).</summary>
        static bool FindSnakeSpot(Vector3 shard, float radius, int start, out Vector3 spot)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = (start + k) * 45f * Mathf.Deg2Rad;
                var p = shard + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                if (!NavMesh.SamplePosition(p, out var hit, 0.6f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - shard.y) > 0.8f) continue;
                spot = hit.position;
                return true;
            }
            spot = shard;
            return false;
        }
    }
}
