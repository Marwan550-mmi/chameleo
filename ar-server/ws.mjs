// Connexion WebSocket (RFC 6455, texte), reprise telle quelle du relais des manettes (relay/server.mjs) : ce fichier en est
// une copie pour que le mode AR ne puisse pas casser le relais déjà en service.
import crypto from "node:crypto";
const MAX_MESSAGE = 16 * 1024;
const RATE_PER_SECOND = 90;
const GUID = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

/** Une connexion WebSocket (côté serveur) : lecture des trames, envoi de texte, ping, fermeture. */
export class Socket {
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

/** Réponse d'ouverture ; renvoie faux si la demande n'est pas un WebSocket. */
export function handshake(req, raw) {
  const key = req.headers["sec-websocket-key"];
  if (!key || (req.headers.upgrade || "").toLowerCase() !== "websocket") { raw.end("HTTP/1.1 400 Bad Request\r\n\r\n"); return false; }
  const accept = crypto.createHash("sha1").update(key + GUID).digest("base64");
  raw.write(`HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ${accept}\r\n\r\n`);
  return true;
}
