"""
Intègre dans la page de la manette (Resources/Chameleo/controller.html) tout ce qu'elle affiche, pour qu'elle fonctionne
sans connexion internet sur le Wi-Fi de la maison :
  - les polices du jeu (Fredoka, Nunito) et les icônes (sous-ensemble Phosphor), en base64 ;
  - les portraits des caméléons (rendus par UIAssetsBuilder dans Tools/manette) et les vignettes des mondes.

Usage (depuis unity/Chameleo) :
  python3 Tools/integrer_manette.py                     # met à jour controller.html
  python3 Tools/integrer_manette.py --maquette FICHIER  # écrit aussi une maquette autonome (faux serveur) pour les captures
"""
import base64
import json
import os
import re
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PAGE = os.path.join(ROOT, "Assets/Chameleo/Resources/Chameleo/controller.html")
FONTS = os.path.join(ROOT, "Assets/Chameleo/Fonts")
PHONE = os.path.join(ROOT, "Tools/manette")
WORLDS = os.path.join(ROOT, "Assets/Chameleo/Resources/Chameleo/Mondes")
POSES = os.path.join(ROOT, "Assets/Chameleo/Resources/Chameleo/Accueil")   # rendus en pied de l'équipe (refonte du 18/12)


def webp(path, height, quality=80):
    """Rendu détouré réduit en WebP (cwebp), renvoyé en data URI : la transparence est gardée."""
    with tempfile.TemporaryDirectory() as tmp:
        out = os.path.join(tmp, "image.webp")
        subprocess.run(["cwebp", "-quiet", "-q", str(quality), "-alpha_q", "90", "-resize", "0", str(height), path, "-o", out], check=True)
        return "data:image/webp;base64," + b64(out)


def b64(path):
    with open(path, "rb") as f:
        return base64.b64encode(f.read()).decode("ascii")


def jpeg(path, width, quality=78):
    """Image réduite en JPEG (outil sips de macOS), renvoyée en data URI."""
    with tempfile.TemporaryDirectory() as tmp:
        out = os.path.join(tmp, "image.jpg")
        subprocess.run(["sips", "-s", "format", "jpeg", "-s", "formatOptions", str(quality), "-Z", str(width), path, "--out", out],
                       check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        return "data:image/jpeg;base64," + b64(out)


def fonts_css():
    faces = [("Fredoka", "Fredoka-SemiBold.ttf", 600), ("Nunito", "Nunito-Bold.ttf", 700), ("Nunito", "Nunito-Bold.ttf", 800),
             ("Nunito", "Nunito-Bold.ttf", 900), ("ChameleoIcones", "ChameleoIcones.ttf", 400)]
    css = []
    for family, file, weight in faces:
        data = b64(os.path.join(FONTS, file))
        css.append(f"@font-face{{font-family:'{family}';font-weight:{weight};font-display:block;src:url(data:font/ttf;base64,{data}) format('truetype');}}")
    return "\n".join(css)


def resources_js():
    portraits = {}
    for name in sorted(os.listdir(PHONE)):
        m = re.match(r"portrait_(\w+)\.png$", name)
        if m:
            portraits[m.group(1)] = jpeg(os.path.join(PHONE, name), 160)
    worlds = {}
    for name in sorted(os.listdir(WORLDS)):
        if name.endswith(".jpg"):
            worlds[name[:-4]] = jpeg(os.path.join(WORLDS, name), 520, 74)
    poses = {}
    for key, file in (("caleo", "Caleo"), ("calea", "Calea"), ("caleon", "Caleon"), ("caleane", "Caleane")):
        path = os.path.join(POSES, f"Pose_{file}.png")
        if os.path.exists(path):
            poses[key] = webp(path, 420)
    return "const ASSETS = " + json.dumps({"portraits": portraits, "worlds": worlds, "poses": poses}, separators=(",", ":")) + ";"


def replace(text, start, end, content):
    i, j = text.index(start) + len(start), text.index(end)
    return text[:i] + content + text[j:]


def main():
    with open(PAGE, encoding="utf-8") as f:
        page = f.read()
    page = replace(page, "/*@POLICES*/", "/*@FIN_POLICES*/", fonts_css())
    page = replace(page, "/*@RESSOURCES*/", "/*@FIN_RESSOURCES*/", " " + resources_js() + " ")
    with open(PAGE, "w", encoding="utf-8") as f:
        f.write(page)
    print(f"controller.html : {len(page) // 1024} Ko")
    if "--maquette" in sys.argv:
        out = sys.argv[sys.argv.index("--maquette") + 1]
        with open(out, "w", encoding="utf-8") as f:
            f.write(page.replace("<script>\n(() => {", MOCK + "<script>\n(() => {", 1))
        print("maquette :", out)


# Faux serveur pour les captures : l'adresse de la page choisit l'écran, ex. maquette.html#calea-salon-pret
MOCK = r"""<script>
(() => {
  const [who, screen, extra] = decodeURIComponent(location.hash.slice(1)).split('-');
  try { localStorage.setItem('chameleo.name', 'Léa'); } catch (e) {}
  const slots = [
    { key:'caleo', name:'Caléo', role:'Le Protecteur', power:'Force', color:'#FF8C26', taken:who !== 'caleo', owner:'Tom', ready:true },
    { key:'calea', name:'Caléa', role:'La Vigilante', power:'Anticiper le danger', color:'#3F8CFF', taken:false, owner: who === 'calea' ? 'Léa' : '', ready: extra === 'pret' },
    { key:'caleon', name:'Caléon', role:'Le Gardien', power:'Bouclier', color:'#4FD95A', taken:false, owner:'' },
    { key:'caleane', name:'Caléane', role:'La Rêveuse', power:'Révéler', color:'#B36BFF', taken:false, owner:'' } ];
  window.WebSocket = class { constructor() { this.readyState = 1; setTimeout(() => {
      if (screen === 'connexion') { this.onclose && this.onclose(); return; }
      this.onopen && this.onopen();
      const pad = screen === 'manette';
      this.onmessage({ data: JSON.stringify({ t:'lobby', token:'demo', assigned: who === 'aucun' ? '' : who, slots, ready: extra === 'pret',
        map:'Map 3 — Les grottes de cristal', mapKey:'Niveau03_GrottesLumiere', palier: pad ? 'Le gouffre de la cascade' : "Salle d'attente" }) });
      const prem = extra === 'appel' || extra === 'actif';
      if (pad) this.onmessage({ data: JSON.stringify({ t:'state', c: who, cd: prem ? 0 : 0.35, lockCamo: extra === 'camo',
        camo:false, act:false, call: extra === 'appel', st: extra === 'eau' ? 'InWater' : 'Normal' }) });
      if (pad && extra === 'appel') setTimeout(() => this.onmessage({ data: JSON.stringify({ t:'fx', v:2, m:'', k:'appel' }) }), 60);
      if (pad && extra === 'actif') setTimeout(() => this.onmessage({ data: JSON.stringify({ t:'state', c: who, cd: 1, act:true, st:'Normal' }) }), 300);
      if (pad && extra === 'fx') setTimeout(() => this.onmessage({ data: JSON.stringify({ t:'fx', v:3, m:'', k:'ok' }) }), 60);
    }, 30); } send() {} close() {} };
})();
</script>
"""

if __name__ == "__main__":
    main()
