"""Crissy: osuma, kaatuminen, maahan, nousu yhdestä videosta (osuma 10-26, kaatuminen 26-78, maahan 78-92, nousu 92-172) -> output/crissy/crissy_<nimi>.png.
Ajo: python Tools/CrissyAssets/make_crissy_fall.py <video.mp4> [ulos-kansio]"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "KingAssets")); sys.path.insert(0, os.path.join(HERE, "..", "GymAssets"))
import make_king_sheets as m
m.TARGET_H = 640.0
m.DIMS.update({"c_osuma": (896, 420, 768), "c_kaatuminen": (1152, 576, 1024), "c_maahan": (1152, 576, 768), "c_nousu": (1152, 576, 768)})

def main(v, outs):
    os.makedirs(outs, exist_ok=True); V = m.load(v)
    x0, x1, y0, y1 = m.bbox(V[0]); k = m.TARGET_H / (y1 - y0)
    def sheet(name, idx, mode):
        m.setdims("c_" + name); m.save([m.cell(V[i], mode, k, y1) for i in idx], f"{outs}/crissy_{name}.png"); print(name, len(idx), "kuvaa", idx)
    sheet("osuma", list(range(10, 27, 2)), "low")
    sheet("kaatuminen", list(range(26, 79, 4)), "com")
    sheet("maahan", [78, 82, 86, 92], "com")
    sheet("nousu", list(range(92, 173, 4)), "com")

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else "output/crissy")
