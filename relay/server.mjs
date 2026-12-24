// Relais WebSocket de Chaméléo : relie la télévision (jeu WebGL) et les téléphones-manettes à travers Internet.
// Sans dépendance (modules intégrés de Node ≥ 22) : serveur WebSocket minimal conforme à la RFC 6455 (messages texte).
//
// Salons : la télévision se connecte en hôte (?role=host) et reçoit un code de salon et une clé d'accès secrète ; les
// téléphones rejoignent ce salon (?role=phone&room=CODE&acces=CLE). Le relais transmet les messages dans les deux sens et
// signale à l'hôte l'ouverture et la fermeture de chaque téléphone avec un identifiant de connexion. Détails : README.md.
//
// En production, l'hébergeur termine le TLS (wss://) devant ce serveur ; pour un serveur à soi, TLS_CERT et TLS_KEY
// (chemins de fichiers PEM) le font servir directement en wss://.
import crypto from "node:crypto";
import fs from "node:fs";
import http from "node:http";
import https from "node:https";

const PORT = Number(process.env.PORT) || 8080;
const MAX_ROOMS = Number(process.env.MAX_ROOMS) || 500;
const MAX_PHONES = 8;                 // quatre caméléons, et de la marge pour les reconnexions
const MAX_MESSAGE = 16 * 1024;        // octets : les messages des manettes font quelques centaines d'octets
const RATE_PER_SECOND = 120;          // messages par connexion (une manette en envoie au plus une soixantaine par seconde)
const HOST_GRACE_MS = 60_000;         // la télévision qui recharge la page retrouve son salon (et ses téléphones) avec sa clé
const HEARTBEAT_MS = 25_000;          // ping régulier : les connexions mortes sont fermées, les hébergeurs ne coupent pas
const ALLOWED_ORIGINS = (process.env.ALLOWED_ORIGINS || "").split(",").map(s => s.trim()).filter(Boolean);
const GUID = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
const PING = `{"t":"ping"}`, PONG = `{"t":"pong"}`;   // signe de vie des manettes (controller.html)
const CODE_LETTERS = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // sans 0/O ni 1/I : se lit sans erreur sur une télévision

/** Une connexion WebSocket (côté serveur) : lecture des trames, envoi de texte, ping, fermeture. */
class Socket {
  constructor(raw, onText, onClose) {
    this.raw = raw;
    this.onText = onText;
    this.onClose = onClose;
    this.buffer = Buffer.alloc(0);
    this.fragments = null;
    this.alive = true;
    this.closed = false;
    this.tokens = RATE_PER_SECOND;
    this.lastRefill = Date.now();
    raw.setNoDelay(true);
    raw.on("data", chunk => this.read(chunk));
    raw.on("close", () => this.finish());
    raw.on("error", () => this.finish());
  }

  read(chunk) {
    this.buffer = Buffer.concat([this.buffer, chunk]);
    while (this.buffer.length >= 2 && !this.closed) {
      const b0 = this.buffer[0], b1 = this.buffer[1];
      const fin = (b0 & 0x80) !== 0, op = b0 & 0x0f, masked = (b1 & 0x80) !== 0;
      let length = b1 & 0x7f, offset = 2;
      if (!masked) return this.close(1002, "trame non masquée");
      if (length === 126) {
        if (this.buffer.length < 4) return;
        length = this.buffer.readUInt16BE(2);
        offset = 4;
      } else if (length === 127) return this.close(1009, "message trop long");
      if (length > MAX_MESSAGE) return this.close(1009, "message trop long");
      if (this.buffer.length < offset + 4 + length) return;
      const mask = this.buffer.subarray(offset, offset + 4);
      const payload = Buffer.from(this.buffer.subarray(offset + 4, offset + 4 + length));
      for (let i = 0; i < payload.length; i++) payload[i] ^= mask[i & 3];
      this.buffer = this.buffer.subarray(offset + 4 + length);
      this.frame(fin, op, payload);
    }
  }

  frame(fin, op, payload) {
    switch (op) {
      case 0x1:                                    // texte (éventuellement en plusieurs morceaux)
        if (fin) return this.deliver(payload);
        this.fragments = [payload];
        return;
      case 0x0:                                    // suite d'un message fragmenté
        if (!this.fragments) return this.close(1002, "suite sans début");
        this.fragments.push(payload);
        if (this.fragments.reduce((n, b) => n + b.length, 0) > MAX_MESSAGE) return this.close(1009, "message trop long");
        if (fin) { const whole = Buffer.concat(this.fragments); this.fragments = null; this.deliver(whole); }
        return;
      case 0x8: return this.close(1000, "");       // fermeture demandée par l'autre côté
      case 0x9: return this.write(0x8a, payload);   // ping -> pong
      case 0xa: this.alive = true; return;          // pong
      default: return this.close(1003, "texte seulement");
    }
  }

  deliver(payload) {
    const now = Date.now();
    this.tokens = Math.min(RATE_PER_SECOND, this.tokens + (now - this.lastRefill) * RATE_PER_SECOND / 1000);
    this.lastRefill = now;
    if (this.tokens < 1) return;                   // trop de messages : l'excédent est ignoré, la manette n'est pas coupée
    this.tokens -= 1;
    this.onText(payload.toString("utf8"));
  }

  write(first, payload) {
    if (this.closed || this.raw.destroyed) return;
    const n = payload.length;
    let head;
    if (n < 126) head = Buffer.from([first, n]);
    else if (n < 65536) head = Buffer.from([first, 126, n >> 8, n & 0xff]);
    else { head = Buffer.alloc(10); head[0] = first; head[1] = 127; head.writeBigUInt64BE(BigInt(n), 2); }
    this.raw.write(Buffer.concat([head, payload]));
  }

  send(text) { this.write(0x81, Buffer.from(text, "utf8")); }

  ping() {
    if (!this.alive) return this.raw.destroy();
    this.alive = false;
    this.write(0x89, Buffer.alloc(0));
  }

  close(code = 1000, reason = "") {
    if (this.closed) return;
    const why = Buffer.from(reason, "utf8").subarray(0, 120);
    this.write(0x88, Buffer.concat([Buffer.from([code >> 8, code & 0xff]), why]));
    this.closed = true;
    this.raw.end();
    this.finish();
  }

  finish() {
    if (this.done) return;
    this.done = true;
    this.closed = true;
    this.onClose();
  }
}

// ------------------------------------------------------------------ salons

/** code -> { code, key, acces, host, phones: Map(id -> Socket), nextId, graceTimer } */
const rooms = new Map();
const json = obj => JSON.stringify(obj);
const secret = bytes => crypto.randomBytes(bytes).toString("base64url");

function newCode() {
  for (;;) {
    let code = "";
    for (let i = 0; i < 4; i++) code += CODE_LETTERS[crypto.randomInt(CODE_LETTERS.length)];
    if (!rooms.has(code)) return code;
  }
}

/** Télévision : nouveau salon, ou salon retrouvé avec sa clé (page rechargée) ; ses téléphones restent connectés. */
function hostLink(url) {
  const wanted = (url.searchParams.get("room") || "").toUpperCase();
  const key = url.searchParams.get("key") || "";
  let room = rooms.get(wanted);
  if (!(room && !room.host && key && key === room.key)) {
    if (rooms.size >= MAX_ROOMS) return { refuse: [1013, "relais plein"] };
    room = { code: newCode(), key: secret(18), acces: secret(9), host: null, phones: new Map(), nextId: 1, graceTimer: null };
    rooms.set(room.code, room);
  }
  return {
    open(sock) {
      clearTimeout(room.graceTimer);
      room.host = sock;
      sock.send(json({ t: "room", code: room.code, acces: room.acces, key: room.key }));
      for (const id of room.phones.keys()) sock.send(json({ t: "open", id }));
      for (const p of room.phones.values()) p.send(json({ t: "relay", state: "host-back" }));   // les manettes se représentent
    },
    text(raw) {
      let m;
      try { m = JSON.parse(raw); } catch { return; }
      if (!m || typeof m !== "object") return;
      if (m.t === "send" && typeof m.data === "string") room.phones.get(m.id)?.send(m.data);
      else if (m.t === "broadcast" && typeof m.data === "string") for (const p of room.phones.values()) p.send(m.data);
      else if (m.t === "close") room.phones.get(m.id)?.close(4000, "déconnecté par la partie");
    },
    closed(sock) {
      if (room.host !== sock) return;
      room.host = null;
      room.graceTimer = setTimeout(() => {
        for (const p of room.phones.values()) p.close(4001, "la partie est terminée");
        rooms.delete(room.code);
      }, HOST_GRACE_MS);
    },
  };
}

/** Téléphone : seulement avec le code ET la clé d'accès du salon (on ne rejoint pas une autre partie en devinant un code). */
function phoneLink(url) {
  const room = rooms.get((url.searchParams.get("room") || "").toUpperCase());
  if (!room || url.searchParams.get("acces") !== room.acces) return { refuse: [4004, "salon introuvable"] };
  if (room.phones.size >= MAX_PHONES) return { refuse: [4005, "salon complet"] };
  const id = room.nextId++;
  return {
    open(sock) {
      room.phones.set(id, sock);
      room.host?.send(json({ t: "open", id }));
    },
    text(raw) {
      if (raw === PING) room.phones.get(id)?.send(PONG);        // signe de vie : le relais répond lui-même, le jeu peut être en train de charger
      else room.host?.send(json({ t: "msg", id, data: raw }));
    },
    closed() {
      if (room.phones.delete(id)) room.host?.send(json({ t: "close", id }));
    },
  };
}

// ------------------------------------------------------------------ serveur HTTP + passage en WebSocket

function page(req, res) {
  res.writeHead(200, { "content-type": "text/plain; charset=utf-8", "cache-control": "no-store", "access-control-allow-origin": "*" });
  res.end(`Relais Chaméléo : ok (${rooms.size} salon${rooms.size > 1 ? "s" : ""})\n`);
}

const tls = process.env.TLS_CERT && process.env.TLS_KEY;
const server = tls
  ? https.createServer({ cert: fs.readFileSync(process.env.TLS_CERT), key: fs.readFileSync(process.env.TLS_KEY) }, page)
  : http.createServer(page);

server.on("upgrade", (req, raw) => {
  const key = req.headers["sec-websocket-key"];
  const origin = req.headers.origin || "";
  if (!key || (req.headers.upgrade || "").toLowerCase() !== "websocket" || (ALLOWED_ORIGINS.length && !ALLOWED_ORIGINS.includes(origin))) {
    raw.end("HTTP/1.1 400 Bad Request\r\n\r\n");
    return;
  }
  const url = new URL(req.url, "http://relais");
  const role = url.searchParams.get("role");
  const link = role === "host" ? hostLink(url) : role === "phone" ? phoneLink(url) : { refuse: [4000, "rôle inconnu"] };
  const accept = crypto.createHash("sha1").update(key + GUID).digest("base64");
  raw.write(`HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ${accept}\r\n\r\n`);
  const sock = new Socket(raw, text => link.text?.(text), () => link.closed?.(sock));
  if (link.refuse) {
    sock.send(json({ t: "error", m: link.refuse[1] }));
    sock.close(link.refuse[0], link.refuse[1]);
    return;
  }
  link.open(sock);
});

setInterval(() => {
  for (const room of rooms.values()) {
    room.host?.ping();
    for (const p of room.phones.values()) p.ping();
  }
}, HEARTBEAT_MS).unref();

server.listen(PORT, () => console.log(`Relais Chaméléo à l'écoute sur le port ${PORT}${tls ? " (wss direct)" : ""}`));

export { server, rooms };
