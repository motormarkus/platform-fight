"""Horhen reunojen siistintä (10.12.2026): lokakuussa lisätty 1 px kova + 1 px pehmeä ääriviiva teki reunasta paksun ja porrasmaisen (repaleinen).
Alfa: ylösotto 4x, pehmennys, kynnys hieman sisempänä (syö lisätyn pehmeän reunan) -> pienennys = sileä, kapeampi reuna.
Värit ennallaan (kuvan oma tumma viiva jää). Ruutu kerrallaan, irralliset pienet pisteet pois.
Ajo: python Tools/HorheAssets/smooth_edges.py <ulos-kansio> [ERODE_PX=0.9]"""
import os, sys, glob, cv2, numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "TomAssets"))
import outline as OL
OUTLINE = os.environ.get("OUTLINE", "1") == "1"   # vanhan viivan tilalle ohut sileä viiva (sama kuin muilla hahmoilla)
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SS = 4; ERODE = float(os.environ.get("ERODE_PX", 0.9)); SIG = float(os.environ.get("SIG", 0.9))

def smooth_alpha(a):
    h, w = a.shape
    up = cv2.resize(a.astype(np.float32) / 255.0, (w * SS, h * SS), interpolation=cv2.INTER_LINEAR)
    up = cv2.GaussianBlur(up, (0, 0), SIG * SS)
    hard = (up > 0.5).astype(np.uint8)
    r = int(round(ERODE * SS))
    if r > 0: hard = cv2.erode(hard, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * r + 1, 2 * r + 1)))
    n, lab, st, _ = cv2.connectedComponentsWithStats(hard, connectivity=8)
    if n > 2:
        keep = np.zeros(n, bool); keep[1:] = st[1:, cv2.CC_STAT_AREA] >= 200 * SS * SS; hard = keep[lab].astype(np.uint8)
    out = cv2.resize(hard.astype(np.float32), (w, h), interpolation=cv2.INTER_AREA)
    return np.minimum(out, a.astype(np.float32) / 255.0 + 0.0) if False else out

BAND = float(os.environ.get("BAND", 8))   # reunavyöhyke (px), jolta yksittäiset tummat pisteet poistetaan

def despeckle(im):
    """Vaalean pinnan (puku) reunan tummat pisteet ja katkoviiva pois: reunavyöhykkeellä pikseli, joka on selvästi
    tummempi kuin ympäristön mediaani, saa mediaanin värin. Isot tummat alueet (hiukset, kengät) säilyvät, koska niiden mediaani on tumma."""
    a = im[..., 3]; rgb = im[..., :3].copy()
    solid = (a > 128).astype(np.uint8)
    dist = cv2.distanceTransform(solid, cv2.DIST_L2, 3)
    band = (solid > 0) & (dist < BAND)
    med = cv2.medianBlur(rgb, 7)
    lum = rgb.astype(np.float32).mean(-1); mlum = med.astype(np.float32).mean(-1)
    spot = band & (lum < mlum - 55) & (mlum > 120)
    rgb[spot] = med[spot]
    out = im.copy(); out[..., :3] = rgb
    return out, int(spot.sum())

def process(im):
    im, _ = despeckle(im)
    a = im[..., 3]
    na = smooth_alpha(a)
    rgb = im[..., :3].astype(np.float32)
    # reunan uudet puolinäkyvät pikselit: väri lähimmästä peittävästä (ei vaaleaa hohtoa)
    solid = (a > 200).astype(np.float32)
    col = rgb * solid[..., None]; out = rgb.copy(); todo = (na > 0) & (a <= 200)
    for s in (1.0, 2.0, 4.0):
        num = cv2.GaussianBlur(col, (0, 0), s); den = cv2.GaussianBlur(solid, (0, 0), s)
        ok = todo & (den > 0.05); out[ok] = num[ok] / den[ok][:, None]; todo &= ~ok
    res = np.dstack([out.clip(0, 255), (na * 255).clip(0, 255)]).astype(np.uint8)
    if OUTLINE:
        h, w = res.shape[:2]; cw = 512 if w % 512 == 0 and w // 512 in (4, 8) else (640 if w % 640 == 0 else w)
        res = OL.add_outline(res, cw, h if h < 384 else (384 if h % 384 == 0 else (448 if h % 448 == 0 else h)))
    return res

if __name__ == "__main__":
    dst = sys.argv[1]; os.makedirs(dst, exist_ok=True)
    for f in sorted(glob.glob(os.path.join(ROOT, "Assets/Sprites/Viholliset/horhe_*.png"))):
        im = cv2.imread(f, cv2.IMREAD_UNCHANGED); cv2.imwrite(os.path.join(dst, os.path.basename(f)), process(im)); print(os.path.basename(f))
