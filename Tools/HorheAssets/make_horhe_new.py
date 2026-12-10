"""Horhen uudet kuvasarjat (10.12.2026) käyttäjän videoista ja kuvista.
Lähteet: F:/total fist tavaraa/horhe_lahteet
  horhe_potkut_iskut.mp4  (24 fps) iskut 40-60, potkukombo 103-168
  horhe_idle_kavely.mp4   idle 18-93 (silmukka), kävely 124-151, juoksu 196-215
  horhe_kaatuminen.mp4    osuma 5-15, kaatuminen 30-48, makuu 84, ylösnousu 96-190
  horhe_kultaharkko.zip   24 PNG (896x896), ajoitus timing.csv, irrotus kuvan 16 alussa
  horhe_suojaus.zip       9 PNG (544x768)
Avainnetut videoruudut: Tools/HorheAssets/key_horhe_videos.py <välimuisti>.
Kaikki skaalataan niin, että hahmo on yhtä pitkä kuin vanhassa idle-kuvassa (356 px, ppu 100), ja asetetaan
jalkojen keskikohta ruudun keskelle, pohja 7 px ruudun alareunasta (sama kuin vanhoissa).
Ajo: python Tools/HorheAssets/make_horhe_new.py <välimuisti> <ulos>"""
import os, sys, csv, zipfile, io
import cv2, numpy as np

SRC = "F:/total fist tavaraa/horhe_lahteet/"
TARGET_H = 356.0
BOTTOM = 7
COLS = 8

# ruudun koot (sama kuin BeatEmUpSetup.SetupAndSlice nimen perusteella)
CELL = {"idle": (512, 384), "idle_puhe": (512, 384), "potkut_video": (1024, 448), "kavely": (512, 384), "suora": (640, 384), "juoksu": (640, 448), "potkut": (1024, 448),
        "torjunta": (512, 384), "harkko": (640, 448), "osuma": (512, 448), "kaatuminen": (640, 448), "ylosnousu": (640, 448)}

def clean(rgba):
    """Pehmeä siivous (laatu): vihreys ja sinivihreä varjo vähentävät alfaa asteittain reunavyöhykkeellä (ei kovaa leikkausta = ei porrastusta),
    selvästi vihreät rakoalueet (aukko käden ja vartalon välissä) pois kokonaan, vihreä heijaste pois väreistä. Sisäosien alfa ennallaan."""
    f = rgba.astype(np.float32); b, g, r, a = f[..., 0], f[..., 1], f[..., 2], f[..., 3]
    mx = np.maximum(r, b)
    k = np.maximum(np.clip((g - mx - 8) / 40.0, 0, 1), np.clip((np.minimum(g, b) - r - 12) / 30.0, 0, 1))
    solid = (a > 128).astype(np.uint8)
    edge = cv2.distanceTransform(solid, cv2.DIST_L2, 3) < 5          # reunavyöhyke (lähdekuvan px)
    a = np.where(k >= 0.9, 0, np.where(edge, a * (1 - k), a))
    g = np.where(g > mx, mx + (g - mx) * 0.1, g)                       # vihreä heijaste pois
    out = np.dstack([b, g, r, a]).clip(0, 255).astype(np.uint8)
    m = (out[..., 3] > 20).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(m, connectivity=8)
    if n > 2:
        big = st[1:, cv2.CC_STAT_AREA].max()
        for i in range(1, n):
            if st[i, cv2.CC_STAT_AREA] < max(200, big * 0.01): out[lab == i, 3] = 0
    return out

def feet_anchor(rgba):
    a = rgba[..., 3] > 128; ys, xs = np.where(a)
    top, bot = ys.min(), ys.max(); band = max(6, int((bot - top) * 0.05))
    fx = xs[ys >= bot - band]
    return (fx.min() + fx.max()) / 2.0, float(bot), float(bot - top)

def place(rgba, s, ax, ay, cw, ch, bottom=BOTTOM):
    """skaalaa kertoimella s (premultiplied) ja siirrä niin, että (ax, ay) osuu ruudun (cw/2, ch-1-BOTTOM)"""
    f = rgba.astype(np.float32); al = f[..., 3:4] / 255.0
    pm = np.dstack([f[..., :3] * al, f[..., 3:4]])
    M = np.float32([[s, 0, cw / 2.0 - ax * s], [0, s, (ch - 1 - bottom) - ay * s]])
    w = cv2.warpAffine(pm, M, (cw, ch), flags=cv2.INTER_AREA if s < 1 else cv2.INTER_LINEAR, borderValue=(0, 0, 0, 0))
    a = w[..., 3:4]; rgb = np.where(a > 0.5, w[..., :3] / np.maximum(a / 255.0, 1e-3), 0)
    out = np.dstack([rgb, a]).clip(0, 255).astype(np.uint8)
    e = out[..., 3] > 20
    for nm, hit in (("ylä", e[0].any()), ("ala", e[-1].any()), ("vasen", e[:, 0].any()), ("oikea", e[:, -1].any())):
        if hit: print("  VAROITUS: hahmo osuu ruudun reunaan:", nm)
    return out

def write(out, name, cells):
    cw, ch = CELL[name]; cols = min(COLS, len(cells)); rows = (len(cells) + cols - 1) // cols
    sheet = np.zeros((rows * ch, cols * cw, 4), np.uint8)
    for k, c in enumerate(cells):
        r, q = divmod(k, cols); sheet[r * ch:(r + 1) * ch, q * cw:(q + 1) * cw] = c
    cv2.imwrite(f"{out}/horhe_{name}.png", sheet); print(name, len(cells), sheet.shape[1], "x", sheet.shape[0])

def main(cache, out):
    os.makedirs(out, exist_ok=True)
    V = lambda v, i: clean(cv2.imread(f"{cache}/{v}/{i:03d}.png", cv2.IMREAD_UNCHANGED))

    # ---- video 2: idle, kävely, juoksu (sama kameran kohta: yksi ankkuri)
    v = "horhe_idle_kavely"; ax, ay, hh = feet_anchor(V(v, 18)); s = TARGET_H / hh
    print("idle/kävely-video: skaala %.3f" % s)
    seq = lambda idx, nm, b=BOTTOM: write(out, nm, [place(V(v, i), s, ax, ay, *CELL[nm], bottom=b) for i in idx])
    # videon lepo on puhetta (suu liikkuu ruuduissa 26-82): tavallinen lepo suu kiinni -kohdasta (väliaikainen, perus-idle tulee vielä),
    # puhuva lepo puhekohdasta (näytetään repliikin ajan, Enemy.idleTalkSprites)
    seq(list(range(0, 25, 2)), "idle")                   # 13 kuvaa, toistetaan edestakaisin
    seq(list(range(26, 83, 2)), "idle_puhe")             # 29 kuvaa
    seq(list(range(124, 151, 2)), "kavely")              # 14 kuvaa = yksi askelsykli (27 ruutua)
    seq(list(range(196, 215, 1)), "juoksu")              # 19 kuvaa = yksi juoksusykli

    # ---- video 1: iskut ja potkukombo
    v = "horhe_potkut_iskut"; ax, ay, hh = feet_anchor(V(v, 0)); s = TARGET_H / hh
    print("iskut/potkut-video: skaala %.3f" % s)
    seq(list(range(40, 50)) + list(range(50, 61)), "suora")   # 0-9 suora (osuma 3 = ruutu 43), 10-20 takasuora (osuma 14 = ruutu 54)
    kick = [103, 106, 109,  116,  120, 124, 128, 130, 132, 134, 137, 140, 143, 146,  151,  153, 155, 157, 159, 162, 165, 168]
    # seq(kick, "potkut_video")  # poistettu 10.12. (nilkkapotku)                                # 22: 0-2 lataus, 3 potku osuu, 4-13 palautus ja käännös, 14 takapotku osuu, 15-21 palautus

    # ---- video 3: osuma, kaatuminen, ylösnousu
    v = "horhe_kaatuminen"; ax, ay, hh = feet_anchor(V(v, 0)); s = TARGET_H / hh
    print("kaatumisvideo: skaala %.3f" % s)
    LB = 12   # makuuasennossa hahmo ulottuu kuvassa n. 18 px seisovaa alemmas (kameraa kohti): koko video 4 px ylemmäs
    seq([5, 7, 9, 11, 13, 15], "osuma", LB)                  # pää retkahtaa taakse ja palaa
    seq([7, 30, 33, 36, 39, 42, 45, 48, 84], "kaatuminen", LB)   # 0 osuma, 1-7 kaatuu (7 = maahan), 8 makaa
    gx, _, _ = feet_anchor(V(v, 200))                    # ylösnousun lopussa seisoo tässä (siirtynyt vasemmalle)
    up = list(range(96, 191, 6)) + [190]
    cells = []
    for k, i in enumerate(up):
        t = k / (len(up) - 1); t = t * t * (3 - 2 * t)
        cells.append(place(V(v, i), s, ax + (gx - ax) * t, ay, *CELL["ylosnousu"], bottom=LB))   # ankkuri liukuu makuun kohdalta seisomakohtaan
    write(out, "ylosnousu", cells)

    # ---- suojaus (9 kuvaa)
    z = zipfile.ZipFile(SRC + "horhe_suojaus.zip")
    imgs = [clean(cv2.imdecode(np.frombuffer(z.read(f"Horhe_{i:02d}.png"), np.uint8), cv2.IMREAD_UNCHANGED)) for i in range(1, 10)]
    ax, ay, hh = feet_anchor(imgs[0]); s = TARGET_H / hh; print("suojaus: skaala %.3f" % s)
    write(out, "torjunta", [place(im, s, ax, ay, *CELL["torjunta"]) for im in imgs])

    # ---- kultaharkko (24 kuvaa + ajoitus)
    z = zipfile.ZipFile(SRC + "horhe_kultaharkko.zip")
    imgs = [clean(cv2.imdecode(np.frombuffer(z.read(f"PNG/Horhe_{i:02d}.png"), np.uint8), cv2.IMREAD_UNCHANGED)) for i in range(1, 25)]
    ax, ay, hh = feet_anchor(imgs[0]); s = TARGET_H / hh; print("harkko: skaala %.3f" % s)
    write(out, "harkko", [place(im, s, ax, ay, *CELL["harkko"]) for im in imgs])
    rows = list(csv.DictReader(io.TextIOWrapper(z.open("timing.csv"), encoding="utf-8")))
    times = [int(r["duration_ms"]) / 1000.0 for r in rows]
    rel = next(k for k, r in enumerate(rows) if r["event"].strip() == "release")
    bx, by = 830.0, 896.0 - 656.0                         # LUE.txt: harkon keskikohta sormissa (vasemmasta alakulmasta)
    off = ((bx - ax) * s / 100.0, (ay - by) * s / 100.0)
    print("harkko: ajat", times, "irrotus", rel, "lähtöpiste (yks.) %.2f, %.2f" % off)
    with open(f"{out}/horhe_harkko_ajoitus.txt", "w") as f:
        f.write(" ".join("%.3f" % t for t in times) + "\n%d\n%.3f %.3f\n" % (rel, off[0], off[1]))

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
