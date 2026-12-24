// Une partie à la maison, sans rien mettre en ligne : sert le jeu (WebGL/site), démarre le relais des téléphones et affiche
// l'adresse à ouvrir sur l'ordinateur. Les téléphones, sur le même Wi-Fi, scannent ensuite le QR code du jeu.
//   node relay/partie-locale.mjs            (Ctrl+C pour arrêter)
// Facultatif : JEU_PORT (8094), PORT du relais (8099), SITE (dossier du jeu), ADRESSE (IP de l'ordinateur si la bonne n'est pas trouvée).
import fs from "node:fs";
import http from "node:http";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const site = path.resolve(process.env.SITE || path.join(here, "../WebGL/site"));
const gamePort = Number(process.env.JEU_PORT) || 8094;
process.env.PORT ||= "8099";

const types = {
  ".html": "text/html; charset=utf-8", ".js": "text/javascript; charset=utf-8", ".css": "text/css", ".json": "application/json",
  ".wasm": "application/wasm", ".mp4": "video/mp4", ".png": "image/png", ".jpg": "image/jpeg", ".ico": "image/x-icon", ".woff2": "font/woff2",
};

const server = http.createServer((request, response) => {
  let name;
  try { name = decodeURIComponent(new URL(request.url, "http://local").pathname); } catch { response.writeHead(400).end(); return; }
  if (name.endsWith("/")) name += "index.html";
  if (name === "/config.js") {
    // le QR code ne porte pas l'adresse du relais : la manette la lit ici. Le fichier du site, lui, reste vide.
    // Par « localhost », le QR code mènerait les téléphones à eux-mêmes : pas de relais, sauf si ADRESSE le demande.
    const host = (request.headers.host || "").replace(/:\d+$/, "");
    const usable = /^[\w.-]+$/.test(host) && (!/^(localhost|127\.[\d.]+)$/i.test(host) || host === process.env.ADRESSE);
    const relay = usable ? `ws://${host}:${process.env.PORT}` : "";
    response.writeHead(200, { "Content-Type": types[".js"], "Cache-Control": "no-store" }).end(`window.CHAMELEO_RELAY = ${JSON.stringify(relay)};\n`);
    return;
  }
  const file = path.join(site, name);
  let info = null;
  if (file.startsWith(site + path.sep)) try { info = fs.statSync(file); } catch { /* absent */ }
  if (!info || !info.isFile()) { response.writeHead(404).end("Introuvable"); return; }
  const headers = { "Content-Type": types[path.extname(file).toLowerCase()] || "application/octet-stream", "Accept-Ranges": "bytes", "Cache-Control": "no-cache" };
  // lecture par morceaux : le navigateur en a besoin pour sauter à une page de l'histoire
  const range = /^bytes=(\d*)-(\d*)$/.exec(request.headers.range || "");
  let from = 0, to = info.size - 1, status = 200;
  if (range && (range[1] || range[2])) {
    if (range[1]) { from = Number(range[1]); if (range[2]) to = Math.min(to, Number(range[2])); }
    else from = Math.max(0, info.size - Number(range[2]));
    if (from > to) { response.writeHead(416, { "Content-Range": `bytes */${info.size}` }).end(); return; }
    status = 206;
    headers["Content-Range"] = `bytes ${from}-${to}/${info.size}`;
  }
  headers["Content-Length"] = info.size ? to - from + 1 : 0;
  response.writeHead(status, headers);
  if (request.method === "HEAD" || !info.size) { response.end(); return; }
  const stream = fs.createReadStream(file, { start: from, end: to });
  stream.on("error", () => response.destroy());
  response.on("close", () => stream.destroy());
  stream.pipe(response);
});

/** Adresse de l'ordinateur sur le réseau de la maison (Wi-Fi ou câble), pas celle des cartes virtuelles. */
function homeAddress() {
  const found = [];
  for (const [card, list] of Object.entries(os.networkInterfaces()))
    for (const a of list || [])
      if (a.family === "IPv4" && !a.internal && !a.address.startsWith("169.254."))
        found.push({ address: a.address, score: (/virtual|vethernet|vmware|wsl|hyper-v|docker|vpn|tailscale|radmin|hamachi/i.test(card) ? 0 : 2) + (/^(192\.168|10)\./.test(a.address) ? 1 : 0) });
  return found.sort((a, b) => b.score - a.score)[0]?.address || "localhost";
}

server.on("error", e => { console.error(e.code === "EADDRINUSE" ? `Le port ${gamePort} est déjà pris : une partie tourne peut-être déjà.` : e.message); process.exit(1); });
server.listen(gamePort, async () => {
  await import("./server.mjs");
  const ip = process.env.ADRESSE || homeAddress();
  console.log(`\n  Sur cet ordinateur, ouvre dans Chrome :\n\n      http://${ip}:${gamePort}/?relais=ws://${ip}:${process.env.PORT}\n\n  Puis scanne le QR code avec les téléphones (même Wi-Fi). Ctrl+C pour arrêter.\n`);
});
