"""Katujen nainen (violetti toppi, farkut; puhuva NPC): videosta 0-104 seisoo kädet lanteilla (puhe/idle), 106-134 lähtö liikkeelle ja käännös, 132- kävely.
Käyttäjän pyyntö: lähtö niin, ettei hän katso kameraan -> ruudut 112-122 (silmät auki kameraan päin) jätetään pois; muut käännöksen ruudut mukana.
Ajo: python Tools/WorkerAssets/make_nainen_sheets.py <video.mp4> [ulos-kansio]"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "KingAssets"))
import make_king_sheets as m
sys.path.insert(0, os.path.join(HERE, "..", "AttendantAssets"))
from make_attendant_hd import key_frame as _kf   # sininen vaatetus (farkut) ei katoa: vain selvästi vihreä on taustaa
m.key_frame = _kf
m.TARGET_H = 720.0
m.DIMS.update({"n_puhe": (768, 384, 896), "n_alku": (768, 384, 896), "n_kavely": (768, 384, 896), "n_idle": (768, 384, 896)})

def main(vid, outs):
    V = m.load(vid)
    x0, x1, y0, y1 = m.bbox(V[0]); k = m.TARGET_H / (y1 - y0); floor = y1
    os.makedirs(outs, exist_ok=True)
    fwd = list(range(0, 105, 4)); pp = fwd + fwd[-2:0:-1]
    m.setdims("n_puhe"); m.save([m.cell(V[i], "low", k, floor) for i in pp], f"{outs}/nainen_puhe.png"); print("puhe", len(pp))
    start = [104, 106, 108, 110, 124, 126, 128, 130, 132, 134]
    m.setdims("n_alku"); m.save([m.cell(V[i], "torso", k, floor) for i in start], f"{outs}/nainen_alku.png"); print("alku", start)
    m.setdims("n_kavely"); wl = m.best_loop(V, 136, len(V) - 1, 16, 44, "torso")
    m.save([m.cell(V[i], "torso", k, floor) for i in wl], f"{outs}/nainen_kavely.png"); print("kavely", len(wl), wl[0], "-", wl[-1])
    m.setdims("n_idle"); m.save([m.cell(V[0], "low", k, floor)], f"{outs}/nainen_idle.png")

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else os.path.join(HERE, "..", "..", "Assets", "Resources", "Nainen"))
