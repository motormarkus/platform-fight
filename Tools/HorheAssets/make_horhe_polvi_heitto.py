"""Horhen polvipotku ja heitto (10.12.2026) käyttäjän zipeistä.
  horhe_polvipotku.zip  Knee/Horhe_Knee_01-12.png (896x1088), osuma kuva 7 (indeksi 6), timing.csv
  horhe_heitto.zip      Horhe_Throw_01-24.png (768x512), timing.csv; tarttuminen kuvat 2-5, veto 6-10, käännös + matala viskaus 11-17, palautus
Sama siivous ja mittakaava kuin muissa (make_horhe_new.py): hahmon korkeus kuvassa 1 = 356 px, jalat ruudun keskelle.
Tulos: horhe_polvi.png (640x448), horhe_nappaus.png (1024x448), ajoitukset horhe_polvi_heitto_ajoitus.txt, GIFit.
Ajo: python Tools/HorheAssets/make_horhe_polvi_heitto.py <ulos>"""
import os, sys, csv, io, zipfile
import cv2, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_horhe_new as H

H.CELL["polvi"] = (640, 448); H.CELL["nappaus"] = (1024, 448); H.CELL["alakoukku"] = (640, 448)

def load(zname, names):
    z = zipfile.ZipFile(H.SRC + zname)
    imgs = [H.clean(cv2.imdecode(np.frombuffer(z.read(n), np.uint8), cv2.IMREAD_UNCHANGED)) for n in names]
    csvn = next(n for n in z.namelist() if n.endswith("timing.csv"))
    rows = list(csv.DictReader(io.TextIOWrapper(z.open(csvn), encoding="utf-8")))
    return imgs, rows

def gif(path, cells, times):
    fr = []
    for c in cells:
        al = c[..., 3:4] / 255.0; v = (c[..., :3] * al + np.array([70, 70, 70]) * (1 - al)).astype(np.uint8)
        fr.append(Image.fromarray(cv2.cvtColor(v, cv2.COLOR_BGR2RGB)))
    fr[0].save(path, save_all=True, append_images=fr[1:], duration=[int(t * 1000) for t in times], loop=0, disposal=2)

def build(out, name, zname, names):
    imgs, rows = load(zname, names)
    ax, ay, hh = H.feet_anchor(imgs[0]); s = H.TARGET_H / hh; print(name, "skaala %.3f" % s)
    cells = [H.place(im, s, ax, ay, *H.CELL[name]) for im in imgs]
    base = int(np.where(cells[0][..., 3] > 20)[0].max())
    for k, c in enumerate(cells):   # lähteen loppukuvissa jalat valuvat alemmas (heitto 21-23): nostetaan pohja samaan kohtaan
        b = int(np.where(c[..., 3] > 20)[0].max())
        if b > base + 1: cells[k] = np.roll(c, -(b - base), axis=0); cells[k][-(b - base):] = 0; print("  kuva", k, "nostettu", b - base, "px")
    H.write(out, name, cells)
    times = [int(r["duration_ms"]) / 1000.0 for r in rows]
    gif(f"{out}/horhe_{name}.gif", cells, times)
    return times, rows

def uppercut(out):
    """alakoukku (horhe_uppercut.zip): isku 24 kuvaa (osuma indeksi 16) + palautus 8 kuvaa yhdeksi sarjaksi.
    Alun nykivä liike (kuvat 0-8) nopeutetaan (käyttäjä 10.12.: kömpelö alku saa olla nopeahko)."""
    z = zipfile.ZipFile(H.SRC + "horhe_uppercut.zip")
    names = [f"UppercutV2/Horhe_UppercutV2_{i:02d}.png" for i in range(1, 25)] + [f"Recovery/Horhe_Recovery_{i:02d}.png" for i in range(1, 9)]
    imgs = [H.clean(cv2.imdecode(np.frombuffer(z.read(n), np.uint8), cv2.IMREAD_UNCHANGED)) for n in names]
    t = []
    for c in ("UppercutV2/timing.csv", "Recovery/timing.csv"):
        rows = list(csv.DictReader(io.TextIOWrapper(z.open(c), encoding="utf-8"))); t += [int(r["duration_ms"]) / 1000.0 for r in rows]
        if c.startswith("Upper"): hit = next(k for k, r in enumerate(rows) if r["event"].strip() == "contact")
    t = [x * (0.55 if k <= 8 else 1.0) for k, x in enumerate(t)]
    ax, ay, hh = H.feet_anchor(imgs[0]); s = H.TARGET_H / hh; print("alakoukku skaala %.3f" % s)
    cells = [H.place(im, s, ax, ay, *H.CELL["alakoukku"]) for im in imgs]
    H.write(out, "alakoukku", cells); gif(f"{out}/horhe_alakoukku.gif", cells, t)
    print("alakoukku ajat", ["%.3f" % x for x in t], "osuma", hit, "veto %.2f s" % sum(t[:hit]), "palautus %.2f s" % sum(t[hit + 1:]))
    with open(f"{out}/horhe_alakoukku_ajoitus.txt", "w") as f: f.write(" ".join("%.3f" % x for x in t) + "\n%d\n" % hit)

def main(out):
    os.makedirs(out, exist_ok=True)
    if os.environ.get("ONLY") == "alakoukku": uppercut(out); return
    kt, kr = build(out, "polvi", "horhe_polvipotku.zip", [f"Knee/Horhe_Knee_{i:02d}.png" for i in range(1, 13)])
    hit = next(k for k, r in enumerate(kr) if r["event"].strip() == "contact")
    tt, _ = build(out, "nappaus", "horhe_heitto.zip", [f"Horhe_Throw_{i:02d}.png" for i in range(1, 25)])
    print("polvi ajat", kt, "osuma", hit); print("heitto ajat", tt)
    with open(f"{out}/horhe_polvi_heitto_ajoitus.txt", "w") as f:
        f.write(" ".join("%.3f" % t for t in kt) + "\n%d\n" % hit + " ".join("%.3f" % t for t in tt) + "\n")
    uppercut(out)

if __name__ == "__main__":
    main(sys.argv[1])
