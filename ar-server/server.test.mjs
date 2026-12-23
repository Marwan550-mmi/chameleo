import test from "node:test";
import assert from "node:assert/strict";
import { start } from "./server.mjs";

const wait = ms => new Promise(r => setTimeout(r, ms));
async function until(f, ms = 9000, what = "") { const t = Date.now(); while (!f()) { if (Date.now() - t > ms) throw new Error("délai dépassé : " + what); await wait(10); } }

class Phone {
  constructor(port, query) {
    this.port = port; this.bytes = 0; this.snaps = 0; this.ev = []; this.no = [];
    this.ws = new WebSocket(`ws://localhost:${port}/?v=1&${query}`);
    this.ws.onmessage = m => {
      const d = JSON.parse(m.data);
      if (d.t === "s") { this.s = d; this.snaps++; this.bytes += m.data.length; this.ev.push(...d.ev); } else if (d.t === "no") this.no.push(d.why); else this[d.t] = d;
    };
    this.ws.onclose = () => { this.closed = true; };
  }
  send(o) { if (this.ws.readyState === 1) this.ws.send(JSON.stringify(o)); }
  stand(ang, r) {
    clearInterval(this.timer);
    this.timer = setInterval(() => this.send({ t: "pose", trk: true, p: { x: Math.sin(ang) * r, y: 1.3, z: Math.cos(ang) * r }, f: { x: -Math.sin(ang), y: -0.1, z: -Math.cos(ang) } }), 50);
  }
  close() { clearInterval(this.timer); this.ws.close(); }
}
const arena = { t: "arena", floor: 0, cx: 0, cz: 0, radius: 3, rects: [] };

test("deux téléphones : salon, code, partie, coup reçu, coupure et retour à la même place", async () => {
  const srv = await start({ port: 0, discovery: false, log() {} });
  const a = new Phone(srv.port, "name=Ana"); await until(() => a.hello, 3000, "hello");
  const bad = new Phone(srv.port, "name=X&room=ZZZZ"); await until(() => bad.refus && bad.closed); assert.match(bad.refus.why, /aucune partie/);
  const b = new Phone(srv.port, `name=Bob&room=${a.hello.code.toLowerCase()}`); await until(() => b.hello);
  b.send({ t: "start" }); b.send({ ...arena, radius: 5 });                     // seul l'hôte décide
  await wait(120); assert.equal(a.lobby.hasArena, false);
  a.send(arena); a.stand(0, 2); b.stand(Math.PI, 2);
  for (const p of [a, b]) { p.send({ t: "aligned", ok: true }); p.send({ t: "ready", ok: true }); }
  await until(() => a.lobby?.block === "", 3000, "prêts"); a.send({ t: "start" });
  await until(() => a.s?.phase === "live", 9000, "live");
  a.send({ t: "act", a: "tongue" }); await until(() => b.s.hp === 80, 2000, "touché");
  assert.ok(b.ev.some(e => e.k === "hit" && e.a === a.hello.id));
  b.close(); await until(() => a.s.paused, 3000, "pause");
  const b2 = new Phone(srv.port, `name=Bob&room=${a.hello.code}&token=${b.hello.token}`); await until(() => b2.hello);
  assert.equal(b2.hello.id, b.hello.id); b2.stand(Math.PI, 2);
  await until(() => !a.s.paused, 6000, "reprise"); assert.equal(b2.s.hp, 80);
  a.close(); b2.close(); srv.stop();
});

test("huit téléphones, 4 contre 4 : tout le monde reçoit l'état, débit mesuré", async () => {
  const srv = await start({ port: 0, discovery: false, log() {} });
  const host = new Phone(srv.port, "name=J1"); await until(() => host.hello);
  const all = [host]; for (let i = 2; i <= 8; i++) all.push(new Phone(srv.port, `name=J${i}&room=${host.hello.code}`));
  await until(() => all.every(p => p.hello)); host.send({ t: "mode", id: "equipe" }); host.send(arena);
  const ninth = new Phone(srv.port, `name=J9&room=${host.hello.code}`); await until(() => ninth.refus); assert.match(ninth.refus.why, /complet/);
  all.forEach((p, i) => p.stand((i >> 1) * 0.6 + (i % 2) * Math.PI, 2.8));      // équipes face à face await wait(100);
  for (const p of all) { p.send({ t: "aligned", ok: true }); p.send({ t: "ready", ok: true }); }
  await until(() => host.lobby?.block === ""); host.send({ t: "start" }); await until(() => all.every(p => p.s?.phase === "live"));
  const n0 = all.map(p => [p.snaps, p.bytes]), t0 = Date.now();
  const fire = setInterval(() => all.forEach(p => p.send({ t: "act", a: "tongue" })), 100);
  await wait(3000); clearInterval(fire);
  const s = (Date.now() - t0) / 1000;
  all.forEach((p, i) => { const hz = (p.snaps - n0[i][0]) / s; assert.ok(hz > 13 && hz < 17, `${hz} Hz`); });
  console.log(`# débit par téléphone à 8 joueurs : ${((all[0].bytes - n0[0][1]) / s / 1024).toFixed(1)} Ko/s reçus`);
  const sum = p => p.s.scores.reduce((n, x) => n + x.score, 0); assert.ok(all.every(p => p.s.scores.length === 2)); assert.ok(sum(all[0]) >= 0);
  assert.ok(all.some(p => p.ev.some(e => e.k === "hit")), "des coups portent");
  all.forEach(p => p.close()); srv.stop();
});
