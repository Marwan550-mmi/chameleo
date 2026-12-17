// Pilote minimal de Chrome par le protocole DevTools (port 9333) : une page, des évaluations, des touches, des captures.
import { writeFileSync } from 'node:fs';
export async function page(match = '') {
  const list = await (await fetch('http://127.0.0.1:9333/json')).json();
  let t = list.find(x => x.type === 'page' && x.url.includes(match)) || list.find(x => x.type === 'page');
  const ws = new WebSocket(t.webSocketDebuggerUrl);
  await new Promise(r => ws.addEventListener('open', r, { once: true }));
  let id = 0; const waiting = new Map(); const logs = [];
  ws.addEventListener('message', ev => {
    const m = JSON.parse(ev.data);
    if (m.id && waiting.has(m.id)) { waiting.get(m.id)(m); waiting.delete(m.id); }
    else if (m.method === 'Runtime.consoleAPICalled') logs.push({ t: Date.now(), type: m.params.type, text: m.params.args.map(a => a.value ?? a.description ?? '').join(' ') });
    else if (m.method === 'Runtime.exceptionThrown') logs.push({ t: Date.now(), type: 'exception', text: m.params.exceptionDetails.text + ' ' + (m.params.exceptionDetails.exception?.description || '') });
  });
  const send = (method, params = {}) => new Promise(r => { const i = ++id; waiting.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });
  await send('Runtime.enable'); await send('Page.enable');
  const P = {
    send, logs,
    async eval(expr) { const r = await send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true }); return r.result?.result?.value ?? r.result?.exceptionDetails?.text; },
    async go(url, initScript) {
      if (initScript) await send('Page.addScriptToEvaluateOnNewDocument', { source: initScript });
      await send('Page.navigate', { url });
    },
    async key(code, key, holdMs = 400) {
      const vk = { Enter: 13, Space: 32, Escape: 27, KeyC: 67, KeyE: 69, KeyF: 70, ArrowLeft: 37, ArrowRight: 39, ArrowUp: 38, ArrowDown: 40, ShiftLeft: 16 }[code] || 0;
      await send('Input.dispatchKeyEvent', { type: 'rawKeyDown', code, key, windowsVirtualKeyCode: vk });
      await new Promise(r => setTimeout(r, holdMs));
      await send('Input.dispatchKeyEvent', { type: 'keyUp', code, key, windowsVirtualKeyCode: vk });
    },
    async down(code, key) { await send('Input.dispatchKeyEvent', { type: 'rawKeyDown', code, key }); },
    async up(code, key) { await send('Input.dispatchKeyEvent', { type: 'keyUp', code, key }); },
    async shot(path, quality = 60) { const r = await send('Page.captureScreenshot', { format: 'jpeg', quality }); writeFileSync(path, Buffer.from(r.result.data, 'base64')); return path; },
    wait: ms => new Promise(r => setTimeout(r, ms)),
    close() { ws.close(); },
  };
  return P;
}
