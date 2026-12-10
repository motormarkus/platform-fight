"""Pensalenkkarin tukka samanväriseksi kaikissa kuvissa (10.12.2026).
Lakittomissa kuvissa (kaatuminen, osuma, lakki*, ylösnousu) tukka oli kirkkaan oranssi (H ~16-20, S ~240), lakkipäisissä vaalea (H ~14, S ~155).
Pään ympäriltä (Tools/HeadPoints-laskenta) kylläiset oranssit pikselit -> lakkipäisten sävy. Iho (S < 200) ja farkkujen repeämät (kaukana päästä) säilyvät.
Ajo: python Tools/LenkkariAssets/recolor_hair.py <kansio> [nimet...]   (muokkaa kansion lenkkari_<nimi>.png-tiedostot paikallaan)"""
import os, sys, cv2, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "HeadPoints"))
CELL_W, CELL_H, COLS = 768, 448, 4
NAMES = ["kaatuminen", "osuma", "lakki", "lakki_nosto", "lakki_suora", "ylosnousu", "heitetty"]
S_MIN, TARGET_H, TARGET_S = 200, 14.0, 155.0

def head_of(cell):
    import importlib.util
    spec = importlib.util.spec_from_file_location("mhp_head", os.path.join(HERE, "..", "HeadPoints", "make_head_points.py"))
    src = open(spec.origin, encoding="utf-8").read().split("def sprites(")[0]   # vain head()-funktio, ei ajoa
    ns = {"__file__": spec.origin}; exec(src, ns)
    r = ns["head"](cell)
    if r is None: return None
    (x, y, _), _ = r
    return int(x), int(cell.shape[0] - y)

def recolor_cell(cell, radius=85):
    if (cell[..., 3] > 128).sum() < 500: return cell, 0
    hp = head_of(cell)
    if hp is None: return cell, 0
    hsv = cv2.cvtColor(cell[..., :3], cv2.COLOR_BGR2HSV).astype(np.float32)
    H, S, V = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    yy, xx = np.mgrid[0:cell.shape[0], 0:cell.shape[1]]
    near = (xx - hp[0]) ** 2 + (yy - hp[1]) ** 2 < radius ** 2
    ys = np.where(cell[..., 3] > 128)[0]
    near |= yy < ys.min() + 0.3 * (ys.max() - ys.min())   # kumartuneessa kuvassa pään laskenta voi osua jalkoihin: kuvan yläosa aina mukana
    hair = ((H >= 14) & (H <= 24) & (S >= 165)) | ((H >= 3) & (H <= 24) & (S >= S_MIN))   # iho H 8-12, S < 200
    m = near & (cell[..., 3] > 20) & hair & (V >= 120)
    w = cv2.GaussianBlur(m.astype(np.float32), (0, 0), 1.0) * near
    hsv[..., 0] = H + (TARGET_H - H) * w * 0.8
    hsv[..., 1] = S + (TARGET_S - S) * w * 0.9
    out = cell.copy(); out[..., :3] = cv2.cvtColor(hsv.clip(0, 255).astype(np.uint8), cv2.COLOR_HSV2BGR)
    return out, int(m.sum())

def run(folder, names=NAMES):
    for n in names:
        p = os.path.join(folder, f"lenkkari_{n}.png")
        im = cv2.imread(p, cv2.IMREAD_UNCHANGED)
        if im is None: print("puuttuu", n); continue
        tot = 0
        for r in range(im.shape[0] // CELL_H):
            for c in range(im.shape[1] // CELL_W):
                sl = (slice(r * CELL_H, (r + 1) * CELL_H), slice(c * CELL_W, (c + 1) * CELL_W))
                im[sl], k = recolor_cell(im[sl]); tot += k
        tmp = p + ".tmp.png"; cv2.imwrite(tmp, im); os.replace(tmp, p)
        print(n, "tukkapikseleitä", tot)

if __name__ == "__main__":
    run(sys.argv[1], sys.argv[2:] or NAMES)
