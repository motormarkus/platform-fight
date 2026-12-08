"""Crissy: 3 vihreätaustaista videota -> kuvasarjat output/crissy/crissy_<nimi>.png.
A: rento idle 12-100, puhe 106-239, B: taisteluidle 0-66, kävely 72-135, juoksu 138-239, C: iskut ja potkut.
Ajo: python Tools/CrissyAssets/make_crissy_sheets.py <A.mp4> <B.mp4> <C.mp4> [ulos-kansio]"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "KingAssets")); sys.path.insert(0, os.path.join(HERE, "..", "GymAssets"))
import make_king_sheets as m
m.TARGET_H = 640.0
m.DIMS.update({"c_idle": (640, 320, 768), "c_puhe": (640, 320, 768), "c_taisteluidle": (768, 320, 768), "c_kavely": (768, 320, 768), "c_juoksu": (896, 384, 768),
               "c_suora": (896, 320, 768), "c_polvipotku": (1024, 384, 768), "c_kaantopotku": (1152, 384, 768), "c_korkeapotku": (1152, 384, 768)})

def main(vA, vB, vC, outs):
    os.makedirs(outs, exist_ok=True)
    A, B, C = m.load(vA), m.load(vB), m.load(vC); print(len(A), len(B), len(C), "kuvaa")
    def sheet(name, vid, idx, mode):
        x0, x1, y0, y1 = m.bbox(vid[0]); k = m.TARGET_H / (y1 - y0)
        m.setdims("c_" + name); m.save([m.cell(vid[i], mode, k, y1) for i in idx], f"{outs}/crissy_{name}.png"); print(name, len(idx), "kuvaa", idx[0], "-", idx[-1])
    sheet("idle", A, m.best_loop(A, 12, 100, 24, 80, "low")[::4], "low")
    sheet("puhe", A, m.best_loop(A, 106, 239, 40, 120, "low")[::5], "low")
    sheet("taisteluidle", B, m.best_loop(B, 0, 68, 14, 48, "low")[::2], "low")
    sheet("kavely", B, m.best_loop(B, 72, 136, 16, 50, "torso")[::2], "torso")
    sheet("juoksu", B, m.best_loop(B, 138, 239, 10, 30, "torso"), "torso")
    sheet("suora", C, list(range(22, 48, 2)), "low")
    sheet("polvipotku", C, list(range(50, 78, 2)), "low")
    sheet("kaantopotku", C, list(range(76, 110, 2)), "low")
    sheet("korkeapotku", C, list(range(130, 178, 2)), "low")

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4] if len(sys.argv) > 4 else "output/crissy")
