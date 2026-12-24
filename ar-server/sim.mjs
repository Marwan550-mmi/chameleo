// Simulation autoritaire du mode Chameleo AR. Aucun réseau ici : uniquement des règles, donc entièrement testable.
// Le téléphone envoie sa position et ses intentions ; dégâts, recharges, éliminations et scores se décident ici.
import {
  TICK, MAX_PLAYERS, COMMON, TONGUE, SHIELD, SCAN, CAMO, PARRY, AMBUSH, FIREFLY, COMBO, POWERS, SAFETY, MODES, LIMITS, DEFAULT_OPTIONS, ACTIONS,
} from "./rules.mjs";

export const v = (x = 0, y = 0, z = 0) => ({ x, y, z });
const add = (a, b, k = 1) => v(a.x + b.x * k, a.y + b.y * k, a.z + b.z * k);
const sub = (a, b) => v(a.x - b.x, a.y - b.y, a.z - b.z);
const dot = (a, b) => a.x * b.x + a.y * b.y + a.z * b.z;
const len = a => Math.sqrt(dot(a, a));
const norm = a => { const l = len(a); return l > 1e-6 ? v(a.x / l, a.y / l, a.z / l) : v(0, 0, 1); };
const dist = (a, b) => len(sub(a, b));
const flat = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
const clamp = (x, [a, b]) => Math.min(b, Math.max(a, x));
const num = (x, d = 0) => (typeof x === "number" && Number.isFinite(x) ? x : d);
const vec = (o, limit) => {
  if (!o || ![o.x, o.y, o.z].every(n => typeof n === "number" && Number.isFinite(n) && Math.abs(n) <= limit)) return null;
  return v(o.x, o.y, o.z);
};
const DT = 1 / TICK;
const CDS = ["tongue", "shield", "scan", "camo", "power"];

/** Le segment a→b traverse-t-il ce rectangle (mur, table) ? Renvoie la fraction 0..1, ou -1. */
export function crossRect(a, b, r) {
  const d = sub(b, a), dn = dot(d, r.n);
  if (Math.abs(dn) < 1e-6) return -1;
  const t = dot(sub(r.c, a), r.n) / dn;
  if (t < 0 || t > 1) return -1;
  const q = sub(add(a, d, t), r.c);
  return Math.abs(dot(q, r.u)) <= r.hu && Math.abs(dot(q, r.w)) <= r.hw ? t : -1;
}

export class Match {
  constructor({ random = Math.random } = {}) {
    this.random = random;
    this.players = new Map();
    this.nextId = 1;
    this.host = 0;
    this.modeId = "duel";
    this.mode = { ...MODES.duel };
    this.options = { ...DEFAULT_OPTIONS, off: [] };
    this.arena = null;
    this.phase = "lobby";
    this.real = 0;             // temps réel : suivi, coupures
    this.t = 0;                // temps de jeu : figé pendant une pause
    this.paused = false;
    this.events = [];
    this.entity = 1;
    this.clear();
  }

  clear() {
    this.tongues = [];
    this.areas = [];
    this.fly = null;
    this.flyAt = this.t + FIREFLY.first;
    this.scores = new Map();
  }

  // ------------------------------------------------------------------ salon

  addPlayer(name, bot = false) {
    if (this.players.size >= MAX_PLAYERS) return null;
    const id = this.nextId++;
    const taken = [...this.players.values()].map(p => p.char);
    const char = Object.keys(POWERS).find(c => !taken.includes(c)) || Object.keys(POWERS)[id % 4];
    const p = {
      id, name: String(name || "Joueur").replace(/[\u0000-\u001f<>]/g, "").trim().slice(0, 14) || "Joueur", bot, char, team: 0,
      ready: bot, aligned: bot, connected: true, leftAt: 0, ping: 0,
      pos: null, fwd: v(0, 0, 1), poseAt: -99, trk: bot, fastFor: 0, tooFast: false, ai: null,
    };
    this.players.set(id, p);
    this.assignTeam(p);
    this.reset(p);
    if (!this.host && !bot) this.host = id;
    return p;
  }

  removePlayer(id) {
    this.players.delete(id);
    this.tongues = this.tongues.filter(x => x.owner !== id);
    if (this.host === id) this.host = [...this.players.values()].find(p => !p.bot && p.connected)?.id || 0;
  }

  assignTeam(p) {
    if (!this.mode.teams) { p.team = 10 + p.id; return; }
    const n = [0, 0];
    for (const o of this.players.values()) if (o !== p && o.team < 2) n[o.team]++;
    p.team = n[1] < n[0] ? 1 : 0;
  }

  setTeam(p, team) {
    if (this.phase !== "lobby" || !this.mode.teams || (team !== 0 && team !== 1)) return false;
    if ([...this.players.values()].filter(o => o !== p && o.team === team).length >= this.mode.perTeam) return false;
    p.team = team;
    if (!p.bot) p.ready = false;
    return true;
  }

  setChar(p, char) {
    if (this.phase !== "lobby" || !Object.hasOwn(POWERS, char)) return false;
    p.char = char;
    return true;
  }

  setMode(id, custom = {}) {
    if (this.phase !== "lobby" || !Object.hasOwn(MODES, id)) return false;
    this.modeId = id;
    this.mode = { ...MODES[id] };
    this.options = { ...DEFAULT_OPTIONS, off: [] };
    if (this.mode.custom && custom && typeof custom === "object") {
      this.mode.time = clamp(num(custom.time, this.mode.time), LIMITS.time);
      this.mode.rounds = Math.round(clamp(num(custom.rounds, this.mode.rounds), LIMITS.rounds));
      this.mode.score = Math.round(clamp(num(custom.score, this.mode.score), LIMITS.score));
      if (typeof custom.respawn === "boolean") this.mode.respawn = custom.respawn;
      if (custom.ffa === true) this.mode.teams = 0;
      this.options.hp = Math.round(clamp(num(custom.hp, 100), LIMITS.hp));
      this.options.cooldown = clamp(num(custom.cooldown, 1), LIMITS.cooldown);
      this.options.respawnDelay = clamp(num(custom.respawnDelay, COMMON.respawn), LIMITS.respawnDelay);
      this.options.friendly = custom.friendly === true;
      if (Array.isArray(custom.off)) this.options.off = custom.off.filter(a => ACTIONS.includes(a) && a !== "tongue");
    }
    for (const p of this.players.values()) p.team = this.mode.teams ? -1 : 10 + p.id;
    if (this.mode.teams) for (const p of this.players.values()) this.assignTeam(p);
    for (const p of this.players.values()) if (!p.bot) p.ready = false;
    return true;
  }

  /** Zone et obstacles réels relevés par l'hôte, dans le repère commun. Uniquement des plans : jamais d'image. */
  setArena(a) {
    if (this.phase !== "lobby" || !a) return false;
    const rects = [];
    for (const r of (Array.isArray(a.rects) ? a.rects : []).slice(0, 48)) {
      const c = vec(r.c, 30), n0 = vec(r.n, 2), u0 = vec(r.u, 2);
      if (!c || !n0 || !u0 || len(n0) < 0.5 || len(u0) < 0.5) continue;
      const n = norm(n0), u = norm(add(u0, n, -dot(u0, n)));
      const w = v(n.y * u.z - n.z * u.y, n.z * u.x - n.x * u.z, n.x * u.y - n.y * u.x);
      rects.push({ c, n, u, w, hu: clamp(num(r.hu), [0.05, 10]), hw: clamp(num(r.hw), [0.05, 10]) });
    }
    this.arena = { floor: clamp(num(a.floor), [-3, 3]), cx: clamp(num(a.cx), [-15, 15]), cz: clamp(num(a.cz), [-15, 15]), radius: clamp(num(a.radius, 2.5), [1.2, 6]), rects };
    return true;
  }

  /** Raison qui empêche de lancer la partie, ou "" si tout est prêt. */
  blocker() {
    const all = [...this.players.values()];
    if (this.phase !== "lobby") return "partie en cours";
    if (all.length < 2) return "il faut deux joueurs";
    if (!this.arena) return "l'hôte doit poser l'arène";
    const away = all.find(p => !p.connected);
    if (away) return `${away.name} est déconnecté`;
    const lost = all.find(p => !p.aligned);
    if (lost) return `${lost.name} doit scanner le repère`;
    const slow = all.find(p => !p.ready);
    if (slow) return `${slow.name} n'est pas prêt`;
    if (this.mode.teams) {
      const n = [0, 1].map(t => all.filter(p => p.team === t).length);
      if (!n[0] || !n[1]) return "une équipe est vide";
      if (Math.max(...n) > this.mode.perTeam) return `${this.mode.perTeam} joueur(s) maximum par équipe`;
    }
    return "";
  }

  start() {
    if (this.blocker()) return false;
    this.round = 0;
    this.wins = new Map();
    for (const p of this.players.values()) { p.kills = 0; p.deaths = 0; p.blocks = 0; }
    this.nextRound();
    return true;
  }

  nextRound() {
    this.round++;
    this.clear();
    for (const p of this.players.values()) this.reset(p);
    this.setPhase("countdown", 4);
  }

  setPhase(phase, time = 0) {
    this.phase = phase;
    if (phase === "live") this.flyAt = this.t + FIREFLY.first;
    this.phaseEnd = this.t + time;
    this.emit({ k: "phase", s: phase });
  }

  backToLobby() {
    this.phase = "lobby";
    this.paused = false;
    this.clear();
    for (const p of [...this.players.values()]) {
      if (!p.connected) { this.removePlayer(p.id); continue; }
      this.reset(p);
      p.ready = p.bot;
    }
  }

  reset(p) {
    Object.assign(p, {
      hp: this.options.hp, alive: true, respawnAt: 0, safeUntil: 0, shieldUntil: 0, shieldAt: -99, shieldHits: 0, camoUntil: 0, entangledUntil: 0,
      slowUntil: 0, scanUntil: 0, marks: [], prismUntil: 0, cd: Object.fromEntries(CDS.map(k => [k, 0])), cdMax: Object.fromEntries(CDS.map(k => [k, 1])),
    });
  }

  emit(e) { this.events.push(e); }
  takeEvents() { const e = this.events; this.events = []; return e; }

  // ------------------------------------------------------------------ positions

  /** Position reçue d'un téléphone, déjà exprimée dans le repère commun. */
  pose(p, pos, fwd, tracking) {
    const np = vec(pos, 30), nf = vec(fwd, 2);
    p.trk = !!tracking && !!np && !!nf && len(nf) > 0.5;
    if (!p.trk) return;
    const dt = this.real - p.poseAt;
    if (p.pos && dt > 0.02 && dt < 0.5) {
      const speed = dist(np, p.pos) / dt;
      p.speed = (p.speed || 0) * 0.6 + speed * 0.4;
    } else if (dt >= 0.5) p.speed = 0;
    p.pos = np;
    p.fwd = norm(nf);
    p.poseAt = this.real;
  }

  isLost(p) { return !p.bot && (!p.connected || !p.trk || !p.pos || this.real - p.poseAt > SAFETY.poseTimeout); }

  outOfZone(p) {
    const a = this.arena;
    return !!a && !!p.pos && Math.hypot(p.pos.x - a.cx, p.pos.z - a.cz) > a.radius + SAFETY.zoneMargin;
  }

  tooClose(p) {
    for (const o of this.players.values()) if (o !== p && o.pos && !o.bot && !p.bot && !this.isLost(o) && flat(o.pos, p.pos) < SAFETY.minDistance) return true;
    return false;
  }

  /** Avertissement de sécurité en cours : il coupe les attaques. */
  warning(p) {
    if (this.isLost(p)) return "suivi";
    if (this.outOfZone(p)) return "zone";
    if (p.tooFast) return "vitesse";
    if (this.tooClose(p)) return "distance";
    return "";
  }

  enemies(a, b) { return a !== b && a.team !== b.team; }

  // ------------------------------------------------------------------ actions

  rate(p) {
    let r = p.slowUntil > this.t ? TONGUE.slowFactor : 1;
    if (this.inEnemySlow(p.pos, p.team)) r = Math.min(r, POWERS.calea.factor);
    return r;
  }

  inEnemySlow(pos, team) {
    return !!pos && this.areas.some(a => a.k === "slow" && a.team !== team && Math.hypot(a.p.x - pos.x, a.p.z - pos.z) < a.r);
  }

  /** Renvoie "" si l'action est faite, sinon la raison du refus (affichée sur le téléphone). */
  act(p, action) {
    if (!ACTIONS.includes(action)) return "inconnu";
    if (this.phase !== "live" || this.paused) return "attente";
    if (!p.alive) return "hors-jeu";
    if (this.options.off.includes(action)) return "désactivé";
    const warn = this.warning(p);
    if (warn) return warn;
    const slot = action === "grab" ? "tongue" : action;
    if (p.cd[slot] > 0) return "recharge";
    if (p.entangledUntil > this.t && action !== "tongue" && action !== "grab") return "entravé";
    let cd;
    switch (action) {
      case "tongue":
      case "grab": {
        const grab = action === "grab", ambush = p.camoUntil > this.t;
        if (this.tongues.some(x => x.owner === p.id)) return "recharge";
        p.camoUntil = 0;                                                  // attaquer révèle
        p.shieldUntil = 0;                                                // on n'attaque pas derrière son propre bouclier
        this.tongues.push({ id: this.entity++, owner: p.id, team: p.team, grab, ambush, a: { ...p.pos }, p: { ...p.pos }, d: { ...p.fwd }, l: 0 });
        this.emit({ k: "tongue", a: p.id, n: grab ? 1 : 0 });
        cd = grab ? TONGUE.grabCooldown : TONGUE.cooldown;
        break;
      }
      case "shield":
        p.shieldUntil = this.t + SHIELD.duration;
        p.shieldAt = this.t;
        p.shieldHits = SHIELD.hits;
        p.camoUntil = 0;
        this.emit({ k: "shield", a: p.id });
        cd = SHIELD.cooldown;
        break;
      case "camo":
        p.camoUntil = this.t + CAMO.duration;
        this.emit({ k: "camo", a: p.id });
        cd = CAMO.cooldown;
        break;
      case "scan":
        p.scanUntil = this.t + SCAN.duration;
        p.marks = [];
        for (const o of this.players.values()) {
          if (!this.enemies(p, o) || !o.alive || !o.pos || o.camoUntil > this.t || dist(o.pos, p.pos) > SCAN.range) continue;
          const ang = this.random() * Math.PI * 2, r = SCAN.blur * Math.sqrt(this.random());
          p.marks.push({ id: o.id, p: v(o.pos.x + Math.cos(ang) * r, o.pos.y, o.pos.z + Math.sin(ang) * r) });
        }
        this.emit({ k: "scan", a: p.id, n: p.marks.length });
        cd = SCAN.cooldown;
        break;
      default: {
        const pw = POWERS[p.char];
        if (pw.type === "dome") this.areas.push({ id: this.entity++, k: "dome", owner: p.id, team: p.team, p: this.feet(p), r: pw.range, h: pw.range, until: this.t + pw.duration, hits: pw.hits, y: 0 });
        else if (pw.type === "reveal") p.prismUntil = this.t + pw.duration;
        else {
          const spot = this.groundAim(p, pw.reach, pw.type === "plant" ? 0.9 : 0);
          this.areas.push({ id: this.entity++, k: pw.type, owner: p.id, team: p.team, p: spot, r: pw.range, h: pw.height || 0.1, until: this.t + pw.duration, hits: pw.hits || 0, y: Math.atan2(p.fwd.x, p.fwd.z) });
        }
        p.camoUntil = 0;
        this.emit({ k: "power", a: p.id, s: pw.type });
        cd = pw.cooldown;
      }
    }
    p.cd[slot] = p.cdMax[slot] = cd * this.options.cooldown;
    return "";
  }

  feet(p) { return v(p.pos.x, this.arena.floor, p.pos.z); }

  /** Point du sol visé, ramené devant le joueur, à portée, dans la zone, et du bon côté des murs. */
  groundAim(p, reach, min) {
    const floor = this.arena.floor;
    let d = reach;
    if (p.fwd.y < -0.05) d = Math.min(reach, ((p.pos.y - floor) / -p.fwd.y) * Math.hypot(p.fwd.x, p.fwd.z));
    d = Math.max(min, d);
    const h = norm(v(p.fwd.x, 0, p.fwd.z)), eye = v(p.pos.x, floor + 0.4, p.pos.z);
    let end = add(eye, h, d);
    for (const r of this.arena.rects) {
      const t = crossRect(eye, end, r);
      if (t >= 0) end = add(eye, sub(end, eye), Math.max(0, t - 0.15 / Math.max(d, 0.2)));
    }
    let x = end.x - this.arena.cx, z = end.z - this.arena.cz;
    const l = Math.hypot(x, z);
    if (l > this.arena.radius) { x *= this.arena.radius / l; z *= this.arena.radius / l; }
    return v(this.arena.cx + x, floor, this.arena.cz + z);
  }

  // ------------------------------------------------------------------ pas de simulation

  step() {
    this.real += DT;
    for (const p of [...this.players.values()]) {
      p.fastFor = (p.speed || 0) > SAFETY.maxSpeed ? p.fastFor + DT : Math.max(0, p.fastFor - DT);
      p.tooFast = p.fastFor > SAFETY.speedHold;
      if (this.isLost(p)) p.lostFor = (p.lostFor || 0) + DT; else p.lostFor = 0;
      if (!p.connected && this.real - p.leftAt > SAFETY.reconnect) this.removePlayer(p.id);
    }
    if (this.phase === "lobby") return;
    if (this.players.size < 2 || ![...this.players.values()].some(p => !p.bot)) { this.backToLobby(); return; }
    this.updatePause();
    if (this.paused) return;
    this.t += DT;
    if (this.phase === "countdown" && this.t >= this.phaseEnd) this.setPhase("live", this.mode.time);
    else if (this.phase === "live") this.live();
    else if (this.phase === "roundEnd" && this.t >= this.phaseEnd) {
      const best = Math.max(0, ...this.wins.values());
      if (best >= this.mode.rounds || this.round >= this.mode.rounds * 2 + 1) this.setPhase("over", 12);
      else this.nextRound();
    } else if (this.phase === "over" && this.t >= this.phaseEnd) this.backToLobby();
  }

  /** À deux, une perte de suivi met tout le monde en pause. À plus, seul le joueur perdu est mis à l'abri. */
  updatePause() {
    const humans = [...this.players.values()];
    const lost = humans.filter(p => this.isLost(p));
    const active = this.phase === "live" || this.phase === "countdown";
    const want = active && lost.length > 0 && (humans.length <= 2 || lost.length === humans.filter(p => !p.bot).length);
    if (want && lost.every(p => p.lostFor < SAFETY.lostMax)) {
      if (!this.paused) this.emit({ k: "pause", a: lost[0].id });
      this.paused = true;
      this.resumeAt = this.real + 2;
    } else if (this.paused && (this.real >= this.resumeAt || !active)) {
      this.paused = false;
      this.emit({ k: "resume" });
    }
    if (active && !this.mode.respawn && !this.paused)
      for (const p of lost) if (p.alive && p.lostFor >= SAFETY.lostMax) this.kill(p, null);
  }

  live() {
    for (const p of this.players.values()) {
      if (p.bot) this.think(p);
      const k = DT * (p.pos ? this.rate(p) : 1);
      for (const c of CDS) p.cd[c] = Math.max(0, p.cd[c] - k);
      if (!p.alive && this.mode.respawn && this.t >= p.respawnAt && !this.isLost(p)) {
        const cd = p.cd;
        this.reset(p);
        p.cd = cd;
        p.safeUntil = this.t + COMMON.invulnerable;
        this.emit({ k: "respawn", a: p.id });
      }
    }
    for (const a of this.areas) if (a.k === "dome") { const o = this.players.get(a.owner); if (o?.alive && o.pos) a.p = this.feet(o); else a.until = 0; }
    this.areas = this.areas.filter(a => a.until > this.t && (a.k === "slow" || a.hits > 0));
    this.moveFly();
    this.tongues = this.tongues.filter(x => this.moveTongue(x));
    this.checkRoundEnd();
  }

  // ------------------------------------------------------------------ luciole

  moveFly() {
    const f = this.fly;
    if (!f) { if (this.t >= this.flyAt) this.spawnFly(); return; }
    if (this.t >= f.until) { this.fly = null; this.flyAt = this.t + FIREFLY.every; this.emit({ k: "fly", s: "gone", p: f.p }); return; }
    const u = this.t - f.born;
    f.p = v(f.at.x + Math.sin(u * 1.1) * FIREFLY.drift, f.at.y + Math.sin(u * 1.7) * FIREFLY.drift * 0.6, f.at.z + Math.cos(u * 0.9) * FIREFLY.drift);
  }

  /** Parmi dix endroits libres, celui dont les camps sont le plus également éloignés. */
  spawnFly() {
    const a = this.arena;
    const best = new Map(), all = [...this.players.values()].filter(p => p.alive && p.pos);
    let at = null, score = 1e9;
    for (let i = 0; i < 10; i++) {
      const ang = this.random() * Math.PI * 2, r = a.radius * (0.15 + 0.7 * this.random());
      const q = v(a.cx + Math.sin(ang) * r, a.floor + 0.7 + this.random() * 0.8, a.cz + Math.cos(ang) * r);
      if (a.rects.some(o => this.nearRect(q, o) < FIREFLY.clear) || all.some(p => flat(p.pos, q) < 0.8)) continue;
      best.clear();
      for (const p of all) best.set(p.team, Math.min(best.get(p.team) ?? 1e9, dist(p.pos, q)));
      const d = [...best.values()], gap = d.length > 1 ? Math.max(...d) - Math.min(...d) : 0;
      if (gap < score) { score = gap; at = q; }
    }
    if (!at) { this.flyAt = this.t + 2; return; }                         // aucune place libre : on réessaie un peu plus tard
    this.fly = { id: this.entity++, at, p: { ...at }, born: this.t, until: this.t + FIREFLY.life };
    this.emit({ k: "fly", s: "in", p: at });
  }

  /** Distance d'un point à un obstacle réel (rectangle). */
  nearRect(q, r) {
    const d = sub(q, r.c), clip = (x, h) => Math.max(-h, Math.min(h, x));
    return dist(q, add(add(r.c, r.u, clip(dot(d, r.u), r.hu)), r.w, clip(dot(d, r.w), r.hw)));
  }

  catchFly(x, owner) {
    this.fly = null;
    this.flyAt = this.t + FIREFLY.every;
    owner.hp = Math.min(this.options.hp, owner.hp + FIREFLY.heal);
    owner.cd.power = Math.max(0, owner.cd.power - owner.cdMax.power * FIREFLY.power);
    if (this.mode.respawn) this.scores.set(owner.team, (this.scores.get(owner.team) || 0) + FIREFLY.score);
    this.emit({ k: "fly", s: "caught", a: owner.id, n: FIREFLY.heal, p: x.p });
    return this.stop(x, "fly");
  }

  /** Mur végétal pris dans une onde de lenteur de la même équipe. */
  thorny(a) { return a.k === "plant" && this.areas.some(o => o.k === "slow" && o.team === a.team && Math.hypot(o.p.x - a.p.x, o.p.z - a.p.z) < o.r + a.r); }

  /** Bonus contre une cible montrée en ce moment par un Prisme : celui d'un coéquipier, sinon le mien. */
  revealedFor(owner, p) {
    let bonus = 0;
    for (const c of this.players.values())
      if (c.team === owner.team && c.prismUntil > this.t && c.pos && dist(c.pos, p.pos) <= POWERS.caleane.range) bonus = Math.max(bonus, c === owner ? COMBO.own : COMBO.revealed);
    return bonus;
  }

  moveTongue(x) {
    const owner = this.players.get(x.owner);
    if (!owner || !owner.alive) return false;
    let left = (x.grab ? TONGUE.grabSpeed : TONGUE.speed) * DT;
    if (this.inEnemySlow(x.p, x.team)) left *= POWERS.calea.factor;
    while (left > 1e-6) {
      const s = Math.min(0.06, left), next = add(x.p, x.d, s);
      left -= s;
      for (const r of this.arena.rects) if (crossRect(x.p, next, r) >= 0) return this.stop(x, "wall");
      x.p = next;
      x.l += s;
      if (x.p.y < this.arena.floor) return this.stop(x, "wall");
      for (const a of this.areas) {
        if (a.team === x.team || a.hits <= 0) continue;
        if (a.k === "dome" && this.inDome(x.p, a) && !this.inDome(x.a, a)) { a.hits -= x.grab ? 2 : 1; this.credit(a.owner); return this.stop(x, "block", a.owner); }
        if (a.k === "plant" && this.inPlant(x.p, a)) {
          if (this.thorny(a)) { owner.entangledUntil = this.t + COMBO.thorns; this.emit({ k: "thorns", a: owner.id, b: a.owner, p: x.p }); }
          a.hits -= x.grab ? 3 : 1; this.credit(a.owner); return this.stop(x, "plant", a.owner);
        }
      }
      if (this.fly && dist(x.p, this.fly.p) < FIREFLY.radius + TONGUE.radius) return this.catchFly(x, owner);
      for (const p of this.players.values()) if (this.touches(x, p, owner)) { this.hit(owner, p, x); return false; }
      if (x.l >= TONGUE.range) return this.stop(x, "miss");
    }
    return true;
  }

  stop(x, s, b = 0) { this.emit({ k: "stop", a: x.owner, b, s, p: x.p }); return false; }
  credit(id) { const o = this.players.get(id); if (o) o.blocks++; }
  inDome(q, a) { return dist(q, a.p) < a.r; }

  /** Mur végétal : dalle verticale de 1,4 m de large, face au tireur. */
  inPlant(q, a) {
    const dx = q.x - a.p.x, dz = q.z - a.p.z, s = Math.sin(a.y), c = Math.cos(a.y);
    return Math.abs(dx * c - dz * s) < a.r && Math.abs(dx * s + dz * c) < 0.15 && q.y < a.p.y + a.h;
  }

  touches(x, p, owner) {
    if (p === owner || !p.alive || !p.pos || p.safeUntil > this.t || this.isLost(p)) return false;
    if (!this.options.friendly && p.team === owner.team) return false;
    const low = this.arena.floor, high = Math.max(low + 0.8, p.pos.y + 0.1);
    const y = Math.min(high, Math.max(low, x.p.y));
    return Math.hypot(x.p.x - p.pos.x, x.p.y - y, x.p.z - p.pos.z) < COMMON.bodyRadius + TONGUE.radius;
  }

  hit(owner, p, x) {
    if (p.shieldUntil > this.t && p.shieldHits > 0) {
      if (!x.grab) {
        if (this.t - p.shieldAt <= PARRY.window && (!p.bot || this.random() < 0.25)) {        // un robot ne réussit pas chaque contre
          p.blocks++;
          p.cd.tongue = 0;
          owner.cd.tongue = owner.cdMax.tongue = Math.max(owner.cd.tongue, PARRY.penalty * this.options.cooldown);
          this.emit({ k: "stop", a: owner.id, b: p.id, s: "parry", p: x.p });
          return;
        }
        if (--p.shieldHits <= 0) p.shieldUntil = 0;
        p.blocks++;
        this.emit({ k: "stop", a: owner.id, b: p.id, s: "block", p: x.p });
        return;
      }
      p.shieldUntil = 0;
      this.emit({ k: "break", a: owner.id, b: p.id, p: x.p });
    }
    const combo = this.revealedFor(owner, p);
    const dmg = (x.grab ? TONGUE.grabDamage : TONGUE.damage) + (x.ambush ? AMBUSH.bonus : 0) + combo;
    p.hp = Math.max(0, p.hp - dmg);
    p.camoUntil = 0;
    if (x.grab) p.entangledUntil = this.t + TONGUE.entangle; else p.slowUntil = this.t + TONGUE.slow;
    this.emit({ k: "hit", a: owner.id, b: p.id, n: dmg, s: x.ambush ? "ambush" : combo ? "combo" : x.grab ? "grab" : "", p: x.p });
    if (p.hp <= 0) this.kill(p, owner);
  }

  kill(p, by) {
    p.alive = false;
    p.hp = 0;
    p.deaths++;
    p.respawnAt = this.t + this.options.respawnDelay;
    if (by) {
      by.kills++;
      if (by.team !== p.team) this.scores.set(by.team, (this.scores.get(by.team) || 0) + 1);
    }
    this.emit({ k: "kill", a: by?.id || 0, b: p.id });
  }

  checkRoundEnd() {
    const all = [...this.players.values()], teams = [...new Set(all.map(p => p.team))];
    const timeUp = this.t >= this.phaseEnd;
    let winner = null;
    if (this.mode.respawn) {
      const rank = teams.map(t => [t, this.scores.get(t) || 0]).sort((a, b) => b[1] - a[1]);
      if (!timeUp && !(this.mode.score && rank[0][1] >= this.mode.score)) return;
      if (rank.length < 2 || rank[0][1] > rank[1][1]) winner = rank[0][0];
    } else {
      const standing = teams.filter(t => all.some(p => p.team === t && p.alive));
      if (standing.length > 1 && !timeUp) return;
      const rank = standing.map(t => [t, all.filter(p => p.team === t).reduce((n, p) => n + p.hp, 0)]).sort((a, b) => b[1] - a[1]);
      if (rank.length === 1 || (rank.length && rank[0][1] > rank[1][1])) winner = rank[0][0];
    }
    if (winner !== null) this.wins.set(winner, (this.wins.get(winner) || 0) + 1);
    this.lastWinner = winner ?? -1;
    this.tongues = [];
    this.emit({ k: "round", n: this.lastWinner });
    this.setPhase("roundEnd", 4);
  }

  // ------------------------------------------------------------------ ce que chaque téléphone a le droit de voir

  blocked(a, b) { return this.arena.rects.some(r => crossRect(a, b, r) >= 0); }

  /** Un adversaire entièrement caché par un mur réel n'est pas envoyé : un client modifié n'y gagne rien. */
  hidden(viewer, p) {
    if (!viewer.pos || !p.pos || !this.arena || p.team === viewer.team || this.phase === "lobby") return false;
    const chest = v(p.pos.x, (p.pos.y + this.arena.floor) / 2, p.pos.z);
    return this.blocked(viewer.pos, p.pos) && this.blocked(viewer.pos, chest);
  }

  marksFor(viewer) {
    const out = new Map();
    if (viewer.scanUntil > this.t) for (const m of viewer.marks) if (this.players.get(m.id)?.alive) out.set(m.id, { id: m.id, p: m.p, live: false });
    for (const c of this.players.values()) {
      if (c.team !== viewer.team || c.prismUntil <= this.t || !c.pos) continue;             // le Prisme profite à toute l'équipe
      for (const o of this.players.values())
        if (this.enemies(c, o) && o.alive && o.pos && dist(o.pos, c.pos) <= POWERS.caleane.range) out.set(o.id, { id: o.id, p: o.pos, live: true });
    }
    return [...out.values()];
  }

  // ------------------------------------------------------------------ robots (essai seul, ou places vides)

  think(p) {
    const a = this.arena;
    p.ai ||= { ang: this.random() * 6.28, dir: 1, next: 0.8, turn: 0, err: v() };
    if (!p.alive) return;
    let target = null, best = 1e9;
    for (const o of this.players.values()) if (this.enemies(p, o) && o.alive && o.pos && !this.isLost(o) && (o.camoUntil <= this.t || p.pos && this.revealedFor(p, o))) { const d = dist(o.pos, p.pos || v(a.cx, 0, a.cz)); if (d < best) { best = d; target = o; } }
    if (!p.pos && target) p.ai.ang = Math.atan2(a.cx - target.pos.x, a.cz - target.pos.z) + (p.id % 3 - 1) * 0.7;
    if (this.t > p.ai.turn) { p.ai.turn = this.t + 1.5 + this.random() * 2.5; p.ai.dir = this.random() < 0.5 ? -1 : 1; }
    const r = a.radius * 0.8;
    for (const o of this.players.values()) if (!o.bot && o.pos && p.pos && flat(o.pos, p.pos) < 1.6) {          // un robot ne vient jamais se coller à un joueur
      p.ai.dir = Math.sin(p.ai.ang - Math.atan2(o.pos.x - a.cx, o.pos.z - a.cz)) >= 0 ? 4 : -4; p.ai.turn = this.t + 0.4;
    }
    p.ai.ang += (p.ai.dir * 0.35 * DT) / r;                                                // 0,35 m/s : une cible lisible
    p.pos = v(a.cx + Math.sin(p.ai.ang) * r, a.floor + 1.25, a.cz + Math.cos(p.ai.ang) * r);
    p.poseAt = this.real;
    if (!target) return;
    p.fwd = norm(sub(add(v(target.pos.x, (target.pos.y + a.floor) / 2 + 0.2, target.pos.z), p.ai.err), p.pos));
    if (p.shieldUntil <= this.t && !p.ai.dodged && this.tongues.some(x => x.owner === target.id && !x.grab && dist(x.p, p.pos) < 2)) { p.ai.dodged = true; if (this.random() < 0.35) this.act(p, "shield"); }
    if (!this.tongues.length) p.ai.dodged = false;
    if (this.t < p.ai.next) return;
    p.ai.next = this.t + 1.3 + this.random() * 1.4;
    p.ai.err = v((this.random() - 0.5) * 1.1, (this.random() - 0.5) * 0.5, (this.random() - 0.5) * 1.1);
    if (this.fly && this.random() < 0.3 && dist(this.fly.p, p.pos) < TONGUE.range) {        // il convoite aussi la luciole
      p.fwd = norm(sub(add(this.fly.p, p.ai.err, 0.35), p.pos));
      if (!this.act(p, "tongue")) return;
    }
    const roll = this.random();
    if (roll < 0.18 && !this.act(p, "power")) return;
    if (roll < 0.24 && !this.act(p, "camo")) return;
    this.act(p, target.shieldUntil > this.t || roll > 0.88 ? "grab" : "tongue");
  }
}
