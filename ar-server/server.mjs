// Serveur du mode Chameleo AR : salons, places, reconnexion, et la boucle de simulation (sim.mjs) qui arbitre tout.
// Sans dépendance. Aucune image ne passe ici : seulement des positions, des plans (murs, tables) et des appuis de boutons.
import crypto from "node:crypto";
import dgram from "node:dgram";
import fs from "node:fs";
import http from "node:http";
import os from "node:os";
import { pathToFileURL } from "node:url";
import { TICK, SNAPSHOT_EVERY, MODES, publicRules } from "./rules.mjs";
import { Match } from "./sim.mjs";
import { Socket, handshake } from "./ws.mjs";

const LETTERS = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
const VERSION = 2;                                  // à augmenter quand le format des messages change
const MAX_ROOMS = Number(process.env.MAX_ROOMS) || 60;
const DISCOVERY_PORT = 8091;
const json = o => JSON.stringify(o);
const r3 = x => Math.round(x * 1000) / 1000;
const rv = p => (p ? { x: r3(p.x), y: r3(p.y), z: r3(p.z) } : { x: 0, y: 0, z: 0 });

class Room {
  constructor(code) {
    this.code = code;
    this.match = new Match();
    this.links = new Map();                         // id joueur -> { sock, token }
    this.ticks = 0;
    this.emptySince = Date.now();
    this.dirty = true;
  }

  send(id, o) { this.links.get(id)?.sock?.send(typeof o === "string" ? o : json(o)); }
  broadcast(o) { const s = json(o); for (const id of this.links.keys()) this.send(id, s); }

  lobby() {
    const m = this.match;
    return {
      t: "lobby", code: this.code, host: m.host, mode: m.modeId, label: m.mode.label, teams: m.mode.teams, perTeam: m.mode.perTeam, time: m.mode.time,
      rounds: m.mode.rounds, score: m.mode.score, respawn: m.mode.respawn, hp: m.options.hp, cooldown: m.options.cooldown, off: m.options.off,
      phase: m.phase, block: m.blocker(), hasArena: !!m.arena,
      arena: m.arena && { floor: r3(m.arena.floor), cx: r3(m.arena.cx), cz: r3(m.arena.cz), radius: r3(m.arena.radius), rects: m.arena.rects.map(r => ({ c: rv(r.c), n: rv(r.n), u: rv(r.u), hu: r3(r.hu), hw: r3(r.hw) })) },
      players: [...m.players.values()].map(p => ({ id: p.id, name: p.name, char: p.char, team: p.team, ready: p.ready, aligned: p.aligned, on: p.connected, bot: p.bot, ping: p.ping })),
    };
  }

  /** État vu par un joueur : les adversaires masqués par un mur réel n'ont pas de position. */
  snapshot(me, events) {
    const m = this.match, left = u => r3(Math.max(0, u - m.t));
    const ffa = !m.mode.teams;
    return {
      t: "s", now: r3(m.real), phase: m.phase, left: r3(Math.max(0, (m.phaseEnd || 0) - m.t)), paused: m.paused, round: m.round || 0,
      warn: m.phase === "lobby" ? "" : m.warning(me),
      hp: me.hp, alive: me.alive, back: left(me.respawnAt), shield: left(me.shieldUntil), camo: left(me.camoUntil), scan: left(me.scanUntil), prism: left(me.prismUntil),
      held: left(me.entangledUntil), slow: me.pos && m.phase === "live" ? r3(m.rate(me)) : 1,
      cd: ["tongue", "shield", "scan", "camo", "power"].map(k => ({ left: r3(me.cd[k]), max: r3(me.cdMax[k]) })),
      scores: ffa
        ? [...m.players.values()].map(p => ({ team: p.team, score: m.scores.get(p.team) || 0, wins: m.wins?.get(p.team) || 0 }))
        : [0, 1].map(t => ({ team: t, score: m.scores.get(t) || 0, wins: m.wins?.get(t) || 0 })),
      players: [...m.players.values()].map(p => {
        const hid = m.hidden(me, p);
        return {
          id: p.id, hid: hid || !p.pos, p: rv(hid ? null : p.pos), f: rv(hid ? null : p.fwd), hp: hid ? -1 : p.hp, alive: p.alive, lost: m.isLost(p),
          shield: p.shieldUntil > m.t, camo: p.camoUntil > m.t, held: p.entangledUntil > m.t, safe: p.safeUntil > m.t, kills: p.kills || 0, deaths: p.deaths || 0, blocks: p.blocks || 0,
        };
      }),
      tongues: m.tongues.map(x => ({ id: x.id, owner: x.owner, grab: x.grab, a: rv(x.a), p: rv(x.p) })),
      areas: m.areas.map(a => ({ id: a.id, k: a.k, owner: a.owner, team: a.team, p: rv(a.p), r: a.r, h: a.h, y: r3(a.y), left: left(a.until), hits: a.hits, thorns: m.thorny(a) })),
      fly: m.fly && m.phase === "live" ? { id: m.fly.id, p: rv(m.fly.p), left: left(m.fly.until) } : { id: 0, p: rv(null), left: 0 },
      marks: m.phase === "live" ? m.marksFor(me).map(k => ({ id: k.id, p: rv(k.p), live: k.live })) : [],
      ev: events.map(e => ({ k: e.k, a: e.a || 0, b: e.b || 0, n: e.n || 0, s: e.s || "", p: rv(e.p) })),
    };
  }

  tick() {
    const before = this.match.phase;
    this.match.step();
    if (this.match.phase !== before) this.dirty = true;
    for (const id of this.links.keys()) if (!this.match.players.has(id)) { this.links.get(id).sock?.close(4000, "place libérée"); this.links.delete(id); this.dirty = true; }
    if (++this.ticks % SNAPSHOT_EVERY === 0) {
      const ev = this.match.takeEvents();
      for (const [id, l] of this.links) if (l.sock) { const p = this.match.players.get(id); if (p) this.send(id, this.snapshot(p, ev)); }
    }
    if (this.dirty || this.ticks % (TICK * 2) === 0) { this.dirty = false; this.broadcast(this.lobby()); }
  }

  message(p, raw) {
    let d;
    try { d = JSON.parse(raw); } catch { return; }
    if (!d || typeof d !== "object") return;
    const m = this.match, host = p.id === m.host;
    switch (d.t) {
      case "pose": m.pose(p, d.p, d.f, d.trk); return;
      case "act": { const why = m.act(p, String(d.a)); if (why) this.send(p.id, { t: "no", a: String(d.a).slice(0, 12), why }); return; }
      case "ping": p.ping = Math.max(0, Math.min(999, Math.round(Number(d.rtt) || 0))); this.send(p.id, { t: "pong", c: Number(d.c) || 0 }); return;
      case "aligned": p.aligned = d.ok === true; break;
      case "ready": p.ready = d.ok === true; break;
      case "char": m.setChar(p, d.c); break;
      case "team": m.setTeam(p, d.n); break;
      case "mode": if (host) m.setMode(d.id, d.custom); break;
      case "arena": if (host) m.setArena(d); break;
      case "bot": if (host && m.phase === "lobby") { if (d.on) m.addPlayer("Robot " + (this.bots = (this.bots || 0) + 1), true); else { const b = [...m.players.values()].reverse().find(o => o.bot); if (b) m.removePlayer(b.id); } } break;
      case "start": if (host && !m.start()) this.send(p.id, { t: "no", a: "start", why: m.blocker() }); break;
      case "lobby": if (host && m.phase !== "lobby") m.backToLobby(); break;
      case "leave": m.removePlayer(p.id); break;
      default: return;
    }
    this.dirty = true;
  }
}

/** Démarre un serveur (port 0 = libre, pour les tests). */
export function start({ port = 8090, discovery = true, log = console.log } = {}) {
  const rooms = new Map(), failures = new Map();

  const newCode = () => { for (;;) { let c = ""; for (let i = 0; i < 4; i++) c += LETTERS[crypto.randomInt(LETTERS.length)]; if (!rooms.has(c)) return c; } };

  function enter(url, ip) {
    if (Number(url.searchParams.get("v")) !== VERSION) return { refuse: "version différente : mets le jeu à jour" };
    const name = url.searchParams.get("name"), token = url.searchParams.get("token") || "";
    let code = (url.searchParams.get("room") || "").toUpperCase();
    if (!code) {
      if (rooms.size >= MAX_ROOMS) return { refuse: "serveur plein" };
      code = newCode();
      rooms.set(code, new Room(code));
    }
    const room = rooms.get(code);
    if (!room) {
      const f = failures.get(ip) || { n: 0, at: Date.now() };
      if (Date.now() - f.at > 60_000) { f.n = 0; f.at = Date.now(); }
      f.n++;
      failures.set(ip, f);
      return { refuse: f.n > 15 ? "trop d'essais, attends une minute" : "aucune partie avec ce code" };
    }
    for (const [id, l] of room.links) if (token && l.token === token) {            // retour après une coupure : même place, même score
      const p = room.match.players.get(id);
      if (p) { const old = l.sock; l.sock = null; old?.close(4002, "ouvert ailleurs"); return { room, p, link: l }; }
    }
    if (room.match.phase !== "lobby") return { refuse: "la partie a déjà commencé" };
    const p = room.match.addPlayer(name);
    if (!p) return { refuse: "salon complet (8 joueurs)" };
    const link = { sock: null, token: crypto.randomBytes(12).toString("base64url") };
    room.links.set(p.id, link);
    return { room, p, link };
  }

  const server = http.createServer((req, res) => {
    const path = req.url.split("?")[0];
    const file = { "/repere": ["repere.html", "text/html; charset=utf-8"], "/repere.png": ["repere.png", "image/png"] }[path];
    if (file) { res.writeHead(200, { "content-type": file[1], "cache-control": "no-cache" }); res.end(fs.readFileSync(new URL(file[0], import.meta.url))); return; }
    res.writeHead(200, { "content-type": "text/plain; charset=utf-8" });
    res.end(`Serveur Chameleo AR : ok (${rooms.size} salon(s)). Repère à afficher ou imprimer : /repere\n`);
  });

  server.on("upgrade", (req, raw) => {
    raw.on("error", () => {});
    if (!handshake(req, raw)) return;
    const url = new URL(req.url, "http://ar"), got = enter(url, req.socket.remoteAddress);
    const sock = new Socket(raw, text => { if (got.link?.sock === sock) got.room.message(got.p, text); }, () => {
      if (!got.link || got.link.sock !== sock) return;
      got.link.sock = null;
      got.p.connected = false;
      got.p.leftAt = got.room.match.real;
      if (got.room.match.host === got.p.id && got.room.match.phase === "lobby") {
        const next = [...got.room.match.players.values()].find(o => !o.bot && o.connected);
        if (next) got.room.match.host = next.id;
      }
      got.room.dirty = true;
    });
    if (got.refuse) { sock.send(json({ t: "refus", why: got.refuse })); sock.close(4004, got.refuse); return; }
    got.link.sock = sock;
    got.p.connected = true;
    sock.send(json({ t: "hello", id: got.p.id, code: got.room.code, token: got.link.token, rules: publicRules(), modes: Object.entries(MODES).map(([id, m]) => ({ id, label: m.label, custom: !!m.custom })) }));
    got.room.dirty = true;
    if (got.room.match.arena) got.room.dirty = true;
  });

  // boucle à pas fixe, rattrapée si une minuterie arrive en retard
  let last = performance.now(), acc = 0;
  const loop = setInterval(() => {
    const now = performance.now();
    acc = Math.min(acc + (now - last) / 1000, 0.25);
    last = now;
    while (acc >= 1 / TICK) { acc -= 1 / TICK; for (const r of rooms.values()) r.tick(); }
    for (const [code, r] of rooms) {
      if ([...r.links.values()].some(l => l.sock)) r.emptySince = Date.now();
      else if (Date.now() - r.emptySince > 60_000) rooms.delete(code);
    }
  }, 8);
  const heart = setInterval(() => { for (const r of rooms.values()) for (const l of r.links.values()) l.sock?.ping(); }, 10_000);

  // même Wi-Fi : le téléphone crie « CHAMELEO_AR? » en diffusion, le serveur répond, personne ne tape d'adresse IP
  let udp;
  if (discovery) {
    udp = dgram.createSocket({ type: "udp4", reuseAddr: true });
    udp.on("message", (msg, from) => { if (msg.toString() === "CHAMELEO_AR?") udp.send("CHAMELEO_AR " + server.address().port, from.port, from.address); });
    udp.on("error", e => { log("Découverte automatique indisponible :", e.message); });
    udp.bind(DISCOVERY_PORT);
  }

  return new Promise(resolve => server.listen(port, () => {
    const p = server.address().port;
    const ips = Object.values(os.networkInterfaces()).flat().filter(i => i.family === "IPv4" && !i.internal).map(i => i.address);
    log(`Serveur Chameleo AR prêt sur le port ${p}`);
    for (const ip of ips) log(`  téléphones : ws://${ip}:${p}     repère : http://${ip}:${p}/repere`);
    resolve({ port: p, rooms, stop() { clearInterval(loop); clearInterval(heart); udp?.close(); for (const r of rooms.values()) for (const l of r.links.values()) l.sock?.close(1001); server.close(); } });
  }));
}

if (import.meta.url === pathToFileURL(process.argv[1] || "").href) start({ port: Number(process.env.PORT) || 8090, discovery: !process.env.PORT || process.env.DISCOVERY === "1" });
