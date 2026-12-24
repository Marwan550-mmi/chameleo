using System;
using UnityEngine;

namespace Chameleo.AR
{
    // Messages échangés avec ar-server/server.mjs (JSON, champs identiques). Changer un champ = augmenter Protocol.Version des deux côtés.
    public static class Protocol { public const int Version = 2; }

    [Serializable] public class Header { public string t; }
    [Serializable] public class ActionRules { public float range, speed, radius, duration, cooldown, damage, charge, grabCooldown, grabSpeed, blur; public int hits; }
    [Serializable] public class PowerRules { public string type, name; public float range, duration, cooldown, reach, height; public int hits; }
    [Serializable] public class PowerTable
    {
        public PowerRules caleo, calea, caleon, caleane;
        public PowerRules Get(string c) => c == "caleo" ? caleo : c == "calea" ? calea : c == "caleon" ? caleon : caleane;
    }
    [Serializable] public class FlyRules { public float life, radius, heal, power; }
    [Serializable] public class ParryRules { public float window; }
    [Serializable] public class SafetyRules { public float maxSpeed, minDistance, zoneMargin; }
    [Serializable] public class Rules { public ActionRules tongue, shield, scan, camo; public FlyRules firefly; public ParryRules parry; public PowerTable powers; public SafetyRules safety; }
    [Serializable] public class ModeInfo { public string id, label; public bool custom; }
    [Serializable] public class HelloMsg { public int id; public string code, token; public Rules rules; public ModeInfo[] modes; }

    [Serializable] public class RectMsg { public Vector3 c, n, u; public float hu, hw; }
    [Serializable] public class ArenaMsg { public string t = "arena"; public float floor, cx, cz, radius; public RectMsg[] rects; }
    [Serializable] public class LobbyPlayer { public int id, team, ping; public string name, @char; public bool ready, aligned, on, bot; }
    [Serializable] public class LobbyMsg
    {
        public string code, mode, label, phase, block;
        public int host, teams, perTeam, time, rounds, score, hp;
        public float cooldown;
        public bool respawn, hasArena;
        public string[] off;
        public ArenaMsg arena;
        public LobbyPlayer[] players;
        public LobbyPlayer Find(int id) => players == null ? null : Array.Find(players, p => p.id == id);
    }

    [Serializable] public class CdMsg { public float left, max; }
    [Serializable] public class ScoreMsg { public int team, score, wins; }
    [Serializable] public class PlayerState { public int id, kills, deaths, blocks; public float hp; public bool hid, alive, lost, shield, camo, held, safe; public Vector3 p, f; }
    [Serializable] public class TongueState { public int id, owner; public bool grab; public Vector3 a, p; }
    [Serializable] public class AreaState { public int id, owner, team, hits; public string k; public Vector3 p; public float r, h, y, left; public bool thorns; }
    [Serializable] public class FlyState { public int id; public Vector3 p; public float left; }
    [Serializable] public class MarkState { public int id; public Vector3 p; public bool live; }
    [Serializable] public class EventMsg { public string k, s; public int a, b, n; public Vector3 p; }
    [Serializable] public class Snapshot
    {
        public float now, left, hp, back, shield, camo, scan, prism, held, slow;
        public string phase, warn;
        public bool paused, alive;
        public int round;
        public CdMsg[] cd;                 // langue, bouclier, scan, camouflage, pouvoir
        public ScoreMsg[] scores;
        public PlayerState[] players;
        public TongueState[] tongues;
        public AreaState[] areas;
        public MarkState[] marks;
        public FlyState fly;               // luciole à attraper (id 0 : aucune)
        public EventMsg[] ev;
        public PlayerState Find(int id) => Array.Find(players, p => p.id == id);
    }

    [Serializable] public class RefusalMsg { public string a, why; }
    [Serializable] public class PongMsg { public double c; }

    [Serializable] public class PoseOut { public string t = "pose"; public bool trk; public Vector3 p, f; }
    [Serializable] public class ActOut { public string t = "act", a; }
    [Serializable] public class PingOut { public string t = "ping"; public double c; public int rtt; }
    [Serializable] public class FlagOut { public string t; public bool ok, on; }
    [Serializable] public class CharOut { public string t = "char", c; }
    [Serializable] public class TeamOut { public string t = "team"; public int n; }
    [Serializable] public class CustomRules { public int time = 180, rounds = 1, score = 10, hp = 100; public float cooldown = 1, respawnDelay = 3; public bool respawn = true, ffa, friendly; public string[] off = Array.Empty<string>(); }
    [Serializable] public class ModeOut { public string t = "mode", id; public CustomRules custom = new CustomRules(); }
}
