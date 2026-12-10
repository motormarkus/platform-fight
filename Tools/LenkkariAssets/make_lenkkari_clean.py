"""Pensalenkkari siistimmin (9.12.2026): samat sarjat kuin make_lenkkari / 2 / 3, mutta
- videot avainnetaan rekey_tony.key_softilla (ohuet osat kuten nenänpää säilyvät, ei tummaa 9 px kaistaa)
- EI lisättyä ääriviivaa (outline.add_outline teki viivasta paksun; kuvissa on oma viiva).
Lähteet: F:/total fist tavaraa/pensalenkkari_lahteet (käyttäjä lähetti uudelleen 9.12.2026).
Kaikki 17 sarjaa: video 0436C472 (lyönnit/potkut), 1C27D406 (juoksu), .mov (idle), 23982544 (kävely) + 11 kuvaa.
Ajo: python Tools/LenkkariAssets/make_lenkkari_clean.py <ulos-kansio>"""
import os, sys, tempfile
import cv2, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
for d in ("TonyAssets", "KingAssets", "GymAssets"): sys.path.insert(0, os.path.join(ROOT, "Tools", d))
sys.path.insert(0, HERE)
from rekey_tony import key_soft
import make_lenkkari as m1, make_lenkkari2 as m2, make_lenkkari3 as m3

SRC = "F:/total fist tavaraa/pensalenkkari_lahteet/"
VID1 = SRC + "13ac363f-gemini_generated_video_0436C472.mp4"   # lyönnit ja potkut
VIDRUN = SRC + "1dbbcfc3-gemini_generated_video_1C27D406.mp4"  # juoksu (ruudut 38-64)
VIDIDLE = SRC + "655977fa-copy_3825CAC4-40C6-41E6-8870-8B7A05C671B6.mov"   # idle (120 ruutua, joka 4.)
VIDWALK = SRC + "34bffb08-gemini_generated_video_23982544.mp4"  # kävely (ruudut 78-105)
K = lambda n: SRC + n
m1.UP = ""; m2.UP2 = ""; m3.UP = ""
m1.IMG = {1: K("kuva_05_a684fbff.png"), 2: K("kuva_07_777f8a48.png"), 3: K("kuva_06_f14debe1.png")}            # osuma, kaatuminen 2x2, kaatuminen 3x2
m2.IMG2 = {"torjunta": K("kuva_12_86f347a5.png"), "lakki": K("kuva_09_40b963a0.png"), "nosto": K("kuva_10_575992cd.png"),
           "heitto": K("kuva_04_46d6b8a7.png"), "ilma1": K("kuva_01_7de8cdf9.png"), "ilma": K("kuva_11_d6018768.png")}
m3.IMG3 = {"nousu": K("kuva_13_363c83f3.png"), "pullo": K("kuva_15_397f69f6_pullo.png")}
SKIP = set()
# Uudelleen lähetetyt kuvat ovat eri resoluutiota kuin alkuperäiset: mittakaavat sovitettu vanhoihin arkkeihin (hahmon koko sama, 9.12.2026)
os.environ.setdefault("K2", str(1.4 * 1.248)); os.environ.setdefault("K3", str(1.5 * 1.401))
m3.SC_UP = 0.47 * 1.637
LONE = {"lakki", "lakki_suora"}   # lentävä lakki on peliobjekti: irralliset osat pois (vanhoissakaan ei ollut)

def keep_largest(cell):
    a = (cell[..., 3] > 20).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(a, connectivity=8)
    if n <= 2: return cell
    big = 1 + int(np.argmax(st[1:, cv2.CC_STAT_AREA]))
    keep = cv2.dilate((lab == big).astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)
    out = cell.copy(); out[~keep, 3] = 0; return out

def write(out, name, cells):
    if name in SKIP: print("ohitettu", name); return
    rows = (len(cells) + m1.COLS - 1) // m1.COLS
    sheet = np.zeros((rows * m1.CELL_H, m1.COLS * m1.CELL_W, 4), np.uint8)
    for k, c in enumerate(cells):
        if name in LONE: c = keep_largest(c)
        sheet[(k // m1.COLS) * m1.CELL_H:(k // m1.COLS + 1) * m1.CELL_H, (k % m1.COLS) * m1.CELL_W:(k % m1.COLS + 1) * m1.CELL_W] = c
    cv2.imwrite(f"{out}/lenkkari_{name}.png", sheet); print(name, len(cells))
m1.write = write; m2.write = write; m3.write = write

def key_video(path, out):
    import av
    os.makedirs(out, exist_ok=True); n = 0
    for i, f in enumerate(av.open(path).decode(video=0)):
        rgba = key_soft(f.to_ndarray(format="bgr24"))
        cv2.imwrite(f"{out}/{i:03d}.png", cv2.cvtColor(rgba, cv2.COLOR_RGBA2BGRA)); n += 1
    print("avainnettu", os.path.basename(path), n)

def main(out):
    os.makedirs(out, exist_ok=True)
    tmp = tempfile.mkdtemp(); raw1, rawrun, rawidle, rawwalk = tmp + "/v1", tmp + "/run", tmp + "/idle", tmp + "/walk"
    for v, r in ((VID1, raw1), (VIDRUN, rawrun), (VIDIDLE, rawidle), (VIDWALK, rawwalk)): key_video(v, r)
    m1.build(raw1, out)            # idle (korvataan alla), jab, suora, potku, pyora, lyonti2, osuma, kaatuminen
    m2.main(raw1, rawrun, out)     # juoksu, torjunta, lakki, lakki_suora, heitetty, lakki_nosto
    m3.main(rawidle, out)          # idle (30), ylosnousu, pullo (+ GRIPS-kädenpaikat)
    # kävely: make_lenkkari_kavely.py samoin arvoin
    frames = list(range(78, 106)); sc = 0.5008
    ims = [cv2.imread(f"{rawwalk}/{i:03d}.png", cv2.IMREAD_UNCHANGED) for i in frames]
    floor = int(np.percentile([np.where(im[..., 3] > 128)[0].max() for im in ims], 90)); items = []
    for im in ims:
        ys, xs = np.where(im[..., 3] > 128); y0 = ys.min(); crop = im[y0:ys.max() + 1, xs.min():xs.max() + 1]
        items.append((m1.resize_premult(crop, sc), m1.anchor_x(crop, "torso") * sc, (floor - y0) * sc))
    below = max(r.shape[0] - foot for r, _, foot in items); lift = max(0, int(np.ceil(below - m1.FOOT_MARGIN + 2)))
    cells = []
    for r, ax, foot in items:
        cell = np.zeros((m1.CELL_H, m1.CELL_W, 4), np.uint8); m1.paste(cell, r, ax, foot, lift); cells.append(cell)
    write(out, "kavely", cells)

if __name__ == "__main__":
    main(sys.argv[1])
