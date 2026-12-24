using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Qui contrôle quel caméléon : téléphone, clavier, manette ou bot (place vide).</summary>
    public class PlayerSlot
    {
        public CharacterId id;
        public ControllerKind kind = ControllerKind.Bot;
        public string owner = "";
        public ICharacterInputSource source;
        public bool IsHuman => source != null && source.IsActive;
        public bool IsReserved => source != null;
    }

    /// <summary>
    /// Session de jeu persistante entre les scènes : les quatre places, le serveur des téléphones et la configuration
    /// (1 à 4 humains, les autres places jouées par des bots).
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        public static GameSession Instance { get; private set; }
        public static bool NetworkEnabled = true;           // navigateur (WebGL) : les téléphones passent par le relais public
        public static int Port = 8765;

        public readonly PlayerSlot[] Slots = new PlayerSlot[4];
        public PhoneLobby Phones { get; private set; }
        public int HumanCount { get { int n = 0; foreach (var s in Slots) if (s.IsHuman) n++; return n; } }
        public string JoinUrl => Phones && Phones.IsRunning && !string.IsNullOrEmpty(Phones.JoinUrl) ? Phones.JoinUrl : "(serveur des téléphones arrêté)";

        public static GameSession Ensure()
        {
            if (Instance) return Instance;
            var go = new GameObject("GameSession");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameSession>();
            Instance.Init();
            return Instance;
        }

        void Init()
        {
            for (int i = 0; i < 4; i++) Slots[i] = new PlayerSlot { id = (CharacterId)i };
            if (!NetworkEnabled) return;
            Phones = gameObject.AddComponent<PhoneLobby>();
            Phones.StartServer(Port);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public PlayerSlot Slot(CharacterId id) => Slots[(int)id];
        public ICharacterInputSource SourceFor(CharacterId id) => Slots[(int)id].source;

        /// <summary>Attribue un caméléon ; refusé (faux) s'il est déjà tenu par un autre joueur actif — pas de double attribution.</summary>
        public bool Assign(CharacterId id, ICharacterInputSource source, string owner)
        {
            var slot = Slots[(int)id];
            if (source != null && slot.source != null && slot.source != source && slot.source.IsActive) return false;
            slot.source = source;
            slot.kind = source != null ? source.Kind : ControllerKind.Bot;
            slot.owner = owner ?? "";
            var live = ChameleonCharacter.Find(id);
            if (live) live.SetHumanInput(source);
            return true;
        }

        public void Unassign(CharacterId id) => Assign(id, null, "");

        /// <summary>Map lancée sans passer par l'accueil : le clavier contrôle Caléo, les trois autres sont des bots.</summary>
        public void EnsureDefaultHuman()
        {
            foreach (var s in Slots) if (s.IsReserved) return;
            Assign(CharacterId.Caleo, new KeyboardInputSource(0), "Clavier");
        }

        public string Describe()
        {
            var sb = new StringBuilder();
            foreach (var s in Slots) sb.Append($"{s.id}:{(s.IsHuman ? s.kind.ToString() : "Bot")} ");
            return sb.ToString().Trim();
        }
    }

    /// <summary>Commandes reçues d'un téléphone (mises à jour dans le fil principal).</summary>
    public class PhoneInputSource : ICharacterInputSource
    {
        readonly ButtonEdges edges = new ButtonEdges();
        public Vector2 move;
        public int buttons;
        public bool connected = true;
        public string name = "Téléphone";

        public const int Jump = 1, Tongue = 2, Power = 4, Camouflage = 8;

        public bool IsActive => connected;
        public ControllerKind Kind => ControllerKind.Phone;
        public string Label => name;

        public CharacterInputFrame Read() => edges.Build(move, (buttons & Jump) != 0, (buttons & Tongue) != 0,
            (buttons & Power) != 0, (buttons & Camouflage) != 0);

        /// <summary>Téléphone parti ou revenu : joystick au centre, boutons relâchés (rien ne reste enfoncé ni ne part tout seul).</summary>
        public void Release()
        {
            move = Vector2.zero;
            buttons = 0;
            edges.Reset();
        }
    }

    [Serializable]
    public class PhoneMessage
    {
        public string t;
        public string token;
        public string name;
        public string c;
        public float x, y;
        public int b;
    }

    [Serializable]
    public class PhoneSlotInfo
    {
        public string key, name, color, power, owner, role;
        public bool taken, placeholder, ready;
    }

    [Serializable]
    public class LobbyMessage
    {
        public string t = "lobby";
        public string token, assigned, palier, map, mapKey;
        public bool ready;
        /// <summary>L'histoire d'introduction est à l'écran : le téléphone propose « Page suivante » et « Passer l'histoire ».</summary>
        public bool story, lastPage;
        /// <summary>Page du livre à l'écran ; -1 : le choix « Passer / Voir l'histoire » avant le livre.</summary>
        public int page;
        public PhoneSlotInfo[] slots;
    }

    [Serializable]
    public class StateMessage
    {
        public string t = "state";
        // manette pure : uniquement l'état des boutons (recharge du pouvoir pour l'anneau, camouflage actif ou épuisé) et l'état du
        // caméléon pour les vibrations ; aucun texte de jeu (objectif, piste, alerte) — la télévision est le seul écran du jeu
        public string c, st;
        public float cd;
        public bool act, camo, rooted, lockCamo;
        /// <summary>Le pouvoir appelle le joueur (quelque chose à percevoir ou révéler à portée) : le bouton s'illumine, sans texte.</summary>
        public bool call;
    }
}
