using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Chameleo.AR
{
    /// <summary>
    /// Écrans du mode AR : accueil, repère, arène, salon. L'écran suivant découle toujours de l'état (connexion, repère, arène, partie) :
    /// une coupure ou un recalage ramène au bon endroit sans cas particulier. Le HUD de combat est dans <see cref="CombatHud"/>.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        ARCombatManager combat;
        Canvas canvas;
        RectTransform safe, homeBack, home, align, arena, lobby;
        CombatHud hud;
        string message = "";

        TMP_InputField nameField, codeField, serverField;
        TextMeshProUGUI homeStatus, alignText, arenaText, arenaRadius, lobbyCode, lobbyBlock, lobbyRule, linkText;
        Image alignFill;
        Btn createBtn, joinBtn, placeBtn, readyBtn, startBtn, botAdd, botDel, redoBtn;
        readonly List<Btn> chars = new List<Btn>(), modes = new List<Btn>(), customs = new List<Btn>();
        RectTransform listRoot, customRoot;
        TextMeshProUGUI powerText;
        string listKey;
        float radius = 2.5f;
        bool wantRadius;
        Rect safeSeen;

        static readonly Vector2 C = Vector2.one * 0.5f, TL = new Vector2(0, 1), T = new Vector2(0.5f, 1), TR = Vector2.one, L = new Vector2(0, 0.5f), R = new Vector2(1, 0.5f), BL = Vector2.zero, B = new Vector2(0.5f, 0), BR = new Vector2(1, 0);

        public CombatHud Hud => hud;
        public string Screen { get; private set; } = "";

        public void Build(ARCombatManager c)
        {
            combat = c;
            canvas = new GameObject("Interface").AddComponent<Canvas>();
            if (c.Ar.Simulated) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = c.Ar.Camera; canvas.planeDistance = 0.3f; }
            else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;   // exigé par TextMesh Pro
            var scale = canvas.gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1920f, 1080f);
            scale.matchWidthOrHeight = 1f;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(transform);
            homeBack = Ui.Fill(canvas.transform, "Fond");                            // la caméra n'est pas encore allumée : fond plein
            Ui.Paint(homeBack, Ui.Jungle, null, true);
            Ui.Paint(Ui.Fill(homeBack, "Lisière"), Ui.A(Ui.Deep, 0.9f), Ui.Vignette);
            safe = Ui.Fill(canvas.transform, "Zone sûre");
            BuildHome();
            BuildAlign();
            BuildArena();
            BuildLobby();
            hud = gameObject.AddComponent<CombatHud>();
            hud.Build(combat, safe, canvas.transform);
            combat.Net.Lost += why => message = why;
            combat.Net.Refused += r => { if (r.a == "start") message = r.why; };
            combat.Net.Discover();
        }

        // ------------------------------------------------------------------ construction

        void BuildHome()
        {
            home = Ui.Fill(safe, "Accueil");
            Ui.Text(home, "Chaméléo AR", 118f, Ui.Cream, T, new Vector2(0, -70), new Vector2(1400, 150), TextAlignmentOptions.Center, true);
            Ui.Text(home, "Ta pièce devient l'arène", 40f, Ui.Sun, T, new Vector2(0, -205), new Vector2(1400, 60));
            for (int i = 0; i < 4; i++)
            {
                var p = Ui.Box(home, Cast.Names[i], C, new Vector2(-690 + (i > 1 ? 1150 + (i - 2) * 230 : i * 230), i % 2 == 0 ? 90 : 60), new Vector2(230, 300), C);
                var im = Ui.Paint(p, Color.white, Resources.Load<Sprite>("ChameleoAR/Idle_" + char.ToUpper(Cast.Keys[i][0]) + Cast.Keys[i].Substring(1)));
                im.preserveAspect = true;
                im.enabled = im.sprite;
            }
            nameField = Ui.Input(home, "Ton prénom", C, new Vector2(0, 110), new Vector2(420, 92), 14);
            nameField.text = PlayerPrefs.GetString("chameleo.ar.prenom", "");
            createBtn = Ui.Button(home, "Créer une partie", C, new Vector2(0, 0), new Vector2(420, 100), () => Enter(""), true, 38f);
            codeField = Ui.Input(home, "Code", B, new Vector2(-115, 300), new Vector2(190, 92), 4);
            codeField.onValidateInput = (s, i, ch) => char.IsLetterOrDigit(ch) ? char.ToUpperInvariant(ch) : '\0';
            joinBtn = Ui.Button(home, "Rejoindre", B, new Vector2(105, 300), new Vector2(210, 92), () => Enter(codeField.text), false, 32f);
            homeStatus = Ui.Text(home, "", 28f, Ui.PaperSoft, B, new Vector2(0, 222), new Vector2(1300, 60));
            serverField = Ui.Input(home, "Adresse du serveur (automatique sur le même Wi-Fi)", B, new Vector2(-105, 130), new Vector2(790, 80), 80);
            serverField.contentType = TMP_InputField.ContentType.Standard;
            serverField.onEndEdit.AddListener(v => combat.Net.SetServer(v));
            Ui.Button(home, "Chercher", B, new Vector2(415, 130), new Vector2(220, 80), () => { message = ""; combat.Net.Discover(); }, false, 28f);
            Ui.Text(home, "Joue dans un espace privé et dégagé. Reste sur place : viser suffit, courir ne sert à rien.", 26f, Ui.PaperSoft, B, new Vector2(0, 40), new Vector2(1500, 50));
        }

        void BuildAlign()
        {
            align = Ui.Fill(safe, "Repère");
            Banner(align, "Scanne le repère Chameleo", out alignText);
            var ring = Ui.Box(align, "Cadre", C, Vector2.zero, Vector2.one * 430f);
            Ui.Paint(ring, Ui.A(Ui.Cream, 0.35f), Ui.RingSprite);
            alignFill = Ui.Paint(Ui.Fill(ring, "Avancement"), Ui.Sun, Ui.RingSprite);
            alignFill.type = Image.Type.Filled;
            alignFill.fillMethod = Image.FillMethod.Radial360;
            alignFill.fillOrigin = (int)Image.Origin360.Top;
            Ui.Text(align, "Tous les joueurs scannent la même image : c'est elle qui met les téléphones d'accord.", 28f, Ui.Cream, B, new Vector2(0, 50), new Vector2(1300, 60));
            Ui.Button(align, "Quitter", BL, new Vector2(40, 40), new Vector2(200, 84), Quit, false, 28f);
        }

        void BuildArena()
        {
            arena = Ui.Fill(safe, "Arène");
            Banner(arena, "Relève la pièce", out arenaText);
            var bar = Ui.Box(arena, "Taille", B, new Vector2(0, 170), new Vector2(620, 96));
            Ui.Paint(bar, Ui.A(Ui.Deep, 0.85f), Ui.Round);
            arenaRadius = Ui.Text(bar, "", 34f, Ui.Cream, C, Vector2.zero, new Vector2(360, 80), TextAlignmentOptions.Center, true);
            Ui.Button(bar, "−", L, new Vector2(10, 0), new Vector2(100, 76), () => radius = Mathf.Max(1.5f, radius - 0.25f), false, 48f);
            Ui.Button(bar, "+", R, new Vector2(-10, 0), new Vector2(100, 76), () => radius = Mathf.Min(4f, radius + 0.25f), false, 48f);
            placeBtn = Ui.Button(arena, "Poser l'arène ici", B, new Vector2(0, 50), new Vector2(460, 100), PlaceArena, true, 36f);
            Ui.Button(arena, "Quitter", BL, new Vector2(40, 40), new Vector2(200, 84), Quit, false, 28f);
        }

        void Banner(RectTransform root, string title, out TextMeshProUGUI line)
        {
            var b = Ui.Box(root, "Consigne", T, new Vector2(0, -36), new Vector2(1060, 156));
            Ui.Paint(b, Ui.A(Ui.Deep, 0.85f), Ui.Round);
            Ui.Text(b, title, 44f, Ui.Cream, T, new Vector2(0, -18), new Vector2(1000, 60), TextAlignmentOptions.Center, true);
            line = Ui.Text(b, "", 30f, Ui.Sun, B, new Vector2(0, 14), new Vector2(1010, 60));
        }

        void BuildLobby()
        {
            lobby = Ui.Fill(safe, "Salon");
            var left = Ui.Box(lobby, "Joueurs", L, new Vector2(40, 0), new Vector2(720, 990));
            Ui.Paint(left, Ui.A(Ui.Deep, 0.92f), Ui.Round, true);
            Ui.Text(left, "Code de la partie", 26f, Ui.PaperSoft, TL, new Vector2(36, -26), new Vector2(300, 40), TextAlignmentOptions.MidlineLeft);
            lobbyCode = Ui.Text(left, "", 84f, Ui.Sun, TL, new Vector2(36, -58), new Vector2(360, 100), TextAlignmentOptions.MidlineLeft, true);
            linkText = Ui.Text(left, "", 24f, Ui.PaperSoft, TR, new Vector2(-36, -26), new Vector2(300, 80), TextAlignmentOptions.TopRight);
            listRoot = Ui.Box(left, "Liste", T, new Vector2(0, -172), new Vector2(660, 640));
            botAdd = Ui.Button(left, "+ Robot", BL, new Vector2(30, 28), new Vector2(200, 76), () => combat.Lobby.AddBot(true), false, 28f);
            botDel = Ui.Button(left, "− Robot", BL, new Vector2(245, 28), new Vector2(200, 76), () => combat.Lobby.AddBot(false), false, 28f);
            Ui.Button(left, "Quitter", BR, new Vector2(-30, 28), new Vector2(200, 76), Quit, false, 28f);

            var right = Ui.Box(lobby, "Choix", R, new Vector2(-40, 0), new Vector2(1040, 990));
            Ui.Paint(right, Ui.A(Ui.Deep, 0.92f), Ui.Round, true);
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                var b = Ui.Button(right, Cast.Names[i], TL, new Vector2(30 + i * 247, -28), new Vector2(235, 250), () => combat.Lobby.SetChar(k), false, 32f);
                b.Label.rectTransform.anchoredPosition = new Vector2(0, -92);
                var pic = Ui.Paint(Ui.Box(b.transform, "Portrait", T, new Vector2(0, -8), new Vector2(210, 180)), Color.white, Resources.Load<Sprite>("ChameleoAR/Idle_" + char.ToUpper(Cast.Keys[i][0]) + Cast.Keys[i].Substring(1)));
                pic.preserveAspect = true;
                pic.enabled = pic.sprite;
                chars.Add(b);
            }
            powerText = Ui.Text(right, "", 27f, Ui.Cream, T, new Vector2(0, -288), new Vector2(980, 76));
            for (int i = 0; i < 5; i++) modes.Add(Ui.Button(right, "", TL, new Vector2(30 + i * 197, -374), new Vector2(187, 82), null, false, 24f));
            lobbyRule = Ui.Text(right, "", 26f, Ui.PaperSoft, T, new Vector2(0, -466), new Vector2(980, 44));
            customRoot = Ui.Box(right, "Créatif", T, new Vector2(0, -520), new Vector2(980, 270));
            BuildCustom();
            lobbyBlock = Ui.Text(right, "", 28f, Ui.Sun, B, new Vector2(0, 138), new Vector2(980, 50));
            readyBtn = Ui.Button(right, "Je suis prêt", BL, new Vector2(30, 28), new Vector2(480, 100), () => combat.Lobby.SetReady(!(combat.Lobby.Me?.ready ?? false)), true, 38f);
            startBtn = Ui.Button(right, "Lancer la partie", BR, new Vector2(-30, 28), new Vector2(480, 100), () => { message = ""; combat.Lobby.StartMatch(); }, true, 38f);
            Ui.Button(left, "Rescanner", TR, new Vector2(-30, -112), new Vector2(150, 52), Recenter, false, 22f);
            redoBtn = Ui.Button(left, "Arène", TR, new Vector2(-190, -112), new Vector2(130, 52), RedoArena, false, 22f);
        }

        void BuildCustom()
        {
            var u = combat.Lobby.Custom;
            void Cycle(int slot, System.Func<string> label, System.Action next)
            {
                var b = Ui.Button(customRoot, "", TL, new Vector2(slot % 4 * 247, -(slot / 4) * 88), new Vector2(237, 78), null, false, 24f);
                b.Click = () => { next(); combat.Lobby.SetMode("creatif"); b.Label.text = label(); };
                b.Label.text = label();
                customs.Add(b);
            }
            int Next(int v, params int[] all) => all[(System.Array.IndexOf(all, v) + 1) % all.Length];
            Cycle(0, () => $"{u.hp} PV", () => u.hp = Next(u.hp, 50, 100, 150, 200));
            Cycle(1, () => $"{u.time / 60} min", () => u.time = Next(u.time, 60, 120, 180, 300, 600));
            Cycle(2, () => u.rounds == 1 ? "1 manche" : $"{u.rounds} manches", () => u.rounds = Next(u.rounds, 1, 2, 3, 5));
            Cycle(3, () => u.score == 0 ? "Sans limite" : $"{u.score} points", () => u.score = Next(u.score, 0, 5, 10, 20));
            Cycle(4, () => $"Recharges ×{Fr(u.cooldown)}", () => u.cooldown = u.cooldown >= 2f ? 0.5f : u.cooldown + 0.5f);
            Cycle(5, () => u.respawn ? "Réapparition" : "Élimination", () => u.respawn = !u.respawn);
            Cycle(6, () => u.ffa ? "Chacun pour soi" : "Deux équipes", () => u.ffa = !u.ffa);
            string[] keys = { "shield", "scan", "camo", "power", "grab" }, names = { "Bouclier", "Scan", "Camouflage", "Pouvoirs", "Grappin" };
            for (int i = 0; i < keys.Length; i++)
            {
                string k = keys[i], n = names[i];
                bool Off() => System.Array.IndexOf(u.off, k) >= 0;
                Cycle(7 + i, () => n + (Off() ? " : non" : " : oui"), () => { var l = new List<string>(u.off); if (!l.Remove(k)) l.Add(k); u.off = l.ToArray(); });
            }
        }

        // ------------------------------------------------------------------ actions

        public void Enter(string code)
        {
            message = "";
            string who = nameField.text.Trim();
            if (who.Length == 0) { message = "Écris d'abord ton prénom"; return; }
            if (code.Length != 0 && code.Length != 4) { message = "Le code a 4 caractères"; return; }
            if (string.IsNullOrEmpty(combat.Net.Server)) { message = "Aucun serveur trouvé : lance-le sur l'ordinateur, sur le même Wi-Fi"; return; }
            PlayerPrefs.SetString("chameleo.ar.prenom", who);
            combat.Ar.StartCamera();
            combat.Net.Join(who, code);
        }

        static string Fr(float v) => v.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("en-US")).Replace('.', ',');
        public void SetName(string n) => nameField.text = n;

        void PlaceArena()
        {
            var cam = combat.Ar.Camera.transform;
            Vector3 center = combat.Shared.position;                                // par défaut : autour du repère
            if (combat.Ar.TryFloor(out float y) && cam.forward.y < -0.15f)
            {
                Vector3 hit = cam.position + cam.forward * ((y - cam.position.y) / cam.forward.y);
                if (Vector3.Distance(hit, center) < 4f) center = hit;               // l'endroit regardé au sol
            }
            var m = combat.Lobby.Survey(radius, center, out int inside);
            if (m == null) return;
            combat.Lobby.SendArena(m);
            wantRadius = false;
            message = inside > 0 ? $"{inside} obstacle(s) dans la zone : écarte ce qui peut l'être" : "";
        }

        void Quit()
        {
            combat.Net.Leave();
            combat.Lobby.Forget();
            combat.Clear();
            combat.Space.Restart();
            message = "";
        }

        public void Recenter() => combat.Space.Restart();
        public void RedoArena() => wantRadius = true;

        // ------------------------------------------------------------------ affichage

        string Pick()
        {
            if (combat.Net.State == MultiplayerManager.Link.Off || combat.Lobby.State == null) return "home";
            if (combat.Ar.Problem.Length > 0) return "home";
            if (!combat.Space.Aligned) return "align";
            if (combat.Match.InMatch) return "hud";
            if (combat.Lobby.IsHost && (combat.Lobby.Arena == null || wantRadius)) return "arena";
            return "lobby";
        }

        void Update()
        {
            if (!combat) return;
            var s = UnityEngine.Screen.safeArea;
            if (s != safeSeen && !combat.Ar.Simulated)
            {
                safeSeen = s;
                safe.anchorMin = new Vector2(s.xMin / UnityEngine.Screen.width, s.yMin / UnityEngine.Screen.height);
                safe.anchorMax = new Vector2(s.xMax / UnityEngine.Screen.width, s.yMax / UnityEngine.Screen.height);
            }
            Screen = Pick();
            home.gameObject.SetActive(Screen == "home");
            homeBack.gameObject.SetActive(Screen == "home");
            align.gameObject.SetActive(Screen == "align");
            arena.gameObject.SetActive(Screen == "arena");
            lobby.gameObject.SetActive(Screen == "lobby");
            hud.Show(Screen == "hud");
            switch (Screen)
            {
                case "home": TickHome(); break;
                case "align":
                    alignText.text = combat.Space.Hint;
                    alignFill.fillAmount = combat.Space.Progress;
                    break;
                case "arena":
                    bool floor = combat.Ar.TryFloor(out _);
                    int walls = 0;
                    foreach (var f in combat.Ar.Surfaces()) if (f.vertical) walls++;
                    arenaText.text = !floor ? "Balaye le sol lentement avec la caméra" : $"Sol trouvé, {walls} mur(s) relevé(s). Vise le centre de la zone.";
                    arenaRadius.text = $"Rayon {Fr(radius)} m";
                    placeBtn.Enabled = floor;
                    break;
                case "lobby": TickLobby(); break;
            }
        }

        void TickHome()
        {
            bool busy = combat.Net.State != MultiplayerManager.Link.Off;
            createBtn.Enabled = joinBtn.Enabled = !busy;
            if (!serverField.isFocused && serverField.text != combat.Net.Server) serverField.text = combat.Net.Server;
            bool bad = message.Length > 0 || combat.Ar.Problem.Length > 0;
            homeStatus.color = bad ? Ui.Danger : Ui.PaperSoft;
            homeStatus.text = combat.Ar.Problem.Length > 0 ? combat.Ar.Problem : message.Length > 0 ? message : busy ? "Connexion…" : combat.Net.Server.Length > 0 ? "Serveur trouvé" : "Recherche du serveur…";
        }

        void TickLobby()
        {
            var s = combat.Lobby.State;
            bool host = combat.Lobby.IsHost;
            var me = combat.Lobby.Me;
            if (me == null) return;
            lobbyCode.text = s.code;
            bool on = combat.Net.State == MultiplayerManager.Link.On;
            linkText.text = on ? $"{combat.Net.Rtt} ms\nserveur connecté" : "Reconnexion…";
            linkText.color = !on || combat.Net.Rtt > 150 ? Ui.Alert : Ui.PaperSoft;
            int my = Cast.Index(me.@char);
            powerText.text = $"<b>{Cast.Names[my]} · {combat.Rules.powers.Get(me.@char).name}</b>\n{Cast.PowerTexts[my]}";
            for (int i = 0; i < 4; i++) chars[i].Back.color = i == my ? Color.Lerp(Cast.Colors[i], Color.white, 0.25f) : Ui.Cream;
            var list = combat.Net.Hello.modes;
            for (int i = 0; i < modes.Count; i++)
            {
                modes[i].gameObject.SetActive(i < list.Length);
                if (i >= list.Length) continue;
                string id = list[i].id;
                modes[i].Label.text = list[i].label;
                modes[i].Back.color = s.mode == id ? Ui.Sun : Ui.Cream;
                modes[i].Enabled = host || s.mode == id;
                modes[i].Click = () => { if (combat.Lobby.IsHost) combat.Lobby.SetMode(id); };
            }
            lobbyRule.text = $"{(s.teams == 0 ? "Chacun pour soi" : $"{s.perTeam} contre {s.perTeam}")} · {s.time / 60}:{s.time % 60:00} · " + (s.respawn ? (s.score > 0 ? $"premier à {s.score}" : "meilleur score") : $"{s.rounds} manche(s) gagnante(s)");
            customRoot.gameObject.SetActive(s.mode == "creatif" && host);
            botAdd.gameObject.SetActive(host);
            botDel.gameObject.SetActive(host);
            redoBtn.gameObject.SetActive(host);
            startBtn.gameObject.SetActive(host);
            startBtn.Enabled = string.IsNullOrEmpty(s.block);
            readyBtn.Label.text = me.ready ? "Prêt !" : "Je suis prêt";
            readyBtn.Back.color = me.ready ? Ui.Success : Ui.Sun;
            lobbyBlock.text = message.Length > 0 ? message : string.IsNullOrEmpty(s.block) ? (host ? "Tout le monde est prêt" : "En attente de l'hôte") : ARCombatManager.Explain(s.block);

            string key = JsonUtility.ToJson(s) + combat.Net.MyId;
            if (key == listKey) return;
            listKey = key;
            foreach (Transform t in listRoot) Destroy(t.gameObject);
            for (int i = 0; i < s.players.Length; i++) Row(s, s.players[i], i);
        }

        void Row(LobbyMsg s, LobbyPlayer p, int i)
        {
            var row = Ui.Box(listRoot, p.name, T, new Vector2(0, -i * 80), new Vector2(660, 72));
            Ui.Paint(row, p.id == combat.Net.MyId ? Ui.Soft : Ui.A(Ui.Soft, 0.45f), Ui.Round);
            Ui.Paint(Ui.Box(row, "Couleur", L, new Vector2(16, 0), Vector2.one * 40f), Cast.Colors[Cast.Index(p.@char)], Ui.Disc);
            Ui.Text(row, p.name + (p.id == s.host ? "  <size=70%><color=#FFC83D>hôte</color></size>" : ""), 30f, p.on ? Ui.Cream : Ui.InkSoft, L, new Vector2(72, 0), new Vector2(270, 60), TextAlignmentOptions.MidlineLeft, true);
            if (s.teams > 0)
            {
                bool mine = p.id == combat.Net.MyId;
                var b = Ui.Button(row, Cast.TeamName(p.team), C, new Vector2(68, 0), new Vector2(140, 56), mine ? () => combat.Lobby.SetTeam(1 - p.team) : (System.Action)null, false, 24f);
                b.Back.color = Color.Lerp(Cast.Team(p.team), Color.white, 0.15f);
                b.Back.raycastTarget = mine;
            }
            string st = p.bot ? "robot" : !p.on ? "déconnecté" : !p.aligned ? "scanne le repère" : p.ready ? "prêt" : "se prépare";
            Ui.Text(row, st + (p.bot || !p.on ? "" : $"\n<size=80%>{p.ping} ms</size>"), 22f, p.ready ? Ui.Success : Ui.PaperSoft, R, new Vector2(-18, 0), new Vector2(170, 64), TextAlignmentOptions.MidlineRight);
        }
    }

    /// <summary>Point d'entrée de l'application : crée tous les gestionnaires. La scène ne contient que cet objet.</summary>
    public class ChameleoARApp : MonoBehaviour
    {
        public static ChameleoARApp Instance { get; private set; }
        public ARManager Ar { get; private set; }
        public SpatialAnchorManager Space { get; private set; }
        public MultiplayerManager Net { get; private set; }
        public ARCombatManager Combat { get; private set; }
        public UIManager UI { get; private set; }

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Ar = gameObject.AddComponent<ARManager>();
            Ar.Build();
            Space = gameObject.AddComponent<SpatialAnchorManager>();
            Space.Build(Ar);
            Net = gameObject.AddComponent<MultiplayerManager>();
            Combat = gameObject.AddComponent<ARCombatManager>();
            Combat.Build(Ar, Space, Net);
            UI = gameObject.AddComponent<UIManager>();
            UI.Build(Combat);
        }
    }
}
