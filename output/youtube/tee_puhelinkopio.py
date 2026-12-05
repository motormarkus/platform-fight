"""Alle 30 Mt kopio puhelimelle."""
from fractions import Fraction
from pathlib import Path
import av

d = Path(__file__).resolve().parent
ic = av.open(str(d / "total_fist_lyhyt.mp4"))
oc = av.open(str(d / "total_fist_lyhyt_puhelin.mp4"), "w")
vs = oc.add_stream("libx264", rate=30)
vs.width, vs.height, vs.pix_fmt, vs.bit_rate = 1280, 720, "yuv420p", 2100000
au = oc.add_stream("aac", rate=48000, layout="stereo")
au.bit_rate = 128000
n = k = 0
for p in ic.demux():
    for f in p.decode():
        if isinstance(f, av.VideoFrame):
            if n % 2 == 0:
                g = f.reformat(1280, 720, "yuv420p")
                g.pts, g.time_base, g.pict_type = k, Fraction(1, 30), 0
                k += 1
                oc.mux(vs.encode(g))
            n += 1
        else:
            f.pts = None
            oc.mux(au.encode(f))
oc.mux(vs.encode(None))
oc.mux(au.encode(None))
oc.close()
