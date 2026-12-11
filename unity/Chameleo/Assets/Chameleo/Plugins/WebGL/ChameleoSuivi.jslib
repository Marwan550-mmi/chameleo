// Lien avec le tableau de bord (SuiviDistant.cs) : adresse configurée et dernier état de la partie envoyé si la page se ferme.
mergeInto(LibraryManager.library, {
  // window.CHAMELEO_DASHBOARD (config.js) : autre adresse, ou "off" pour couper le lien ; vide = adresse par défaut.
  ChameleoSuiviAdresse: function () {
    var s = (typeof window.CHAMELEO_DASHBOARD === "string") ? window.CHAMELEO_DASHBOARD : "";
    var n = lengthBytesUTF8(s) + 1;
    var p = _malloc(n);
    stringToUTF8(s, p, n);
    return p;
  },

  // Unity ne peut plus rien envoyer une fois la page fermée : le navigateur s'en charge (sendBeacon). Texte vide = rien à envoyer.
  ChameleoSuiviDepart: function (urlPtr, textPtr) {
    var S = window.__chameleoSuivi;
    if (!S) {
      S = window.__chameleoSuivi = { url: "", text: "" };
      window.addEventListener("pagehide", function () {
        if (S.text && navigator.sendBeacon) navigator.sendBeacon(S.url, S.text);
        S.text = "";
      });
    }
    S.url = UTF8ToString(urlPtr);
    S.text = UTF8ToString(textPtr);
  }
});
