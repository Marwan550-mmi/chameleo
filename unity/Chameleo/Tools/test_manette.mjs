// Test du protocole des manettes contre le jeu lancé (accueil) : comme un téléphone, sans navigateur.
// Usage : node Tools/test_manette.mjs [hôte:port]
const host = process.argv[2] || '127.0.0.1:8765';
const log = [];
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
const next = await wait(m => m.t === 'lobby' && m.map && m.map.includes('Map 3'));
ok(!!next, `▶ : map suivante sélectionnée (« ${next?.map} »)`);
inbox.length = 0; send({ t: 'map', c: '-1' });
const back = await wait(m => m.t === 'lobby' && m.map && m.map.includes('Map 2'));
ok(!!back, `◀ : retour à la map 2 (« ${back?.map} »)`);
inbox.length = 0; send({ t: 'start' });
const started = await wait(m => (m.t === 'lobby' || m.t === 'state') && m.palier && m.palier !== "Salle d'attente", 15000);
ok(!!started, `partie lancée depuis le téléphone (« ${started?.palier} »)`);
for (let i = 0; i < 20; i++) { send({ t: 'in', x: 0.6, y: 0.8, b: i % 5 === 0 ? 1 : 0 }); await new Promise(r => setTimeout(r, 100)); }
const state = await wait(m => m.t === 'state' && m.c === 'calea', 4000);
ok(!!state, `état de Caléa renvoyé au téléphone (état « ${state?.st} »)`);
ws.close();
console.log(log.join('\n'));
