// Test du protocole des manettes contre le jeu lancé (accueil) : comme un téléphone, sans navigateur.
// Usage : node Tools/test_manette.mjs [hôte:port]
const host = process.argv[2] || '127.0.0.1:8765';
const log = [];
const BTN_POWER = 4, BTN_CAMO = 8;   // mêmes bits que controller.html
const ok = (cond, label) => { log.push(`${cond ? 'OK ' : 'ÉCHEC'} ${label}`); if (!cond) process.exitCode = 1; };
const page = await fetch(`http://${host}/`).then(r => r.text()).catch(() => '');
ok(page.includes('mapPrev') && page.includes('Saut'), `page de la manette servie (${page.length} octets, boutons ◀ ▶ présents)`);
const ws = new WebSocket(`ws://${host}/ws`);
const inbox = [];
ws.onmessage = e => inbox.push(JSON.parse(e.data));
await new Promise((res, rej) => { ws.onopen = res; ws.onerror = rej; });
const wait = async (pred, ms = 6000) => { const t0 = Date.now(); while (Date.now() - t0 < ms) { const m = inbox.find(pred); if (m) return m; await new Promise(r => setTimeout(r, 50)); } return null; };
const send = o => ws.send(JSON.stringify(o));
send({ t: 'hello', token: '', name: 'Test' });
const lobby = await wait(m => m.t === 'lobby');
ok(!!lobby && lobby.slots?.length === 4, `salon reçu avec 4 caméléons (map affichée : « ${lobby?.map} »)`);
send({ t: 'pick', c: 'calea' });
ok(!!(await wait(m => m.t === 'lobby' && m.assigned === 'calea')), 'Caléa attribuée à ce téléphone');
inbox.length = 0; send({ t: 'map', c: '1' });
// le salon s'ouvre sur la map 1 (campagne de quatre maps depuis décembre 2026)
const next = await wait(m => m.t === 'lobby' && m.map && m.map.includes('Map 2'));
ok(!!next, `▶ : map suivante sélectionnée (« ${next?.map} »)`);
inbox.length = 0; send({ t: 'map', c: '-1' });
const back = await wait(m => m.t === 'lobby' && m.map && m.map.includes('Map 1'));
ok(!!back, `◀ : retour à la map 1 (« ${back?.map} »)`);
// deuxième téléphone : même caméléon demandé en même temps → refusé ; un autre → accepté
const open = () => new Promise((res, rej) => { const w = new WebSocket(`ws://${host}/ws`); const box = [];
  w.onmessage = e => box.push(JSON.parse(e.data)); w.onopen = () => res({ w, box }); w.onerror = rej; });
const waitIn = async (box, pred, ms = 6000) => { const t0 = Date.now(); while (Date.now() - t0 < ms) { const m = box.find(pred); if (m) return m; await new Promise(r => setTimeout(r, 50)); } return null; };
const p2 = await open();
p2.w.send(JSON.stringify({ t: 'hello', token: '', name: 'Tom' }));
const l2 = await waitIn(p2.box, m => m.t === 'lobby');
p2.box.length = 0; p2.w.send(JSON.stringify({ t: 'pick', c: 'calea' }));
const refused = await waitIn(p2.box, m => m.t === 'lobby');
ok(!!refused && !refused.assigned && refused.slots.find(x => x.key === 'calea')?.taken, 'Caléa déjà prise : refusée au second téléphone (pas de double attribution)');
p2.box.length = 0; p2.w.send(JSON.stringify({ t: 'pick', c: 'caleo' }));
ok(!!(await waitIn(p2.box, m => m.t === 'lobby' && m.assigned === 'caleo')), 'second téléphone : Caléo attribué');
// reconnexion : le téléphone se coupe puis revient avec son jeton → il retrouve son caméléon
const token2 = l2?.token; p2.w.close(); await new Promise(r => setTimeout(r, 800));
const p3 = await open();
p3.w.send(JSON.stringify({ t: 'hello', token: token2, name: 'Tom' }));
ok(!!(await waitIn(p3.box, m => m.t === 'lobby' && m.assigned === 'caleo')), 'reconnexion : Caléo retrouvé avec le même jeton');
// « prêt » : quand tous les joueurs sur téléphone sont prêts, la partie démarre seule après le compte à rebours
inbox.length = 0; send({ t: 'ready', c: '1' });
ok(!!(await wait(m => m.t === 'lobby' && m.ready === true)), 'Caléa se déclare prête (le salon le confirme)');
p3.w.send(JSON.stringify({ t: 'ready', c: '1' }));
const started = await wait(m => (m.t === 'lobby' || m.t === 'state') && m.palier && m.palier !== "Salle d'attente", 20000);
ok(!!started, `tout le monde est prêt : la partie démarre seule (« ${started?.palier} »)`);
setInterval(() => p3.w.readyState === 1 && p3.w.send(JSON.stringify({ t: 'in', x: 0, y: 0, b: 0 })), 1000).unref?.();
for (let i = 0; i < 20; i++) { send({ t: 'in', x: 0.6, y: 0.8, b: i % 5 === 0 ? 1 : 0 }); await new Promise(r => setTimeout(r, 100)); }
const state = await wait(m => m.t === 'state' && m.c === 'calea', 4000);
ok(!!state, `état de Caléa renvoyé au téléphone (état « ${state?.st} »)`);
// manette pure : pendant la partie, aucun texte de jeu n'arrive sur le téléphone (la télévision est le seul écran du jeu)
const texte = m => ['hint', 'palier', 'far', 'help', 'allyHelp', 'cdr', 'en'].filter(k => k in m && m[k] !== '' && m[k] !== false && m[k] !== 0);
ok(!!state && texte(state).length === 0 && 'cd' in state && 'lockCamo' in state, `état réduit aux boutons, sans texte de jeu (${state ? Object.keys(state).join(', ') : '—'})`);
// pouvoir de Caléa : une vibration arrive sur CE téléphone, sans aucun message
inbox.length = 0;
for (let i = 0; i < 4; i++) { send({ t: 'in', x: 0, y: 0, b: BTN_POWER }); await new Promise(r => setTimeout(r, 120)); }
send({ t: 'in', x: 0, y: 0, b: 0 });
const fx = await wait(m => m.t === 'fx', 5000);
ok(!!fx && fx.v >= 1 && fx.v <= 3 && !fx.m, `vibration après le pouvoir (force ${fx?.v}, liseré « ${fx?.k} »), sans texte`);
const cd = await wait(m => m.t === 'state' && m.c === 'calea' && m.cd > 0.05, 4000);
ok(!!cd, `anneau de recharge du bouton Pouvoir (${cd ? Math.round(cd.cd * 100) + ' %' : '—'})`);
// camouflage maintenu : le bouton passe à l'état « actif »
const t0 = Date.now(); let camo = null;
while (Date.now() - t0 < 1500) { send({ t: 'in', x: 0, y: 0, b: BTN_CAMO }); await new Promise(r => setTimeout(r, 100)); }
camo = inbox.filter(m => m.t === 'state' && m.c === 'calea').pop();
send({ t: 'in', x: 0, y: 0, b: 0 });
ok(!!camo && camo.camo === true, 'camouflage maintenu : bouton à l\'état actif');
const bavard = inbox.filter(m => (m.t === 'state' && texte(m).length) || (m.t === 'fx' && m.m));
ok(bavard.length === 0, `aucun texte de jeu reçu pendant la partie (${inbox.length} messages contrôlés)`);
ws.close(); p3.w.close();
console.log(log.join('\n'));
process.exit(process.exitCode ?? 0);
