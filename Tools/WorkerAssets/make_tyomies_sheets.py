"""Työmaaukko (puhuva NPC, ei taistele): videon ruudut 0-72 = seisoo ja puhuu, sen jälkeen hän alkaa kävellä (ei käytetä tässä).
Puhe tehdään ping-pong-järjestyksessä (eteen ja takaisin), jolloin NpcStrollerin/NpcTalkin silmukka sopii mihin tahansa repliikin pituuteen ilman hyppyä.
Ajo: python Tools/WorkerAssets/make_tyomies_sheets.py <video.mp4> [ulos-kansio]"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "KingAssets"))
import make_king_sheets as m

m.TARGET_H = 720.0
m.DIMS.update({"w_puhe": (768, 384, 896), "w_idle": (768, 384, 896), "w_kavely": (768, 384, 896), "w_juoksu": (768, 384, 896)})

def main(vid, outs):
    V = m.load(vid)
    x0, x1, y0, y1 = m.bbox(V[0]); k = m.TARGET_H / (y1 - y0); floor = y1
    fwd = list(range(0, 70, 3))
    pp = fwd + fwd[-2:0:-1]            # 0..69 ja takaisin 66..3 (ei toisteta päitä)
    os.makedirs(outs, exist_ok=True)
    m.setdims("w_puhe")
    m.save([m.cell(V[i], "low", k, floor) for i in pp], f"{outs}/tyomies_puhe.png"); print("puhe", len(pp), "kuvaa (ping-pong)")
    m.setdims("w_kavely")
    wl = m.best_loop(V, 100, 166, 28, 56, "torso")   # hidas kävely videossa noin 100-166, sen jälkeen juoksu
    m.save([m.cell(V[i], "torso", k, floor) for i in wl], f"{outs}/tyomies_kavely.png"); print("kavely", len(wl), "kuvaa", wl[0], "-", wl[-1])
    m.setdims("w_juoksu")
    jl = m.best_loop(V, 168, 239, 16, 36, "torso")
    m.save([m.cell(V[i], "torso", k, floor) for i in jl], f"{outs}/tyomies_juoksu.png"); print("juoksu", len(jl), "kuvaa", jl[0], "-", jl[-1])
    m.setdims("w_idle")
    m.save([m.cell(V[0], "low", k, floor)], f"{outs}/tyomies_idle.png"); print("idle 1 kuva")

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else os.path.join(HERE, "..", "..", "Assets", "Resources", "Tyomies"))
