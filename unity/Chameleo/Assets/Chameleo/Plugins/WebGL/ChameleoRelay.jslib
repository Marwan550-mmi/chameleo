// Connexion de la télévision (jeu WebGL) au relais des téléphones : WebSocket du navigateur, messages reçus mis en file et lus
// par Unity à chaque image (RelayTransport.cs). Aucune bibliothèque externe.
mergeInto(LibraryManager.library, {
  ChameleoRelayConnect: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    var R = window.__chameleoRelay || (window.__chameleoRelay = { queue: [], ws: null, state: 0 });
    if (R.ws) { try { R.ws.onclose = null; R.ws.close(); } catch (e) {} }
    R.state = 1;                                            // 1 : connexion en cours, 2 : ouverte, 3 : fermée
    var ws;
    try { ws = new WebSocket(url); } catch (e) { R.state = 3; return; }
    R.ws = ws;
    ws.onopen = function () { if (R.ws === ws) R.state = 2; };
    ws.onmessage = function (e) { if (typeof e.data === "string") R.queue.push(e.data); };
    ws.onclose = function () { if (R.ws === ws) R.state = 3; };
    ws.onerror = function () {};
  },

  ChameleoRelayState: function () {
    var R = window.__chameleoRelay;
    return R ? R.state : 0;
  },

  ChameleoRelayPoll: function () {
    var R = window.__chameleoRelay;
    if (!R || R.queue.length === 0) return 0;
    var s = R.queue.shift();
    var n = lengthBytesUTF8(s) + 1;
    var p = _malloc(n);
    stringToUTF8(s, p, n);
    return p;
  },

  ChameleoRelaySend: function (textPtr) {
    var R = window.__chameleoRelay;
    if (R && R.ws && R.ws.readyState === 1) R.ws.send(UTF8ToString(textPtr));
  },

  ChameleoPageUrl: function () {
    var s = window.location.href;
    var n = lengthBytesUTF8(s) + 1;
    var p = _malloc(n);
    stringToUTF8(s, p, n);
    return p;
  },

  ChameleoRelayConfigured: function () {
    var s = (typeof window.CHAMELEO_RELAY === "string") ? window.CHAMELEO_RELAY : "";
    var n = lengthBytesUTF8(s) + 1;
    var p = _malloc(n);
    stringToUTF8(s, p, n);
    return p;
  }
});
