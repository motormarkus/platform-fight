"""Crissy: läpsy + takasuora (16 kuvaa) ja takapotku (24 kuvaa) valmiista läpinäkyvistä kuvasarjoista (käyttäjän zipit, 9.12.2026).
Mittakaava: kunkin sarjan 1. kuva = 640 px (kuten muut Crissyn sarjat). Kaikki kuvat mukana.
Ajo: python Tools/CrissyAssets/make_crissy_moves2.py <lapsy-kansio> <takapotku-kansio> [ulos-kansio]"""
import os, sys, glob, cv2
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "KingAssets")); sys.path.insert(0, os.path.join(HERE, "..", "GymAssets"))
import make_king_sheets as m
m.TARGET_H = 640.0
m.DIMS.update({"c_lapsy_takasuora": (1024, 384, 768), "c_takapotku": (1280, 512, 768)})

def frames(d):
    return [cv2.cvtColor(cv2.imread(f, cv2.IMREAD_UNCHANGED), cv2.COLOR_BGRA2RGBA) for f in sorted(glob.glob(os.path.join(d, "*.png")))]

def main(dl, dk, outs):
    os.makedirs(outs, exist_ok=True)
    for name, d in (("lapsy_takasuora", dl), ("takapotku", dk)):
        F = frames(d); x0, x1, y0, y1 = m.bbox(F[0]); k = m.TARGET_H / (y1 - y0)
        m.setdims("c_" + name); m.save([m.cell(f, "low", k, y1) for f in F], f"{outs}/crissy_{name}.png")
        print(name, len(F), "kuvaa, mittakaava", round(k, 3))

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else "output/crissy")
