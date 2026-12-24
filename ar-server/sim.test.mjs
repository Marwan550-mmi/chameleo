import test from "node:test";
import assert from "node:assert/strict";
import { Match, v } from "./sim.mjs";
import { TICK, TONGUE, SHIELD, POWERS, COMMON, PARRY, AMBUSH, FIREFLY, COMBO } from "./rules.mjs";

const ARENA = { floor: 0, cx: 0, cz: 0, radius: 4, rects: [] };
const at = (m, p, x, z, tx, tz) => { const l = Math.hypot(tx - x, tz - z); p.at = () => m.pose(p, v(x, 1.3, z), v((tx - x) / l, -0.15, (tz - z) / l), true); p.at(); };
const run = (m, s) => { for (let i = 0; i < Math.round(s * TICK); i++) { for (const p of m.players.values()) p.at?.(); m.step(); } };
const wall = (x, z) => ({ c: v(x, 1, z), n: v(0, 0, 1), u: v(1, 0, 0), hu: 2, hw: 1.5 });

/** Duel lancé : Ana en z = -2, Bob en z = +2, face à face. */
function duel({ mode = "duel", arena = ARENA, chars = ["caleo", "calea"], custom } = {}) {
  const m = new Match({ random: () => 0.5 });
  const a = m.addPlayer("Ana"), b = m.addPlayer("Bob");
  assert.ok(m.setMode(mode, custom));
  m.setArena(arena); m.setChar(a, chars[0]); m.setChar(b, chars[1]);
  for (const p of [a, b]) { p.aligned = p.ready = true; }
  at(m, a, 0, -2, 0, 2); at(m, b, 0, 2, 0, -2);
  assert.equal(m.blocker(), ""); assert.ok(m.start());
  run(m, 4.2);
  assert.equal(m.phase, "live");
  return { m, a, b };
}

test("la partie ne part pas sans arène, sans repère ou sans « prêt »", () => {
  const m = new Match(); const a = m.addPlayer("A");
  assert.match(m.blocker(), /deux joueurs/);
  const b = m.addPlayer("B"); assert.match(m.blocker(), /arène/);
  m.setArena(ARENA); assert.match(m.blocker(), /repère/);
  a.aligned = b.aligned = true; assert.match(m.blocker(), /prêt/);
  a.ready = b.ready = true; assert.equal(m.blocker(), "");
});

test("la langue touche, enlève des points de vie et ralentit les recharges", () => {
  const { m, a, b } = duel();
  assert.equal(m.act(a, "tongue"), "");
  assert.equal(b.hp, 100, "le coup n'est pas instantané");
  run(m, 0.5);
  assert.equal(b.hp, 100 - TONGUE.damage);
  assert.equal(m.rate(b), TONGUE.slowFactor);
  assert.equal(a.hp, 100);
});

test("la recharge est appliquée par le serveur", () => {
  const { m, a, b } = duel();
  m.act(a, "tongue"); run(m, 0.5);
  for (let i = 0; i < 50; i++) assert.equal(m.act(a, "tongue"), "recharge");
  run(m, 0.6); assert.equal(m.act(a, "tongue"), ""); run(m, 0.5);
  assert.equal(b.hp, 100 - 2 * TONGUE.damage);
});

test("hors de portée ou mal visé : aucun dégât", () => {
  const { m, a, b } = duel();
  at(m, a, 0, -2, 3, 2); m.act(a, "tongue"); run(m, 0.6);
  assert.equal(b.hp, 100);
});

test("le bouclier bloque la langue ; la langue-grappin l'arrache et entrave", () => {
  const { m, a, b } = duel();
  m.act(b, "shield"); m.act(a, "tongue"); run(m, 0.5);
  assert.equal(b.hp, 100); assert.equal(b.blocks, 1);
  run(m, SHIELD.cooldown);
  assert.equal(m.act(b, "shield"), ""); m.act(a, "grab"); run(m, 0.6);
  assert.equal(b.hp, 100 - TONGUE.grabDamage); assert.equal(b.shieldUntil, 0);
  assert.equal(m.act(b, "power"), "entravé"); assert.equal(m.act(b, "tongue"), "");
});

test("contre parfait : bouclier au dernier moment, l'attaquant perd le tempo ; bouclier levé trop tôt : simple blocage", () => {
  const late = duel();
  late.m.act(late.a, "tongue"); late.m.act(late.b, "shield"); late.b.cd.tongue = 0.8; run(late.m, 0.4);
  assert.equal(late.b.hp, 100); assert.equal(late.b.shieldHits, SHIELD.hits, "le contre n'use pas le bouclier");
  assert.equal(late.b.cd.tongue, 0); assert.ok(late.a.cd.tongue > TONGUE.cooldown);
  assert.ok(late.m.takeEvents().some(e => e.s === "parry"));
  const early = duel();
  early.m.act(early.b, "shield"); run(early.m, PARRY.window + 0.1); early.m.act(early.a, "tongue"); run(early.m, 0.4);
  assert.equal(early.b.shieldHits, SHIELD.hits - 1); assert.ok(early.a.cd.tongue < TONGUE.cooldown);
});

test("attaque surprise : la langue tirée camouflé fait plus mal, une seule fois, et révèle", () => {
  const { m, a, b } = duel();
  m.act(a, "camo"); run(m, 0.3); m.act(a, "tongue"); assert.equal(a.camoUntil, 0); run(m, 0.5);
  assert.equal(b.hp, 100 - TONGUE.damage - AMBUSH.bonus);
  a.cd.tongue = 0; m.act(a, "tongue"); run(m, 0.5); assert.equal(b.hp, 100 - 2 * TONGUE.damage - AMBUSH.bonus);
});

test("luciole : apparaît loin des obstacles et des joueurs, soigne, recharge le pouvoir, rapporte un point, puis revient", () => {
  const { m, a, b } = duel({ mode: "equipe", arena: { ...ARENA, rects: [wall(0, 1)] } });
  let s = 3; m.random = () => (s = (s * 16807) % 2147483647) / 2147483647;
  run(m, FIREFLY.first + 0.1); assert.ok(m.fly);
  assert.ok(m.nearRect(m.fly.at, m.arena.rects[0]) >= FIREFLY.clear);
  for (const p of [a, b]) assert.ok(Math.hypot(p.pos.x - m.fly.at.x, p.pos.z - m.fly.at.z) >= 0.8);
  m.arena.rects = [];
  a.hp = 50; a.cd.power = a.cdMax.power = 10; b.at = () => m.pose(b, v(3.5, 1.3, 0), v(1, 0, 0), true); run(m, 0.6);
  a.at = () => { const f = m.fly?.p || v(0, 1, 5); const l = Math.hypot(f.x, f.y - 1.3, f.z + 2); m.pose(a, v(0, 1.3, -2), v(f.x / l, (f.y - 1.3) / l, (f.z + 2) / l), true); }; run(m, 0.1);
  assert.equal(m.act(a, "tongue"), ""); run(m, 0.6);
  assert.equal(m.fly, null); assert.equal(a.hp, 50 + FIREFLY.heal); assert.ok(a.cd.power < 5.1); assert.equal(m.scores.get(a.team), FIREFLY.score);
  run(m, FIREFLY.every + 0.2); assert.ok(m.fly); run(m, FIREFLY.life + 0.1); assert.equal(m.fly, null, "personne : elle repart");
});

/** 2 contre 2 : Ana (0,-2) et son équipière contre Bob (0,2) et le sien. */
function pairs(chars) {
  const m = new Match({ random: () => 0.5 });
  const [a, b, a2, b2] = ["Ana", "Bob", "Ada", "Ben"].map(n => m.addPlayer(n));
  m.setMode("equipe"); m.setArena(ARENA); [a, b, a2, b2].forEach((p, i) => { m.setChar(p, chars[i]); p.team = i % 2; p.aligned = p.ready = true; });
  at(m, a, 0, -2, 0, 2); at(m, b, 0, 2, 0, -2); at(m, a2, -3, -2, 0, 2); at(m, b2, 3, 2, 0, -2);
  assert.ok(m.start(), m.blocker()); run(m, 4.2); m.flyAt = 1e9;
  return { m, a, b, a2, b2 };
}

test("combo Prisme + langue : la cible révélée par un coéquipier prend plus ; mon propre Prisme, un peu moins", () => {
  const { m, a, b, a2 } = pairs(["calea", "caleo", "caleane", "caleon"]);
  m.act(a2, "power"); m.act(a, "tongue"); run(m, 0.5); assert.equal(b.hp, 100 - TONGUE.damage - COMBO.revealed);
  const solo = duel({ chars: ["caleane", "calea"] });
  solo.m.act(solo.a, "power"); solo.m.act(solo.a, "tongue"); run(solo.m, 0.5); assert.equal(solo.b.hp, 100 - TONGUE.damage - COMBO.own); assert.ok(COMBO.own < COMBO.revealed);
});

test("combo onde + mur végétal : des ronces entravent l'attaquant ; sans onde, le mur bloque seulement", () => {
  const plain = duel({ chars: ["calea", "caleon"] });
  plain.m.act(plain.b, "power"); plain.m.act(plain.a, "tongue"); run(plain.m, 0.5); assert.equal(plain.a.entangledUntil, 0);
  const { m, a, b, b2 } = pairs(["caleo", "caleon", "caleane", "calea"]);
  assert.equal(m.act(b, "power"), ""); at(m, b2, 3, 2, 0, 1); run(m, 0.1); assert.equal(m.act(b2, "power"), "");
  m.areas.find(x => x.k === "slow").p = { ...m.areas.find(x => x.k === "plant").p };
  assert.ok(m.thorny(m.areas.find(x => x.k === "plant")));
  m.act(a, "tongue"); run(m, 0.8); assert.equal(b.hp, 100); assert.ok(a.entangledUntil > 0);
  assert.ok(m.takeEvents().some(e => e.k === "thorns" && e.a === a.id));
});

test("un mur réel arrête la langue et masque l'adversaire", () => {
  const { m, a, b } = duel({ arena: { ...ARENA, rects: [wall(0, 0)] } });
  m.act(a, "tongue"); run(m, 0.6);
  assert.equal(b.hp, 100); assert.ok(m.hidden(a, b)); assert.ok(!m.hidden(a, a));
});

test("scan : position approximative et figée ; camouflage : invisible au scan, pas au Prisme", () => {
  const { m, a, b } = duel({ chars: ["caleane", "calea"], arena: { ...ARENA, rects: [wall(0, 0)] } });
  assert.equal(m.act(a, "scan"), "");
  const [k] = m.marksFor(a); assert.equal(k.id, b.id); assert.equal(k.live, false);
  assert.ok(Math.hypot(k.p.x - b.pos.x, k.p.z - b.pos.z) > 0.1);
  run(m, 3); assert.equal(m.marksFor(a).length, 0);
  m.act(b, "camo"); run(m, 0.1);
  a.cd.scan = 0; a.scanUntil = 0; m.act(a, "scan"); assert.equal(m.marksFor(a).length, 0);
  assert.equal(m.act(a, "power"), "");
  assert.deepEqual(m.marksFor(a).map(x => [x.id, x.live]), [[b.id, true]]);
});

test("Caléo : le dôme arrête trois langues puis tombe ; le grappin en retire deux", () => {
  const { m, a, b } = duel({ chars: ["calea", "caleo"] });
  m.act(b, "power"); at(m, a, 0, -2, 0, 2);
  const shots = [["tongue", 2]];
  for (const [w, hits] of shots) { a.cd.tongue = 0; m.act(a, w); run(m, 0.5); assert.equal(m.areas[0].hits, hits); }
  a.cd.tongue = 0; m.act(a, "grab"); run(m, 0.6); assert.equal(m.areas.length, 0); assert.equal(b.hp, 100);
  a.cd.tongue = 0; m.act(a, "tongue"); run(m, 0.5); assert.equal(b.hp, 80);
});

test("Caléa : l'onde freine les recharges et les langues adverses", () => {
  const flight = wave => {
    const { m, a, b } = duel();
    if (wave) { assert.equal(m.act(b, "power"), ""); run(m, 0.05); assert.equal(m.rate(a), POWERS.calea.factor); assert.equal(m.rate(b), 1); }
    m.act(a, "tongue");
    let ticks = 0; while (b.hp === 100 && ticks++ < 60) run(m, 1 / TICK);
    return ticks;
  };
  const free = flight(false), slowed = flight(true);
  assert.ok(slowed > free && slowed < 60, `${free} pas sans l'onde, ${slowed} avec`);
});

test("Caléon : le mur végétal bloque l'adversaire, laisse passer l'équipe, et le grappin le détruit", () => {
  const { m, a, b } = duel({ chars: ["calea", "caleon"] });
  assert.equal(m.act(b, "power"), "");
  m.act(a, "tongue"); run(m, 0.6); assert.equal(b.hp, 100); assert.equal(m.areas[0].hits, 2);
  m.act(b, "tongue"); run(m, 0.6); assert.equal(a.hp, 80);
  a.cd.tongue = 0; m.act(a, "grab"); run(m, 0.6); assert.equal(m.areas.length, 0);
});

test("duel : une élimination gagne la manche, deux manches gagnent la partie, puis retour au salon", () => {
  const { m, a, b } = duel();
  for (let round = 1; round <= 2; round++) {
    b.hp = 10; a.cd.tongue = 0; m.act(a, "tongue"); run(m, 0.5);
    assert.equal(m.phase, "roundEnd"); assert.equal(m.wins.get(a.team), round);
    run(m, 4.1 + (round < 2 ? 4.1 : 0));
  }
  assert.equal(m.phase, "over"); run(m, 12.2); assert.equal(m.phase, "lobby"); assert.equal(b.hp, 100);
});

test("équipes : réapparition protégée et score collectif", () => {
  const { m, a, b } = duel({ mode: "equipe" });
  b.hp = 10; m.act(a, "tongue"); run(m, 0.5);
  assert.equal(b.alive, false); assert.equal(m.scores.get(a.team), 1); assert.equal(m.act(b, "tongue"), "hors-jeu");
  run(m, COMMON.respawn + 0.1); assert.ok(b.alive); a.cd.tongue = 0; m.act(a, "tongue"); run(m, 0.5); assert.equal(b.hp, 100);
});

test("perte de suivi : pause du duel, chrono figé, puis reprise", () => {
  const { m, a, b } = duel();
  const keep = b.at; b.at = () => m.pose(b, null, null, false); run(m, 1);
  assert.ok(m.paused); const t = m.t; assert.equal(m.act(a, "tongue"), "attente"); run(m, 2); assert.equal(m.t, t);
  b.at = keep; run(m, 2.2); assert.equal(m.paused, false); assert.ok(m.t > t);
});

test("sécurité : courir, sortir de la zone ou se coller coupe les attaques", () => {
  const { m, a, b } = duel();
  let z = -2; a.at = () => { z += 3.5 / TICK * (z > 0 ? -1 : 1); m.pose(a, v(-3, 1.3, z), v(0, 0, 1), true); };
  run(m, 0.6); assert.equal(m.act(a, "tongue"), "vitesse");
  at(m, a, 0, -4.8, 0, 2); run(m, 2); assert.equal(m.act(a, "tongue"), "zone");
  at(m, a, 0, 1.4, 0, 2); run(m, 2); assert.equal(m.act(a, "tongue"), "distance"); assert.equal(b.hp, 100);
});

test("données invalides : ignorées sans planter", () => {
  const { m, a } = duel();
  for (const bad of [null, {}, { x: NaN, y: 0, z: 0 }, { x: 1e9, y: 0, z: 0 }, "x"]) { a.at = null; m.pose(a, bad, bad, true); assert.equal(a.trk, false); }
  assert.equal(m.act(a, "__proto__"), "inconnu"); assert.equal(m.setChar(a, "toString"), false);
  const l = new Match(); l.addPlayer("<b>\u0007x</b>"); assert.equal([...l.players.values()][0].name, "bx/b");
  assert.ok(l.setArena({ radius: 999, rects: [{ c: 3 }, null, wall(0, 0)].filter(Boolean) })); assert.equal(l.arena.radius, 6); assert.equal(l.arena.rects.length, 1);
});

test("créatif : réglages bornés et pouvoirs désactivables", () => {
  const { m, a } = duel({ mode: "creatif", custom: { hp: 9999, cooldown: 0, time: 45, off: ["shield", "tongue"], rounds: 3 } });
  assert.equal(a.hp, 300); assert.equal(m.options.cooldown, 0.25); assert.equal(m.mode.time, 45);
  assert.equal(m.act(a, "shield"), "désactivé"); assert.equal(m.act(a, "tongue"), "");
});

for (const mode of ["equipe", "melee", "survie"]) test(`huit robots vont au bout d'une partie (${mode})`, () => {
  let s = 7; const m = new Match({ random: () => (s = (s * 16807) % 2147483647) / 2147483647 });
  for (let i = 0; i < 8; i++) assert.ok(m.addPlayer("R" + i, true));
  assert.equal(m.addPlayer("neuf"), null);
  m.setMode(mode); m.setArena({ ...ARENA, rects: [wall(0, 0.5)] });
  m.players.get(1).bot = false; m.players.get(1).aligned = m.players.get(1).ready = true;         // un humain immobile
  at(m, m.players.get(1), 0, -2, 0, 2);
  assert.ok(m.start(), m.blocker());
  let hits = 0, guard = 0;
  while (m.phase !== "over" && guard++ < TICK * 900) { m.players.get(1).at(); m.step(); hits += m.takeEvents().filter(e => e.k === "hit").length; }
  assert.equal(m.phase, "over"); assert.ok(hits > 10, `${hits} coups`);
  for (const p of m.players.values()) assert.ok(p.hp >= 0 && p.hp <= 100);
});
