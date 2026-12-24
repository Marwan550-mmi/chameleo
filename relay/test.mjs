// Tests du relais (node --test relay/test.mjs) : un vrai relais sur un port libre, une « télévision » et des « téléphones »
// simulés avec le client WebSocket intégré à Node.
import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import fs from "node:fs";
import http from "node:http";
import test from "node:test";
import { fileURLToPath } from "node:url";
import vm from "node:vm";

const PORT = 18000 + Math.floor(Math.random() * 2000);
const BASE = `ws://127.0.0.1:${PORT}/`;
const relay = spawn(process.execPath, [fileURLToPath(new URL("./server.mjs", import.meta.url))], { env: { ...process.env, PORT: String(PORT) }, stdio: "pipe" });
await once(relay.stdout, "data");

function client(query, base = BASE) {
  const ws = new WebSocket(base + query);
  const box = [];
  const waiters = [];
  ws.onmessage = e => {
    const m = JSON.parse(e.data);
    const i = waiters.findIndex(w => w.match(m));
    if (i >= 0) waiters.splice(i, 1)[0].resolve(m); else box.push(m);
  };
  ws.next = (match = () => true, ms = 3000) => {
    const i = box.findIndex(match);
    if (i >= 0) return Promise.resolve(box.splice(i, 1)[0]);
    return new Promise((resolve, reject) => {
      const w = { match, resolve };
      waiters.push(w);
      setTimeout(() => { const k = waiters.indexOf(w); if (k >= 0) { waiters.splice(k, 1); reject(new Error("pas de message attendu")); } }, ms);
    });
  };
  ws.closed = new Promise(r => ws.addEventListener("close", e => r(e)));
  return ws;
}
const opened = ws => new Promise(r => ws.readyState === 1 ? r() : ws.addEventListener("open", () => r()));

test("la télévision ouvre un salon, deux téléphones le rejoignent et les messages passent dans les deux sens", async () => {
  const tv = client("?role=host");
  const room = await tv.next(m => m.t === "room");
  assert.match(room.code, /^[A-HJ-NP-Z2-9]{4}$/, "code de salon lisible");
  assert.ok(room.acces.length >= 10 && room.key.length >= 20, "clés d'accès et de reprise");
  const a = client(`?role=phone&room=${room.code}&acces=${room.acces}`);
  const b = client(`?role=phone&room=${room.code.toLowerCase()}&acces=${room.acces}`);
  const oa = await tv.next(m => m.t === "open"), ob = await tv.next(m => m.t === "open");
  assert.notEqual(oa.id, ob.id, "un identifiant par téléphone");
  await opened(a); await opened(b);
  a.send(JSON.stringify({ t: "hello", name: "Léa" }));
  const msg = await tv.next(m => m.t === "msg");
  assert.equal(msg.id, oa.id);
  assert.deepEqual(JSON.parse(msg.data), { t: "hello", name: "Léa" }, "message du téléphone transmis tel quel");
  tv.send(JSON.stringify({ t: "send", id: ob.id, data: JSON.stringify({ t: "lobby", slots: [] }) }));
  assert.equal((await b.next()).t, "lobby", "message de la télévision vers un seul téléphone");
  tv.send(JSON.stringify({ t: "broadcast", data: JSON.stringify({ t: "fx", v: 1 }) }));
  assert.equal((await a.next(m => m.t === "fx")).v, 1);
  assert.equal((await b.next(m => m.t === "fx")).v, 1, "diffusion à tous les téléphones");
  b.close();
  assert.equal((await tv.next(m => m.t === "close")).id, ob.id, "fermeture signalée avec l'identifiant");
  tv.send(JSON.stringify({ t: "close", id: oa.id }));
  assert.equal((await a.closed).code, 4000, "la partie peut déconnecter un téléphone");
  tv.close();
});

test("un code inconnu ou une clé d'accès fausse sont refusés", async () => {
  const tv = client("?role=host");
  const room = await tv.next(m => m.t === "room");
  const wrong = client(`?role=phone&room=${room.code}&acces=mauvaise`);
  assert.equal((await wrong.next(m => m.t === "error")).m, "salon introuvable");
  assert.equal((await wrong.closed).code, 4004);
  const none = client("?role=phone&room=ZZZZ&acces=x");
  assert.equal((await none.closed).code, 4004);
  tv.close();
});

test("la télévision qui recharge la page retrouve son salon et ses téléphones", async () => {
  const tv = client("?role=host");
  const room = await tv.next(m => m.t === "room");
  const p = client(`?role=phone&room=${room.code}&acces=${room.acces}`);
  const first = await tv.next(m => m.t === "open");
  tv.close();
  await tv.closed;
  const again = client(`?role=host&room=${room.code}&key=${room.key}`);
  const back = await again.next(m => m.t === "room");
  assert.equal(back.code, room.code, "même code de salon");
  assert.equal((await again.next(m => m.t === "open")).id, first.id, "le téléphone resté connecté est annoncé de nouveau");
  await opened(p);
  assert.equal((await p.next(m => m.t === "relay")).state, "host-back", "le téléphone est prévenu du retour de la télévision");
  p.send(JSON.stringify({ t: "input", x: 1 }));
  assert.equal(JSON.parse((await again.next(m => m.t === "msg")).data).x, 1, "et ses commandes arrivent");
  p.close(); again.close();
});

test("le relais répond lui-même au signe de vie d'une manette, sans déranger la télévision", async () => {
  const tv = client("?role=host");
  const room = await tv.next(m => m.t === "room");
  const p = client(`?role=phone&room=${room.code}&acces=${room.acces}`);
  await tv.next(m => m.t === "open");
  await opened(p);
  p.send(JSON.stringify({ t: "ping" }));
  assert.equal((await p.next()).t, "pong");
  await assert.rejects(tv.next(m => m.t === "msg", 300), "la télévision ne reçoit rien");
  tv.close();
  await tv.closed;
  p.send(JSON.stringify({ t: "ping" }));
  assert.equal((await p.next(m => m.t === "pong")).t, "pong", "même quand la page du jeu se recharge");
  p.close();
});

// ---- partie à la maison (partie-locale.mjs)

const GAME = PORT + 2000, LOCAL = PORT + 4000;
const home = spawn(process.execPath, [fileURLToPath(new URL("./partie-locale.mjs", import.meta.url))],
  { env: { ...process.env, PORT: String(LOCAL), JEU_PORT: String(GAME), ADRESSE: "127.0.0.1", SITE: "" }, stdio: "pipe" });
const homeReady = (async () => { let said = ""; for await (const d of home.stdout) { said += d; if (said.includes("QR code")) return; } throw new Error("le lanceur s'est arrêté"); })();

/** Fichier servi par le lanceur, demandé comme le ferait une page ouverte à l'adresse « host ». */
const served = (path, host) => new Promise((resolve, reject) =>
  http.get({ host: "127.0.0.1", port: GAME, path, headers: { host } }, async r => { let body = ""; for await (const d of r) body += d; resolve({ status: r.statusCode, body }); }).on("error", reject));
const relayGiven = async host => { const window = {}; vm.runInNewContext((await served("/config.js", host)).body, { window }); return window.CHAMELEO_RELAY; };

test("partie locale : /config.js donne l'adresse du relais, le fichier du site reste vide", async () => {
  await homeReady;
  assert.equal(await relayGiven(`192.168.1.35:${GAME}`), `ws://192.168.1.35:${LOCAL}`, "la même adresse que la page ouverte");
  assert.equal(await relayGiven(`localhost:${GAME}`), "", "un QR code vers « localhost » ne mènerait nulle part");
  assert.equal(await relayGiven('x";alert(1);"'), "", "adresse douteuse refusée");
  const window = {};
  vm.runInNewContext(fs.readFileSync(new URL("../WebGL/site/config.js", import.meta.url), "utf8"), { window });
  assert.equal(window.CHAMELEO_RELAY, "", "aucun relais écrit dans le dépôt");
});

test("partie locale : une manette ouverte avec la seule adresse du QR code rejoint le salon", async () => {
  await homeReady;
  const tv = client("?role=host", `ws://127.0.0.1:${LOCAL}/`);
  const room = await tv.next(m => m.t === "room");
  const qr = new URL(`http://127.0.0.1:${GAME}/manette/?salon=${room.code}&acces=${encodeURIComponent(room.acces)}`);   // comme RelayTransport.JoinUrl
  const page = (await served(qr.pathname + qr.search, qr.host)).body;
  // ce que fait le navigateur : config.js, puis le vrai code de la manette qui choisit l'adresse de connexion
  const window = {}, config = new URL(/<script src="([^"]*config\.js)">/.exec(page)[1], qr);
  vm.runInNewContext((await served(config.pathname, config.host)).body, { window });
  const code = page.slice(page.indexOf("const PARAMS ="), page.indexOf("function connect()"));
  const address = vm.runInNewContext(`${code}; socketUrl()`, { window, location: qr, URLSearchParams, $: () => ({ style: {} }) });
  assert.ok(address.startsWith(`ws://127.0.0.1:${LOCAL}/`), `la manette vise le relais : ${address.split("?")[0]}`);
  const phone = client("", address);
  await tv.next(m => m.t === "open");
  await opened(phone);
  phone.close();
  tv.close();
});

test.after(() => { relay.kill(); home.kill(); });
