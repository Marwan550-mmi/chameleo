// Découpe fidèle des SVG du kit HUD en sprites PNG, rendus par Chrome (CDP 9333).
// node kit.mjs boxes fichier.svg            → boîtes (unités SVG) de chaque enfant des groupes de premier niveau
// node kit.mjs render pieces.json dossier   → un PNG transparent par pièce + manifeste
import { readFileSync, writeFileSync } from 'node:fs';
import { page } from './cdp.mjs';
const P = await page();
await P.go('about:blank');
await P.wait(400);
await P.send('Emulation.setDefaultBackgroundColorOverride', { color: { r: 0, g: 0, b: 0, a: 0 } });
const lib = `
window.loadSvg = (text) => {
  document.body.innerHTML = '';
  document.body.style.margin = '0';
  const doc = new DOMParser().parseFromString(text, 'image/svg+xml');
  const svg = document.importNode(doc.documentElement, true);
  const vb = svg.viewBox.baseVal;
  svg.setAttribute('width', vb.width); svg.setAttribute('height', vb.height);
  svg.style.position = 'absolute'; svg.style.left = '0px'; svg.style.top = '0px';
  document.body.appendChild(svg);
  return svg;
};
window.groups = (svg) => Array.from(svg.children).filter(e => e.tagName === 'g');
window.box = (els) => {
  let x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9;
  for (const e of els) { const r = e.getBoundingClientRect(); x0 = Math.min(x0, r.left); y0 = Math.min(y0, r.top); x1 = Math.max(x1, r.right); y1 = Math.max(y1, r.bottom); }
  return [x0, y0, x1 - x0, y1 - y0];
};
window.renderPiece = async (svg, piece, scale) => {
  const gs = groups(svg);
  const sel = piece.parts.map(([g, c]) => gs[g].children[c]);
  const b = piece.box || box(sel);
  const m = piece.margin ?? 4;
  const x = b[0] - m, y = b[1] - m, w = b[2] + 2 * m, h = b[3] + 2 * m;
  sel.forEach(e => { e.setAttribute('data-keep', '1'); e.querySelectorAll('*').forEach(k => k.setAttribute('data-keep', '1')); let p = e.parentElement; while (p && p !== svg) { p.setAttribute('data-anc', '1'); p = p.parentElement; } });
  const clone = svg.cloneNode(true);
  sel.forEach(e => { e.removeAttribute('data-keep'); e.querySelectorAll('*').forEach(k => k.removeAttribute('data-keep')); let p = e.parentElement; while (p && p !== svg) { p.removeAttribute('data-anc'); p = p.parentElement; } });
  for (const e of clone.querySelectorAll('*')) {
    if (e.closest('defs') || e.closest('style') || e.tagName === 'defs' || e.tagName === 'style' || e.tagName === 'metadata') continue;
    if (!e.hasAttribute('data-keep') && !e.hasAttribute('data-anc')) e.setAttribute('display', 'none');
  }
  (piece.override || []).forEach(([g, c, style]) => { const idx = groups(clone)[g]; idx.children[c].setAttribute('style', style); });
  clone.setAttribute('viewBox', x + ' ' + y + ' ' + w + ' ' + h);
  const W = Math.round(w * scale), H = Math.round(h * scale);
  clone.setAttribute('width', W); clone.setAttribute('height', H);
  clone.removeAttribute('style');
  const url = URL.createObjectURL(new Blob([new XMLSerializer().serializeToString(clone)], { type: 'image/svg+xml' }));
  const img = new Image(); img.src = url; await img.decode();
  let cv = document.createElement('canvas'); cv.width = W; cv.height = H;
  cv.getContext('2d').drawImage(img, 0, 0, W, H);
  let out = cv, border = null;
  if (piece.slice) {                       // 9 tranches : on garde les bords et une bande de 4 px au centre
    const keep = 4, cx = Math.floor((W - keep) / 2), cy = Math.floor((H - keep) / 2);
    // bords mesurés depuis la boîte sans marge ; -1 : coupe au milieu (côtés d'une pilule : la tangente y est verticale)
    let [l, bo, r, t] = piece.slice.map(v => v < 0 ? -1 : Math.round((v + m) * scale));
    if (l < 0) { l = cx; r = W - cx - keep; }
    if (t < 0) { t = cy; bo = H - cy - keep; }
    const sx = piece.sliceX === false ? null : [[0, l], [cx, keep], [W - r, r]];
    const sy = piece.sliceY === false ? null : [[0, t], [cy, keep], [H - bo, bo]];
    const cols = sx || [[0, W]], rows = sy || [[0, H]];
    const NW = cols.reduce((a, c) => a + c[1], 0), NH = rows.reduce((a, c) => a + c[1], 0);
    out = document.createElement('canvas'); out.width = NW; out.height = NH;
    const ctx = out.getContext('2d'); let dy = 0;
    for (const [ry, rh] of rows) { let dx = 0; for (const [rx, rw] of cols) { ctx.drawImage(cv, rx, ry, rw, rh, dx, dy, rw, rh); dx += rw; } dy += rh; }
    border = [sx ? l : 0, sy ? bo : 0, sx ? r : 0, sy ? t : 0];
  }
  URL.revokeObjectURL(url);
  return { name: piece.name, box: [x, y, w, h], size: [out.width, out.height], border, png: out.toDataURL('image/png').split(',')[1] };
};`;
await P.eval(lib);
const [mode, a1, a2] = process.argv.slice(2);
if (mode === 'boxes') {
  const svgText = readFileSync(a1, 'utf8');
  const r = await P.eval(`(() => { const svg = loadSvg(${JSON.stringify(svgText)}); return JSON.stringify(groups(svg).map((g, gi) => Array.from(g.children).map((c, ci) => [gi, ci, c.tagName, c.getAttribute('class'), box([c]).map(v => Math.round(v * 10) / 10)]))); })()`);
  for (const g of JSON.parse(r)) for (const c of g) console.log(JSON.stringify(c));
} else if (mode === 'render') {
  const spec = JSON.parse(readFileSync(a1, 'utf8'));
  const manifest = {};
  for (const sheet of spec.sheets) {
    const svgText = readFileSync(sheet.file, 'utf8');
    for (const piece of sheet.pieces) {
      const r = JSON.parse(await P.eval(`(async () => { const svg = loadSvg(${JSON.stringify(svgText)}); return JSON.stringify(await renderPiece(svg, ${JSON.stringify(piece)}, ${spec.scale})); })()`));
      writeFileSync(`${a2}/${r.name}.png`, Buffer.from(r.png, 'base64'));
      if (piece.shift) { r.box[0] += piece.shift[0]; r.box[1] += piece.shift[1]; }   // ramenée aux coordonnées de la planche forêt : mêmes positions sur toutes les maps
      manifest[r.name] = { box: r.box.map(v => Math.round(v * 100) / 100), size: r.size, border: r.border, scale: spec.scale };
      console.log(r.name, r.size.join('×'), r.border ? 'bords ' + r.border.join(',') : '', 'boîte', r.box.map(v => v.toFixed(1)).join(' '));
    }
  }
  writeFileSync(`${a2}/kit_manifeste.json`, JSON.stringify(manifest, null, 1));
}
P.close();
