"""Prépare les polices du jeu : instances statiques (Fredoka SemiBold, Nunito Bold / ExtraBold) et sous-ensemble d'icônes Phosphor."""
import sys, re, json
sys.path.insert(0, sys.argv[1])
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer
from fontTools import subset

src, out, unity = sys.argv[2], sys.argv[3], sys.argv[4]
latin = list(range(0x20, 0x7F)) + list(range(0xA0, 0x100)) + [0x152, 0x153, 0x178, 0x2013, 0x2014, 0x2018, 0x2019, 0x201A, 0x201C, 0x201D, 0x201E, 0x2022, 0x2026, 0x2039, 0x203A, 0x20AC, 0x2009, 0x202F]

def make(vf, axes, name, dest):
    f = TTFont(f"{src}/polices/{vf}")
    f = instancer.instantiateVariableFont(f, axes)
    opts = subset.Options(); opts.layout_features = ["kern", "liga", "locl"]; opts.name_IDs = ["*"]; opts.notdef_outline = True
    s = subset.Subsetter(opts); s.populate(unicodes=latin); s.subset(f)
    for rec in f["name"].names:
        if rec.nameID in (1, 4, 16): rec.string = name.replace("-", " ")
        if rec.nameID == 6: rec.string = name
    f.save(dest)

make("Fredoka-VF.ttf", {"wght": 600, "wdth": 100}, "Fredoka-SemiBold", f"{unity}/Fredoka-SemiBold.ttf")
make("Nunito-VF.ttf", {"wght": 700}, "Nunito-Bold", f"{unity}/Nunito-Bold.ttf")
make("Nunito-VF.ttf", {"wght": 800}, "Nunito-ExtraBold", f"{out}/Nunito-ExtraBold.ttf")

css = open(f"{src}/icones/style.css").read()
cmap = dict(re.findall(r'\.ph-fill\.ph-([a-z0-9-]+):before\s*\{\s*content:\s*"\\([0-9a-f]+)"', css))
wanted = open(sys.argv[5]).read().split()
codes = {w: cmap[w] for w in wanted}
f = TTFont(f"{src}/icones/Phosphor-Fill.ttf")
opts = subset.Options(); opts.layout_features = []; opts.name_IDs = ["*"]; opts.notdef_outline = True
s = subset.Subsetter(opts); s.populate(unicodes=[int(c, 16) for c in codes.values()]); s.subset(f)
for rec in f["name"].names:
    if rec.nameID in (1, 4, 16): rec.string = "Chameleo Icones"
    if rec.nameID == 6: rec.string = "ChameleoIcones"
f.save(f"{unity}/ChameleoIcones.ttf")
json.dump(codes, open(f"{out}/icones.json", "w"), indent=0)
print("icônes", len(codes))
