"""Vihollisten pään kohdat valmiiksi (HeadHat: roskapöntön boksarit jäävät kasvoille), 10.12.2026.
Pelin GPU-luku (Graphics.Blit + ReadPixels) antoi D3D12:ssa vääriä kohtia, joten kohdat lasketaan tässä kuvatiedostoista.
Jokaiselle leikatulle spritelle (meta-tiedoston rect) siluetin pääakseli (PCA); akselin kaksi päätä:
a = todennäköisempi pää (ylempänä / takana), b = toinen pää (peli valitsee lähemmän edellistä kohtaa, ettei roska hyppää jalkoihin).
Ulos: Assets/Resources/HeadPoints.txt, rivi: nimi ax ay kulmaA bx by kulmaB (pikseleinä spriten rectissä, y ylös; kulma 0 = pystyssä).
Ajo: python Tools/HeadPoints/make_head_points.py"""
import os, re, glob
import cv2, numpy as np
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "Assets", "Sprites", "Viholliset")
OUT = os.path.join(ROOT, "Assets", "Resources", "HeadPoints.txt")

def head(cell):
    h, w = cell.shape[:2]; RW = 128; RH = max(16, min(128, round(RW * h / w)))
    a = cv2.resize(cell[:, :, 3], (RW, RH), interpolation=cv2.INTER_AREA)[::-1] > 100   # y ylös
    n, lab, st, _ = cv2.connectedComponentsWithStats(a.astype(np.uint8), connectivity=8)
    if n < 2: return None
    big = 1 + np.argmax(st[1:, 4])
    if st[big, 4] < 20: return None
    ys, xs = np.where(lab == big); sx = w / RW; sy = h / RH
    X = (xs + .5) * sx; Y = (ys + .5) * sy
    mx, my = X.mean(), Y.mean(); C = np.cov(np.vstack([X - mx, Y - my])); ev, evec = np.linalg.eigh(C); ax = evec[:, 1]
    t = (X - mx) * ax[0] + (Y - my) * ax[1]; L = max(1.0, t.max() - t.min())
    ends = []
    for sg in (1, -1):
        tt = t * sg; top = tt.max()
        e = tt > top - 0.12 * L; ex, ey = X[e].mean(), Y[e].mean()
        band = (tt < top - 0.03 * L) & (tt > top - 0.11 * L)
        fx, fy = (X[band].mean(), Y[band].mean()) if band.any() else (ex, ey)
        d = ax * sg; ang = np.degrees(np.arctan2(-d[0], d[1]))
        if band.any() and abs(ang) < 35: fx = X[band].min() + 0.5 * (X[band].max() - X[band].min())
        ends.append((ey - 0.5 * ex, fx, fy, ang))
    ends.sort(key=lambda e: -e[0])
    return ends[0][1:], ends[1][1:]

def sprites(meta, tw, th):
    txt = open(meta, encoding="utf-8", errors="ignore").read()
    if "spriteMode: 2" not in txt:
        return [(os.path.splitext(os.path.basename(meta[:-5]))[0], 0, 0, tw, th)]
    out = []
    for m in re.finditer(r"name: (\S+)\s+rect:\s+serializedVersion: \d+\s+x: ([\d.]+)\s+y: ([\d.]+)\s+width: ([\d.]+)\s+height: ([\d.]+)", txt):
        out.append((m.group(1), float(m.group(2)), float(m.group(3)), float(m.group(4)), float(m.group(5))))
    return out

lines = []; n = 0
for png in sorted(glob.glob(os.path.join(SRC, "*.png"))):
    im = cv2.imread(png, cv2.IMREAD_UNCHANGED)
    if im is None or im.ndim < 3 or im.shape[2] < 4: continue
    th, tw = im.shape[:2]
    for name, x, y, w, h in sprites(png + ".meta", tw, th):
        x0, x1 = int(round(x)), int(round(x + w)); y1 = th - int(round(y)); y0 = th - int(round(y + h))   # metan y alareunasta
        cell = im[max(0, y0):y1, max(0, x0):x1]
        if cell.size == 0: continue
        r = head(cell)
        if r is None: continue
        (ax_, ay_, aa), (bx_, by_, ba) = r
        lines.append(f"{name} {ax_:.0f} {ay_:.0f} {aa:.0f} {bx_:.0f} {by_:.0f} {ba:.0f}"); n += 1
os.makedirs(os.path.dirname(OUT), exist_ok=True)
open(OUT, "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
print("kuvia", n, "->", OUT)
