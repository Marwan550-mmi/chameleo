using System.Collections.Generic;
using System.Linq;
using Chameleo.Level02;
using Chameleo.SalleTemoin;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;
using static Chameleo.EditorTools.SalleTemoinMeshes;
using Object = UnityEngine.Object;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Salle témoin « La clairière du gardien » : une séquence de jeu complète, hors campagne, qui sert de modèle d'exigence aux maps.
    /// 1. Le pont fragile (piège + Vigilance de Caléa) ; 2. La clairière du serpent (ennemi : hautes herbes, camouflage, diversion par
    /// la Force de Caléo sur une souche creuse, bouclier de Caléon) ; 3. La porte aux symboles (énigme : Révélation de Caléane + Force
    /// de Caléo) ; 4. Le cœur de la clairière (finale de l'arc-en-ciel). La progression suit +Z ; le sol est à y = 0.
    /// </summary>
    public static class SalleTemoinBuilder
    {
        public const string SceneName = "Salle_Temoin";
        public const string ScenePath = ChameleoSetup.ScenesDir + "/" + SceneName + ".unity";
        const string GenDir = ChameleoSetup.Root + "/Art/SalleTemoin/Genere";

        const float HalfWidth = 7.5f, Pitch = 1.9f, TileSize = 1.8f, BridgeStart = 3.6f;
        const int Columns = 3, Rows = 4;
        /// <summary>Dalles fragiles, rangée par rangée depuis le départ (gauche, centre, droite) : un seul chemin sûr, en zigzag.</summary>
        static readonly bool[] Fragile = { false, true, false, false, true, true, false, false, true, true, false, true };
        static float BridgeEnd => BridgeStart + Rows * Pitch + 0.1f;

        static readonly Color Orange = new Color(1f, 0.55f, 0.15f), Bleu = new Color(0.25f, 0.55f, 1f), Vert = new Color(0.3f, 0.85f, 0.35f),
                              Violet = new Color(0.7f, 0.42f, 1f);
        static readonly Color[] SymbolColors = { new Color(0.45f, 0.95f, 0.35f), new Color(0.35f, 0.7f, 1f), new Color(1f, 0.8f, 0.25f), new Color(0.8f, 0.6f, 1f) };
        static Material grass, rock, stone, slab, dirt, bark, leaves, wood, hollow;

        [MenuItem("Chaméléo/8. Construire la salle témoin")]
        public static void Build()
        {
            ground = LayerMask.NameToLayer(Layers.GroundName);
            gameplayLayer = LayerMask.NameToLayer(Layers.GameplayName);
            water = LayerMask.NameToLayer(Layers.WaterName);
            genDir = GenDir;
            ChameleoSetup.EnsureFolder(GenDir);
            SalleTemoinMeshes.Reset();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            level = new GameObject(SceneName).transform;
            var decor = new GameObject("Decor").transform;
            decor.SetParent(level);
            Materials();
            Terrain(decor);
            Physics.SyncTransforms();
            Lighting();
            var rig = SetupCamera(decor);
            rig.offset = new Vector3(0f, 14f, -11.5f);
            AddAmbience(rig, AmbientParticles.Preset.Pollen);
            gameplay = new GameObject("Gameplay").transform;
            gameplay.SetParent(level);
            Niveau03Builder.crystalMesh = SaveMesh(Niveau03Builder.CrystalMesh(), "Cristal_Prisme_Salle");

            var zones = new List<PuzzleZone> { Pont(), Clairiere(), Porte(), Coeur() };
            var chasm = Empty("Vide_Gouffre", gameplay, new Vector3(0f, -5f, (BridgeStart + BridgeEnd) * 0.5f)).AddComponent<VoidVolume>();
            chasm.size = new Vector3(HalfWidth * 2f + 4f, 4f, BridgeEnd - BridgeStart + 0.4f);
            var below = Empty("Vide_Sous_La_Salle", gameplay, new Vector3(0f, -16f, 28f)).AddComponent<VoidVolume>();
            below.size = new Vector3(80f, 4f, 120f);
            var director = new GameObject("LevelDirector").AddComponent<LevelDirector>();
            director.levelTitle = MapCatalog.Salle.title;
            director.nextScene = MapCatalog.Home;
            director.zones = zones.ToArray();
            director.coopSpread = 9f;
            director.startSpawn = Spawns("Depart", gameplay, Row(-5f));
            director.ambience = Ambience.Forest;
            new GameObject("HUD").AddComponent<HUD>();
            TrailSignsBuilder.Place(director.zones);
            BakeNavMesh(director.zones);
            SecretsBuilder.Place(director.zones);
            Niveau04Builder.SnapPointsToNavMesh();
            Niveau04Builder.EnsureReachable((RainbowFinale)zones[zones.Count - 1]);
            EditorSceneManager.SaveScene(scene, ScenePath);
            SaveNavMesh("NavMesh_Salle_Temoin");
            Captures(rig, zones, "salle", new Vector3(24f, 40f, -8f), new Vector3(0f, 0f, 27f));
            EditorSceneManager.SaveScene(scene, ScenePath);
            ChameleoSetup.ConfigureBuildSettings();
            Debug.Log("SALLE_TEMOIN_BUILD_DONE");
        }

        static Vector3[] Row(float z, float y = 0f) => new[] { new Vector3(-3f, y, z), new Vector3(-1f, y, z), new Vector3(1f, y, z), new Vector3(3f, y, z) };

        // ------------------------------------------------------------------ matériaux, terrain, lumière

        static void Materials()
        {
            grass = ChameleoSetup.SaveMaterial("M_Herbe_Salle", new Color(0.42f, 0.6f, 0.3f), 0.12f);
            rock = ChameleoSetup.SaveMaterial("M_Roche_Salle", new Color(0.52f, 0.5f, 0.47f), 0.12f);
            stone = ChameleoSetup.SaveMaterial("M_Pierre_Salle", new Color(0.66f, 0.63f, 0.58f), 0.18f);
            slab = ChameleoSetup.SaveMaterial("M_Dalle_Salle", new Color(0.62f, 0.6f, 0.56f), 0.2f);
            dirt = ChameleoSetup.SaveMaterial("M_Sentier_Salle", new Color(0.55f, 0.45f, 0.34f), 0.1f);
            bark = ChameleoSetup.SaveMaterial("M_Tronc_Salle", new Color(0.42f, 0.32f, 0.24f), 0.1f);
            leaves = ChameleoSetup.SaveMaterial("M_Feuillage_Salle", new Color(0.33f, 0.55f, 0.26f), 0.15f);
            wood = ChameleoSetup.SaveMaterial("M_Souche_Salle", new Color(0.5f, 0.38f, 0.26f), 0.12f);
            hollow = ChameleoSetup.SaveMaterial("M_Salle_Creux", new Color(0.07f, 0.05f, 0.04f), 0.05f);
            GraphicsBuilder.Surfaces(new[] { grass, rock, stone, slab, dirt, bark, leaves, wood });
            bark.SetTextureScale("_BaseMap", new Vector2(1.5f, 4f));          // primitives : UV 0..1, pas en mètres
            leaves.SetTextureScale("_BaseMap", new Vector2(3f, 2f));
            wood.SetTextureScale("_BaseMap", new Vector2(2f, 1f));
            foreach (var m in new[] { bark, leaves, wood }) EditorUtility.SetDirty(m);
        }

        static void Terrain(Transform decor)
        {
            float far = 66f, back = -10f;
            WorldBox("Sol_Depart", decor, new Vector3(0f, -6f, (back + BridgeStart) * 0.5f), new Vector3(HalfWidth * 2f, 12f, BridgeStart - back), grass, ground);
            WorldBox("Sol_Clairiere", decor, new Vector3(0f, -6f, (BridgeEnd + far) * 0.5f), new Vector3(HalfWidth * 2f, 12f, far - BridgeEnd), grass, ground);
            Chasm(decor);
            WorldBox("Fond_Gouffre", decor, new Vector3(0f, -13f, (BridgeStart + BridgeEnd) * 0.5f), new Vector3(HalfWidth * 2f + 4f, 1f, BridgeEnd - BridgeStart), hollow, 0, false);
            WorldBox("Sentier_Depart", decor, new Vector3(0f, 0.01f, -2f), new Vector3(2.6f, 0.02f, 10f), dirt, 0, false);
            WorldBox("Sentier_Porte", decor, new Vector3(0f, 0.01f, 36f), new Vector3(2.6f, 0.02f, 10f), dirt, 0, false);
            var rng = new System.Random(11);
            for (int side = -1; side <= 1; side += 2) Cliffs(decor, side, back, far, rng);
            WorldBox("Falaise_Arriere", decor, new Vector3(0f, 2.5f, back - 0.8f), new Vector3(HalfWidth * 2f + 3.2f, 5f, 1.6f), rock, ground);
            WorldBox("Falaise_Fond", decor, new Vector3(0f, 3.5f, far + 0.8f), new Vector3(HalfWidth * 2f + 3.2f, 7f, 1.6f), rock, ground);
            for (int i = 0; i < 26; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f, z = back + 2f + i * 2.6f + (float)rng.NextDouble();
                Tree($"Arbre_{i}", decor, new Vector3(side * (HalfWidth + 3.2f + (float)rng.NextDouble() * 2.5f), 0f, z), 7f + (float)rng.NextDouble() * 4f, bark, leaves, rng);
            }
            foreach (Transform t in decor) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }

        /// <summary>Gouffre sous le pont : parois rocheuses (pas des flancs d'herbe) et voile de brume qui donne la profondeur.</summary>
        static void Chasm(Transform decor)
        {
            float length = BridgeEnd - BridgeStart, mid = (BridgeStart + BridgeEnd) * 0.5f;
            WorldBox("Paroi_Gouffre_Sud", decor, new Vector3(0f, -6.05f, BridgeStart - 0.25f), new Vector3(HalfWidth * 2f, 11.9f, 0.6f), rock, 0, false);
            WorldBox("Paroi_Gouffre_Nord", decor, new Vector3(0f, -6.05f, BridgeEnd + 0.25f), new Vector3(HalfWidth * 2f, 11.9f, 0.6f), rock, 0, false);
            for (int side = -1; side <= 1; side += 2)
                WorldBox(side < 0 ? "Paroi_Gouffre_Ouest" : "Paroi_Gouffre_Est", decor, new Vector3(side * (HalfWidth + 0.3f), -6.05f, mid), new Vector3(0.6f, 11.9f, length + 1.2f), rock, 0, false);
            // Un vide doit se lire comme un vide : fond presque noir tout en bas, voile sombre à mi-hauteur (jamais clair : un voile
            // clair ressemblerait à une vitre sur laquelle on pourrait marcher).
            var abyss = ChameleoSetup.SaveMaterial("M_Salle_Fond_Gouffre", new Color(0.025f, 0.04f, 0.045f), 0f, false);
            WorldBox("Fond_Gouffre", decor, new Vector3(0f, -11.8f, mid), new Vector3(HalfWidth * 2f, 0.2f, length), abyss, 0, false);
            var mist = ChameleoSetup.SaveMaterial("M_Salle_Brume_Gouffre", new Color(0.04f, 0.08f, 0.09f, 0.62f), 0f, true);
            var veil = WorldBox("Brume_Gouffre", decor, new Vector3(0f, -4.2f, mid), new Vector3(HalfWidth * 2f, 0.02f, length), mist, 0, false);
            veil.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Falaises latérales : blocs de hauteurs variées, un peu tournés, qui ferment la salle sans faire de mur droit.</summary>
        static void Cliffs(Transform decor, int side, float from, float to, System.Random rng)
        {
            int n = 0;
            for (float z = from; z < to; z += 5f, n++)
            {
                float h = 4.5f + (float)rng.NextDouble() * 2.5f, x = side * (HalfWidth + 0.8f + (float)rng.NextDouble() * 0.3f);
                var rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 8f - 4f, side * ((float)rng.NextDouble() * 3f));
                WorldBox($"Falaise_{(side < 0 ? "G" : "D")}_{n}", decor, new Vector3(x, h * 0.5f - 0.5f, z + 2.5f), new Vector3(1.8f, h + 1f, 5.6f), rock, ground, true, rot);
                WorldBox($"Ground_Falaise_{(side < 0 ? "G" : "D")}_{n}", decor, new Vector3(x + side * 1.4f, -6f, z + 2.5f), new Vector3(2.4f, 12f, 5.4f), rock, ground);
            }
        }

        static void Lighting()
        {
            var sun = ChameleoSetup.CreateSun(new Vector3(44f, -28f, 0f), 1.55f);
            sun.color = new Color(1f, 0.92f, 0.78f);
            sun.transform.SetParent(level);
            var fill = new GameObject("Ciel", typeof(Light)).GetComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.6f, 0.75f, 1f);
            fill.intensity = 0.3f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(30f, 150f, 0f);
            fill.transform.SetParent(level);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.7f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.5f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.21f, 0.14f);
            GraphicsBuilder.Fog(new Color(0.72f, 0.85f, 0.8f), 0.006f);
            string skyPath = GenDir + "/Ciel_Salle.mat";
            AssetDatabase.DeleteAsset(skyPath);
            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetColor("_SkyTint", new Color(0.5f, 0.74f, 0.84f));
            sky.SetColor("_GroundColor", new Color(0.36f, 0.48f, 0.38f));
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetFloat("_Exposure", 1.18f);
            AssetDatabase.CreateAsset(sky, skyPath);
            RenderSettings.skybox = sky;
            var volume = new GameObject("PostTraitement", typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetParent(level);
            volume.isGlobal = true;
            volume.sharedProfile = Profile("PP_Salle", 0.75f, 16f, 4f, 0.22f, 6f);
            GraphicsBuilder.Atmosphere(volume.sharedProfile, GraphicsBuilder.Forest);
            var colors = new GameObject("PostTraitement_Couleurs", typeof(Volume)).GetComponent<Volume>();
            colors.transform.SetParent(level);
            colors.isGlobal = true;
            colors.priority = 1f;
            colors.weight = 0f;
            colors.sharedProfile = Profile("PP_Salle_Finale", 1.1f, 14f, 38f, 0.1f);
        }

        static T Zone<T>(string name, int index, string title, string objective, Vector3 focus, float spawnZ) where T : PuzzleZone
        {
            var z = Niveau02Builder.Zone<T>(name, index, title, objective);
            z.transform.position = focus;
            z.checkpoint = Spawns("Palier" + index, z.transform, Row(spawnZ));
            return z;
        }

        static void Exit(PuzzleZone z, float lineZ, float gatherZ)
        {
            z.exitLine = Line("Sortie", z.transform, new Vector3(0f, 0f, lineZ), Vector3.forward);
            z.exitPoint = Empty("Rassemblement", z.transform, new Vector3(0f, 0f, gatherZ)).transform;
        }

        // ------------------------------------------------------------------ palier 1 : le pont fragile

        static PuzzleZone Pont()
        {
            var z = Zone<SallePontFragile>("PontFragile", 1, "Le pont fragile",
                "Certaines dalles cèdent sous le poids. Repérez-les, puis traversez tous le pont.", new Vector3(0f, 0f, 7.5f), 0f);
            z.startEdge = Empty("Bord_Du_Pont", z.transform, new Vector3(0f, 0f, BridgeStart - 0.5f)).transform;
            z.columns = Columns;
            var crackMat = ChameleoSetup.SaveMaterial("M_Salle_Fissure", CollapsingTile.CrackRest, 0.1f, true);
            crackMat.EnableKeyword("_EMISSION");
            z.tiles = new CollapsingTile[Columns * Rows];
            for (int i = 0; i < z.tiles.Length; i++)
            {
                int r = i / Columns, c = i % Columns;
                var pos = new Vector3((c - 1) * Pitch, 0f, BridgeStart + 0.1f + TileSize * 0.5f + r * Pitch);
                z.tiles[i] = Tile($"Dalle_{r + 1}_{"GCD"[c]}", z.transform, pos, Fragile[i], crackMat, i);
            }
            for (int side = -1; side <= 1; side += 2)
                WorldBox(side < 0 ? "Pilier_Gauche" : "Pilier_Droit", z.transform, new Vector3(side * 3.6f, 0.6f, BridgeStart - 0.4f), new Vector3(0.6f, 1.2f, 0.6f), stone, ground);
            Exit(z, BridgeEnd + 0.9f, BridgeEnd + 2.8f);
            return z;
        }

        static CollapsingTile Tile(string name, Transform parent, Vector3 pos, bool fragile, Material crackMat, int seed)
        {
            var tile = Empty(name, parent, pos).AddComponent<CollapsingTile>();
            tile.fragile = fragile;
            tile.size = new Vector2(TileSize, TileSize);
            var body = WorldBox("Pierre", tile.transform, pos + Vector3.down * 0.2f, new Vector3(TileSize, 0.4f, TileSize), slab, ground);
            tile.slab = body.transform;
            tile.solid = body.GetComponent<Collider>();
            if (!fragile) return tile;
            var cracks = Show("Fissures", body.transform, Cracks(seed, TileSize * 0.45f), crackMat, pos + Vector3.up * 0.012f, Quaternion.identity, Vector3.one);
            cracks.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            tile.cracks = cracks.GetComponent<MeshRenderer>();
            return tile;
        }

        // ------------------------------------------------------------------ palier 2 : la clairière du serpent

        static PuzzleZone Clairiere()
        {
            float start = BridgeEnd + 1.6f;
            var z = Zone<SalleClairiere>("Clairiere", 2, "La clairière du serpent",
                "Traversez la clairière sans vous faire voir : hautes herbes, camouflage, ou une diversion.", new Vector3(0f, 0f, start), start + 0.4f);
            z.coopSpreadBonus = 4f;                                    // l'un fait diversion pendant que les autres passent
            var tuftMat = ChameleoSetup.SaveMaterial("M_Salle_HauteHerbe", new Color(0.36f, 0.58f, 0.22f), 0.2f);
            tuftMat.SetFloat("_Cull", (float)CullMode.Off);
            tuftMat.doubleSidedGI = true;
            EditorUtility.SetDirty(tuftMat);
            z.covers = new[] { Tuft("Herbes_1", z.transform, new Vector3(-4.5f, 0f, 16.8f), tuftMat, 1),
                               Tuft("Herbes_2", z.transform, new Vector3(-5.4f, 0f, 21.8f), tuftMat, 2),
                               Tuft("Herbes_3", z.transform, new Vector3(-2.9f, 0f, 28.2f), tuftMat, 3) };
            Tuft("Herbes_Milieu", z.transform, new Vector3(2.6f, 0f, 21.5f), tuftMat, 4);
            Tuft("Herbes_Souche", z.transform, new Vector3(5f, 0f, 17.2f), tuftMat, 5);
            z.lureSpot = Empty("Place_Caleo_Souche", z.transform, new Vector3(5.2f, 0f, 17.6f)).transform;
            z.stump = Stump(z.transform, new Vector3(6.3f, 0f, 18.6f));
            z.snake = Snake(z.transform, new Vector3(-4f, 0f, 26.5f), 90f, false);
            z.snake.patrol = new[] { Empty("Ronde_Ouest", z.transform, new Vector3(-4f, 0f, 26.5f)).transform,
                                     Empty("Ronde_Est", z.transform, new Vector3(4f, 0f, 26.5f)).transform };
            z.snake.hearsNoise = true;
            for (int side = -1; side <= 1; side += 2)
                WorldBox(side < 0 ? "Muret_Ouest" : "Muret_Est", z.transform, new Vector3(side * 4.55f, 1.4f, 31f), new Vector3(5.9f, 2.8f, 1.2f), rock, ground);
            Exit(z, 31.8f, 33.8f);
            return z;
        }

        static TallGrass Tuft(string name, Transform parent, Vector3 pos, Material mat, int seed)
        {
            var g = Empty(name, parent, pos).AddComponent<TallGrass>();
            var r = Show("Touffe", g.transform, GrassTuft(seed, 1.25f, 72), mat, pos, Quaternion.identity, Vector3.one).GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.On;
            return g;
        }

        static HollowStump Stump(Transform parent, Vector3 pos)
        {
            var s = Empty("Souche_Creuse", parent, pos).AddComponent<HollowStump>();
            var body = Prim(PrimitiveType.Cylinder, "Tronc", s.transform, pos + Vector3.up * 0.55f, new Vector3(1.1f, 0.55f, 1.1f), wood, ground, true);
            s.body = body.GetComponent<Collider>();
            s.top = Prim(PrimitiveType.Cylinder, "Creux", s.transform, pos + Vector3.up * 1.11f, new Vector3(0.85f, 0.02f, 0.85f), hollow, 0, false).transform;
            for (int i = 0; i < 4; i++)
            {
                var rot = Quaternion.Euler(0f, i * 90f + 20f, 0f);
                Prim(PrimitiveType.Cube, "Racine_" + i, s.transform, pos + rot * new Vector3(0f, 0.12f, 0.75f), new Vector3(0.22f, 0.24f, 0.6f), wood, 0, false, rot * Quaternion.Euler(-14f, 0f, 0f));
            }
            return s;
        }

        // ------------------------------------------------------------------ palier 3 : la porte aux symboles

        static readonly float[] PlateAngles = { 200f, 140f, 40f, -20f };
        static readonly Vector3 PlateCentre = new Vector3(0f, 0f, 38.6f);
        const float PlateRadius = 4.2f, DoorZ = 44.6f;
        const int CagedSymbol = 2;

        static PuzzleZone Porte()
        {
            var z = Zone<SallePorteSymboles>("PorteSymboles", 3, "La porte aux symboles",
                "L'ordre des symboles est gravé sur la porte, invisible. Révélez-le, puis marchez sur les plaques dans cet ordre.", PlateCentre, 33f);
            z.waitSpot = Empty("Attente", z.transform, new Vector3(0f, 0f, 34.6f)).transform;
            z.revealSpot = Empty("Place_Caleane", z.transform, new Vector3(0f, 0f, 40.2f)).transform;
            var door = Door(z.transform);
            door.cagedPlate = CagedSymbol;
            var ringMesh = SaveMesh(Torus(0.95f, 0.06f), "Anneau_Plaque_Salle");
            var ringMat = Niveau03Builder.Glow("M_Salle_Anneau", Color.white, 1f);
            for (int s = 0; s < SymbolDoor.Symbols; s++)
            {
                float a = PlateAngles[s] * Mathf.Deg2Rad;
                var pos = PlateCentre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * PlateRadius;
                door.plates[s] = Plate($"Plaque_{SymbolDoor.SymbolNames[s]}", z.transform, pos, s);
                door.plateRings[s] = Show("Anneau", door.plates[s].transform, ringMesh, ringMat, pos + Vector3.up * 0.07f, Quaternion.Euler(90f, 0f, 0f), Vector3.one).GetComponent<MeshRenderer>();
            }
            z.door = door;
            z.cage = Cage(z.transform, door.plates[CagedSymbol].transform.position);
            Niveau03Builder.PointLight("Lueur_Porte", z.transform, new Vector3(0f, 3.6f, DoorZ - 2.2f), new Color(1f, 0.82f, 0.55f), 1.4f, 10f);
            Exit(z, DoorZ + 0.9f, DoorZ + 3f);
            return z;
        }

        static SymbolDoor Door(Transform parent)
        {
            var door = Empty("Porte_Symboles", parent, new Vector3(0f, 0f, DoorZ)).AddComponent<SymbolDoor>();
            door.symbolColors = SymbolColors.ToArray();
            for (int side = -1; side <= 1; side += 2)
            {
                WorldBox(side < 0 ? "Mur_Porte_Ouest" : "Mur_Porte_Est", parent, new Vector3(side * 4.75f, 2.5f, DoorZ), new Vector3(5.5f, 5f, 1f), rock, ground);
                WorldBox(side < 0 ? "Montant_Ouest" : "Montant_Est", parent, new Vector3(side * 1.95f, 2.4f, DoorZ), new Vector3(0.5f, 4.8f, 1.3f), stone, ground);
            }
            WorldBox("Linteau", parent, new Vector3(0f, 4.95f, DoorZ), new Vector3(4.6f, 0.7f, 1.4f), stone, ground);
            var panel = WorldBox("Battant", door.transform, new Vector3(0f, 2.1f, DoorZ), new Vector3(3.4f, 4.2f, 0.6f), stone, gameplayLayer);
            door.panel = panel.transform;
            door.panelCollider = panel.GetComponent<Collider>();
            var obstacle = panel.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = new Vector3(3.4f, 4.2f, 0.6f);
            obstacle.carving = true;
            door.obstacle = obstacle;
            var glyphMat = Niveau03Builder.Glow("M_Salle_Glyphe", Color.white, 1f);
            glyphMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            for (int step = 0; step < SymbolDoor.Steps; step++)
            {
                var slot = new Vector3((step - 1) * 1.05f, 2.75f, DoorZ - 0.31f);
                WorldBox($"Cartouche_{step + 1}", panel.transform, slot + Vector3.forward * 0.005f, new Vector3(0.86f, 0.86f, 0.02f), hollow, 0, false);
                for (int s = 0; s < SymbolDoor.Symbols; s++)
                    door.glyphs[step * SymbolDoor.Symbols + s] = Show($"Glyphe_{step + 1}_{SymbolDoor.SymbolNames[s]}", panel.transform, Symbol(s), glyphMat,
                        slot - Vector3.forward * 0.01f, Quaternion.identity, Vector3.one * 0.7f).GetComponent<MeshRenderer>();
            }
            return door;
        }

        static PressurePlate Plate(string name, Transform parent, Vector3 pos, int symbol)
        {
            var plate = Empty(name, parent, pos).AddComponent<PressurePlate>();
            plate.size = new Vector2(1.6f, 1.6f);
            plate.activeColor = SymbolColors[symbol];
            Prim(PrimitiveType.Cylinder, "Socle", plate.transform, pos + Vector3.up * 0.04f, new Vector3(1.8f, 0.04f, 1.8f), slab, 0, false);
            var top = Prim(PrimitiveType.Cylinder, "Dessus", plate.transform, pos + Vector3.up * 0.09f, new Vector3(1.4f, 0.02f, 1.4f),
                           Niveau03Builder.Glow($"M_Salle_Plaque_{symbol}", SymbolColors[symbol] * 0.35f, 0.25f), 0, false);
            plate.plateTop = top.transform;
            plate.glow = top.GetComponent<Renderer>();
            Show("Symbole", plate.transform, Symbol(symbol), Niveau03Builder.Glow($"M_Salle_Symbole_{symbol}", SymbolColors[symbol], 1.1f),
                 pos + Vector3.up * 0.115f, Quaternion.Euler(90f, 0f, 0f), Vector3.one * 0.95f);
            return plate;
        }

        static BreakableCrystal Cage(Transform parent, Vector3 pos)
        {
            var root = Empty("Cage_Cristal", parent, pos);
            root.layer = gameplayLayer;
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = 1.0f;
            capsule.height = 2.6f;
            capsule.center = Vector3.up * 1.3f;
            var blue = Niveau03Builder.Glow("M_Salle_Cage", new Color(0.45f, 0.8f, 1f), 1.1f, 0.85f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f, h = 1.7f + (i % 3) * 0.35f;
                var p = pos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.85f + Vector3.up * h * 0.5f;
                var rot = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))) * Quaternion.Euler(12f, 0f, 0f);
                Niveau03Builder.MeshAt($"Cristal_{i}", root.transform, Niveau03Builder.crystalMesh, blue, p, new Vector3(0.45f, h, 0.45f), rot, gameplayLayer);
            }
            var crystal = root.AddComponent<BreakableCrystal>();
            crystal.mainCollider = capsule;
            crystal.color = new Color(0.45f, 0.8f, 1f);
            Niveau03Builder.PointLight("Lueur_Cage", root.transform, pos + Vector3.up * 1.6f, new Color(0.45f, 0.8f, 1f), 1.2f, 4f);
            return crystal;
        }

        // ------------------------------------------------------------------ palier 4 : le cœur de la clairière

        static PuzzleZone Coeur()
        {
            var centre = new Vector3(0f, 0f, 55f);
            var z = Zone<RainbowFinale>("Coeur", 4, "Le cœur de la clairière",
                "Réunissez-vous autour du cœur de la clairière : chacun sur le socle de sa couleur.", centre, 48.6f);
            z.staging = RainbowFinale.Staging.Forest;
            Prim(PrimitiveType.Cylinder, "Piedestal", z.transform, centre + Vector3.up * 0.25f, new Vector3(1.6f, 0.25f, 1.6f), stone, ground, true);
            var heartMat = Niveau03Builder.Glow("M_Salle_Coeur", new Color(0.85f, 0.9f, 0.95f), 0.5f);
            var heart = Niveau03Builder.MeshAt("Coeur", z.transform, Niveau03Builder.crystalMesh, heartMat, centre + Vector3.up * 1.7f, new Vector3(1f, 2.2f, 1f));
            z.source = heart.transform;
            z.sourceRenderers = heart.GetComponentsInChildren<Renderer>();
            var colored = ChameleoSetup.SaveMaterial("M_Salle_Coeur_Colore", new Color(0.55f, 0.95f, 0.45f), 0.9f);
            colored.EnableKeyword("_EMISSION");
            colored.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // sinon URP retire la lueur (voir Niveau01Builder.KeepGlowing)
            colored.SetColor("_EmissionColor", new Color(0.9f, 1.2f, 0.6f) * 0.35f);
            z.coloredMaterial = colored;
            Color[] colors = { Orange, Bleu, Vert, Violet };
            string[] names = { "Orange", "Bleu", "Vert", "Violet" };
            float[] angles = { 225f, 315f, 135f, 45f };
            z.socles = new Transform[4];
            var lights = new List<Light>();
            for (int i = 0; i < 4; i++)
            {
                float a = angles[i] * Mathf.Deg2Rad;
                var p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3.4f;
                Prim(PrimitiveType.Cylinder, "Socle_" + names[i], z.transform, p + Vector3.up * 0.05f, new Vector3(1.3f, 0.05f, 1.3f),
                     Niveau03Builder.Glow("M_Salle_Socle_" + names[i], colors[i] * 0.6f, 0.5f), 0, false);
                z.socles[i] = Empty("Place_" + names[i], z.transform, p).transform;
                lights.Add(Niveau03Builder.PointLight("Lumiere_Finale_" + names[i], z.transform, p + Vector3.up * 2.4f, colors[i], 1.3f, 8f));
            }
            z.finaleLights = lights.ToArray();
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 4f;
                WorldBox("Menhir_" + i, z.transform, centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 6.4f + Vector3.up * 1.2f,
                    new Vector3(0.8f, 2.4f + (i % 3) * 0.5f, 0.6f), stone, ground, true, Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, (i % 2) * 4f - 2f));
            }
            z.rainbow = Rainbow(z.transform, centre + new Vector3(0f, -1f, 7f));
            z.rainbowRise = 7f;
            z.colorVolume = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.name == "PostTraitement_Couleurs");
            return z;
        }

        static Transform Rainbow(Transform parent, Vector3 pos)
        {
            var rainbow = new GameObject("Arc_En_Ciel", typeof(MeshFilter), typeof(MeshRenderer));
            rainbow.transform.SetParent(parent);
            rainbow.transform.position = pos;
            rainbow.GetComponent<MeshFilter>().sharedMesh = SaveMesh(ProceduralMeshes.Rainbow(8f, 1.8f, 64), "Arc_Salle");
            string path = GenDir + "/M_Salle_Arc.mat";
            AssetDatabase.DeleteAsset(path);
            var mat = new Material(MaterialLibrary.VertexColor(true));
            AssetDatabase.CreateAsset(mat, path);
            var r = rainbow.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return rainbow.transform;
        }
    }
}
