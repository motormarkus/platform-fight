"""Horhen vanha pyörähdyspotkukombo (käyttäjä piti siitä, 10.12.2026) siistittynä uusien kuvien rinnalle.
Lähde: alkuperäinen sheet ennen lisättyjä ääriviivoja (git 265eac0e, 22 kuvaa, ruutu 1024x448).
- reunat: alfa ylösotto 4x + pehmennys + kynnys -> sileä reuna, ei lisättyä viivaa, värit reunalle sisältä
- värit: vaaleanpunertava puku kermanvalkoiseksi kuten uusissa (LAB-siirto vain vähäkylläisille, kirkkaille pikseleille)
- koko ja paikka: kuva 0 jalkojen keskikohta ruudun keskelle, pohja 7 px ylempänä kuten uusissa sarjoissa
Ajo: python Tools/HorheAssets/make_horhe_potkut_vanha.py <alkuperäinen.png> <ulos.png>"""
import sys, cv2, numpy as np

CW, CH, BOTTOM, SS, SIG = 1024, 448, 7, 4, 0.9
SCALE = 350.0 / 356.0          # vanhat kuvat olivat vanhan idlen kokoisia (356 px), uusi idle 350 px
DL, DA, DB = 8.0, -6.0, 8.0    # puvun LAB-ero (uusi idle - vanha potku)

def smooth_alpha(a):
    h, w = a.shape
    up = cv2.resize(a.astype(np.float32) / 255.0, (w * SS, h * SS), interpolation=cv2.INTER_LINEAR)
    up = cv2.GaussianBlur(up, (0, 0), SIG * SS)
    hard = (up > 0.5).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(hard, connectivity=8)
    if n > 2:
        keep = np.zeros(n, bool); keep[1:] = st[1:, cv2.CC_STAT_AREA] >= 200 * SS * SS; hard = keep[lab].astype(np.uint8)
    return cv2.resize(hard.astype(np.float32), (w, h), interpolation=cv2.INTER_AREA)

def recolor(rgb, a):
    lab = cv2.cvtColor(rgb, cv2.COLOR_BGR2LAB).astype(np.float32)
    hsv = cv2.cvtColor(rgb, cv2.COLOR_BGR2HSV).astype(np.float32)
    w = np.clip((110 - hsv[..., 1]) / 40.0, 0, 1) * np.clip((hsv[..., 2] - 70) / 50.0, 0, 1)   # puku varjoineen (vähäkylläinen, ei tummia hiuksia/kenkiä)
    lab[..., 0] += DL * w; lab[..., 1] += DA * w; lab[..., 2] += DB * w
    return cv2.cvtColor(lab.clip(0, 255).astype(np.uint8), cv2.COLOR_LAB2BGR)

def remove_spark(cell):
    """osumakuvaan (14) piirretty keltainen osumatähti pois: keltaiset pikselit ja tähden ohuet tummat sakarat kengän ympäriltä
    (avaus 5x5 tähden alueella: ohuet viivat katoavat, paksu kenkä ja lahje säilyvät)"""
    out = cell.copy(); hsv = cv2.cvtColor(cell[..., :3], cv2.COLOR_BGR2HSV)
    yel = (cell[..., 3] > 20) & (hsv[..., 0] >= 18) & (hsv[..., 0] <= 38) & (hsv[..., 1] > 90) & (hsv[..., 2] > 120)
    n, lab, st, _ = cv2.connectedComponentsWithStats(yel.astype(np.uint8), connectivity=8)
    if n < 2: return out, 0
    big = 1 + int(np.argmax(st[1:, cv2.CC_STAT_AREA]))
    if st[big, cv2.CC_STAT_AREA] < 1500: return out, 0          # ei tähteä (pienet kultaiset korut jäävät)
    near = cv2.dilate((lab == big).astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (81, 81))).astype(bool)
    star = yel & near                                             # myös kengän taakse jääneet irralliset sakarat
    region = cv2.dilate(star.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (61, 61))).astype(bool)
    # tähden alueella pidetään vain kengän/lahkeen värit (punaruskea, punertava, tumma ääriviiva); kaikki keltainen ja vaalea pois
    keepc = (hsv[..., 0] <= 16) | (hsv[..., 0] >= 150) | (hsv[..., 2] < 100)
    keep = (cell[..., 3] > 20) & (~region | keepc)
    op = cv2.morphologyEx(keep.astype(np.uint8), cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))).astype(bool)
    keep = np.where(region, op, keep).astype(np.uint8)          # avaus vain tähden alueella (muualla ohuet yksityiskohdat säilyvät)
    # kengän sisäiset reiät (kultainen solki, heijastukset) takaisin: täytetään alueet, joihin ei pääse ulkoa
    ff = (1 - keep).astype(np.uint8).copy(); mask = np.zeros((ff.shape[0] + 2, ff.shape[1] + 2), np.uint8)
    cv2.floodFill(ff, mask, (0, 0), 2)
    pale = (hsv[..., 0] >= 15) & (hsv[..., 0] <= 45) & (hsv[..., 1] < 100) & (hsv[..., 2] > 195)   # tähden vaalea ydin (solki on tummempaa kultaa)
    holes = (ff == 1) & ~pale
    keep = keep.astype(bool) | holes
    out[~keep & (cell[..., 3] > 20), 3] = 0
    # tähden alueelle jääneet irralliset palat pois (vain suurin kappale eli hahmo jää)
    m = (out[..., 3] > 20).astype(np.uint8); n, lab, st, _ = cv2.connectedComponentsWithStats(m, connectivity=8)
    if n > 2:
        body = 1 + int(np.argmax(st[1:, cv2.CC_STAT_AREA])); out[(lab != body) & (lab > 0), 3] = 0
    return out, int(star.sum())

def clean_cell(cell):
    cell, _ = remove_spark(cell)
    a = cell[..., 3]
    if (a > 20).sum() == 0: return cell
    na = smooth_alpha(a)
    rgb = recolor(cell[..., :3].copy(), a).astype(np.float32)
    solid = (a > 200).astype(np.float32); col = rgb * solid[..., None]; out = rgb.copy(); todo = (na > 0) & (a <= 200)
    for s in (1.0, 2.0, 4.0):
        num = cv2.GaussianBlur(col, (0, 0), s); den = cv2.GaussianBlur(solid, (0, 0), s)
        ok = todo & (den > 0.05); out[ok] = num[ok] / den[ok][:, None]; todo &= ~ok
    return np.dstack([out.clip(0, 255), (na * 255).clip(0, 255)]).astype(np.uint8)

def feet(cell):
    ys, xs = np.where(cell[..., 3] > 128); b = ys.max(); fx = xs[ys >= b - int((b - ys.min()) * 0.05)]
    return (fx.min() + fx.max()) / 2.0, float(b)

def place(cell, ax, ay):
    f = cell.astype(np.float32); al = f[..., 3:4] / 255.0; pm = np.dstack([f[..., :3] * al, f[..., 3:4]])
    M = np.float32([[SCALE, 0, CW / 2.0 - ax * SCALE], [0, SCALE, (CH - 1 - BOTTOM) - ay * SCALE]])
    w = cv2.warpAffine(pm, M, (CW, CH), flags=cv2.INTER_AREA, borderValue=(0, 0, 0, 0))
    a = w[..., 3:4]; rgb = np.where(a > 0.5, w[..., :3] / np.maximum(a / 255.0, 1e-3), 0)
    return np.dstack([rgb, a]).clip(0, 255).astype(np.uint8)

def main(src, dst):
    im = cv2.imread(src, cv2.IMREAD_UNCHANGED); cols = im.shape[1] // CW
    cells = []
    for r in range(im.shape[0] // CH):
        for c in range(cols):
            cl = im[r * CH:(r + 1) * CH, c * CW:(c + 1) * CW]
            if (cl[..., 3] > 20).sum() > 0: cells.append(cl)
    ax, ay = feet(cells[0])
    out = np.zeros_like(im)
    for k, cl in enumerate(cells):
        r, c = divmod(k, cols); out[r * CH:(r + 1) * CH, c * CW:(c + 1) * CW] = place(clean_cell(cl), ax, ay)
    cv2.imwrite(dst, out); print("potkut (vanha, siistitty)", len(cells), "kuvaa")

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
