"""Horhen läpsysarja (10.12.2026): käyttäjän zip, 24 PNG 896x896, kaksi läimäytystä (etukäsi kuva 7, takakäsi kuva 17), ajoitus timing.csv.
Sama siivous ja mittakaava kuin harkonheitossa (make_horhe_new.py): hahmon korkeus kuvassa 1 = 356 px, jalat ruudun keskelle.
Tulos: <ulos>/horhe_lapsy.png (640x448-ruudut), horhe_lapsy_ajoitus.txt, horhe_lapsy.gif (esikatselu oikealla ajoituksella).
Ajo: python Tools/HorheAssets/make_horhe_lapsy.py <ulos>"""
import os, sys, csv, io, zipfile
import cv2, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_horhe_new as H

SRC = H.SRC + "horhe_laimaytykset.zip"
H.CELL["lapsy"] = (640, 448)

def main(out):
    os.makedirs(out, exist_ok=True)
    z = zipfile.ZipFile(SRC)
    imgs = [H.clean(cv2.imdecode(np.frombuffer(z.read(f"PNG/Horhe_Slap_{i:02d}.png"), np.uint8), cv2.IMREAD_UNCHANGED)) for i in range(1, 25)]
    ax, ay, hh = H.feet_anchor(imgs[0]); s = H.TARGET_H / hh; print("läpsyt: skaala %.3f" % s)
    cells = [H.place(im, s, ax, ay, *H.CELL["lapsy"]) for im in imgs]
    H.write(out, "lapsy", cells)
    rows = list(csv.DictReader(io.TextIOWrapper(z.open("timing.csv"), encoding="utf-8")))
    times = [int(r["duration_ms"]) / 1000.0 for r in rows]
    while len(times) < len(cells): times.append(times[-1])          # csv:ssä 23 riviä, viimeinen kuva samalla kestolla
    hits = [k for k, r in enumerate(rows) if r["event"].strip()]
    print("ajat", times, "osumat", hits)
    with open(f"{out}/horhe_lapsy_ajoitus.txt", "w") as f:
        f.write(" ".join("%.3f" % t for t in times) + "\n" + " ".join(map(str, hits)) + "\n")
    # GIF: harmaalla taustalla, oikea ajoitus, kahdesti peräkkäin
    frames = []
    for c in cells:
        al = c[..., 3:4] / 255.0; v = (c[..., :3] * al + np.array([70, 70, 70]) * (1 - al)).astype(np.uint8)
        frames.append(Image.fromarray(cv2.cvtColor(v, cv2.COLOR_BGR2RGB)))
    frames[0].save(f"{out}/horhe_lapsy.gif", save_all=True, append_images=frames[1:], duration=[int(t * 1000) for t in times], loop=0, disposal=2)

if __name__ == "__main__":
    main(sys.argv[1])
