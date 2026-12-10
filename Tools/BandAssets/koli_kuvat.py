# KÖLI-bändin video -> RGBA-kuvasarja (vihreä tausta pois). Käyttö: python Tools/BandAssets/koli_kuvat.py <video.mp4>
# Koko video 0-30 s, joka toinen kuva (12 kuvaa/s) = 360 kuvaa, skaalaus 0.6, sheetit 4 x 7 solua. Leikkaus: vanhan (10-22 s) rajauksen keskikohta ja jalat, levennetty/korotettu tarvittaessa.
import cv2, numpy as np, sys, os
V = sys.argv[1]; OUT = "Assets/Sprites/Band"; os.makedirs(OUT, exist_ok=True)
T0, T1, STEP, SC = 0.0, 30.0, 2, 0.6
NF = 360
c = cv2.VideoCapture(V)
def key(f):
    b, g, r = [f[:, :, i].astype(np.int16) for i in range(3)]
    d = g - np.maximum(r, b)
    a = np.clip(1.0 - (d - 30) / 70.0, 0, 1)            # vihreys -> läpinäkyvyys
    a = np.where(d < 30, 1.0, a)
    # vihreän vuodon poisto reunoilta: g ei saa ylittää punaisen/sinisen maksimia reunapikseleillä
    g2 = np.where(a < 1.0, np.minimum(g, np.maximum(r, b) + 8), g)
    out = np.dstack([b, g2, r]).clip(0, 255).astype(np.uint8)
    return out, (a * 255).astype(np.uint8)
frames = []
n0 = int(T0 * 24)
for i in range(NF):
    c.set(1, n0 + i * STEP); ok, f = c.read()
    if not ok: break
    bgr, a = key(f); frames.append(np.dstack([bgr, a]))
def bbox_of(frs):
    bb = None
    for fr in frs:
        ys, xs = np.where(fr[:, :, 3] > 40)
        b = (xs.min(), ys.min(), xs.max(), ys.max())
        bb = b if bb is None else (min(bb[0], b[0]), min(bb[1], b[1]), max(bb[2], b[2]), max(bb[3], b[3]))
    return bb
pad = 6
ob = bbox_of(frames[120:264])            # vanha 10-22 s (kuvat 120..263): keskikohta ja jalat pysyvät samoina kuin ennen
nb = bbox_of(frames)
ocx = (ob[0] + ob[2]) / 2.0
half = max(ocx - nb[0], nb[2] - ocx) + pad
x0, x1 = int(max(ocx - half, 0)), int(min(ocx + half, frames[0].shape[1]))
y0, y1 = max(nb[1] - pad, 0), ob[3] + pad
print("vanha", ob, "uusi", nb)
print("crop", x0, y0, x1, y1, "jalat y", y1)
cw, ch = int(np.ceil((x1 - x0) * SC / 4) * 4), int(np.ceil((y1 - y0) * SC / 4) * 4)
print("solu", cw, ch, "kuvia", len(frames))
COLS, ROWS = 4, 7
sheets = []
for s in range(0, len(frames), COLS * ROWS):
    sh = np.zeros((ROWS * ch, COLS * cw, 4), np.uint8)
    for k, fr in enumerate(frames[s:s + COLS * ROWS]):
        cr = cv2.resize(fr[y0:y1, x0:x1], (cw, ch), interpolation=cv2.INTER_AREA)
        # alpha-premultiplikoitu skaalaus ettei reunaan jää vihreää: väri painotettu alphalla
        r, cc = divmod(k, COLS); sh[r*ch:(r+1)*ch, cc*cw:(cc+1)*cw] = cr
    p = f"{OUT}/koli_{s // (COLS*ROWS)}.png"; cv2.imwrite(p, sh); sheets.append(p)
open(f"{OUT}/koli_info.txt", "w").write(f"{cw} {ch} {COLS} {ROWS} {len(frames)} {SC} {y1-y0} {x1-x0}\n")
print(sheets)
