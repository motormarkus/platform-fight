"""Horhen uudet videot (10.12.2026) avainnetaan välimuistiin: <ulos>/<video>/<nnn>.png (BGRA, koko 1280x720).
Ajo: python Tools/HorheAssets/key_horhe_videos.py <ulos>"""
import os, sys, cv2
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "Tools", "TonyAssets"))
from rekey_tony import key_soft
SRC = "F:/total fist tavaraa/horhe_lahteet/"
VIDS = ["horhe_potkut_iskut", "horhe_idle_kavely", "horhe_kaatuminen"]
out = sys.argv[1]
for v in VIDS:
    d = os.path.join(out, v); os.makedirs(d, exist_ok=True)
    c = cv2.VideoCapture(SRC + v + ".mp4"); i = 0
    while True:
        ok, f = c.read()
        if not ok: break
        p = f"{d}/{i:03d}.png"
        if not os.path.exists(p): cv2.imwrite(p, cv2.cvtColor(key_soft(f), cv2.COLOR_RGBA2BGRA))
        i += 1
    print(v, i)
