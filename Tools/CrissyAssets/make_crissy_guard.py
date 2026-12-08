"""Crissy: suojaus 6 kuvan ruudukosta (3 x 2, vihreä tausta) -> output/crissy/crissy_suoja.png. Mittakaava: 1. kuva = 640 px (kuten muut Crissyn sarjat).
Ajo: python Tools/CrissyAssets/make_crissy_guard.py <kuva.png> [ulos-kansio]"""
import os, sys, cv2
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "KingAssets")); sys.path.insert(0, os.path.join(HERE, "..", "GymAssets"))
import make_king_sheets as m
m.TARGET_H = 640.0
m.DIMS["c_suoja"] = (768, 320, 768)

def main(path, outs):
    os.makedirs(outs, exist_ok=True)
    im = cv2.imread(path); H, W = im.shape[:2]; cw, ch = W // 3, H // 2
    F = [m.key_frame(im[r * ch:(r + 1) * ch, c * cw:(c + 1) * cw].copy()) for r in range(2) for c in range(3)]
    x0, x1, y0, y1 = m.bbox(F[0]); k = m.TARGET_H / (y1 - y0); print("kuva", W, H, "mittakaava", round(k, 3))
    m.setdims("c_suoja"); m.save([m.cell(f, "low", k, y1) for f in F], f"{outs}/crissy_suoja.png")

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else "output/crissy")
