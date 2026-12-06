"""Lyhyt esittelyvideo OBS-tallenteista (leikkaus + pelin omat kuvat, ei muuta)."""
from fractions import Fraction
from pathlib import Path
import av
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFont

root = Path(__file__).resolve().parents[2]
out = Path(__file__).resolve().parent / "total_fist_lyhyt.mp4"
videos = sorted((Path.home() / "Videos").glob("2026-*.mp4"))
W, H, FPS, SR = 1920, 1080, 60, 48000

# (videon numero vanhimmasta tai "R<n>" = projektin Recordings/Movie_n, alku s, kesto s)
CLIPS = [
    ("R10", 56.0, 5.0),  # Uccopulco: El Loippari, tappelu ja bändi
    (32, 17.0, 6.0),     # valtatie moottoripyörällä (ei tekstiä ruudulla)
    ("R10", 300.0, 5.0), # laivan kansi
    (34, 45.5, 10.5),    # Texas Hold'em: all-in ja potin voitto
    (2, 47.8, 5.0),      # Bööni-hörppy ja pärinä
    (1, 150.0, 4.0),     # Joulupukki kaksin
    (38, 52.0, 8.0, "2 PELAAJAA"),  # co-op: snookerbaarin joukkotappelu
    (36, 72.8, 3.2),     # Roccon rullalautatemppu
    (37, 218.0, 8.0),    # co-op: Horhe-pomo
    (39, 264.0, 6.0),    # co-op: Metsuri-pomo
    (35, 20.5, 6.0),     # Ruby S-Clubilla merimieskännissä
    (35, 76.5, 4.0),     # S-Club: telkkarit lentää
    ("R12", 102.0, 6.5), # dinerin piirakkasota
    (31, 188.0, 3.5),    # pelihalli: joukkotappelu
    (31, 150.0, 5.0),    # Tähtipyssy: pomotaistelu
    (7, 434.0, 4.0),     # viidakko: räjähdys
    (11, 24.5, 6.5),     # viidakko: Rocco ja amatsoni suutelevat
    (30, 50.0, 4.5),     # häät
    (16, 131.0, 4.0),    # kuun pinta: korkea hyppy ja robotit
    (16, 139.0, 4.0),    # kuun pinta: robotit leijuvat
    (21, 80.0, 5.0),     # kuun labra: Robottipomo ja koe-olento
]

art = Image.open(root / "Assets/Resources/Valikko/alkuvalikko.png").convert("RGB")
logo = Image.open(root / "Assets/Resources/Valikko/logo.png").convert("RGBA")
logo = logo.crop(logo.getchannel("A").point(lambda a: 255 if a > 20 else 0).getbbox())


def card(lines, dim):
    """Introkuva koko leveydellä, logo ja tekstit päällä."""
    full = art.resize((W, round(art.height * W / art.width)), Image.LANCZOS)
    img = Image.new("RGB", (W, H), (0, 0, 0))
    img.paste(ImageEnhance.Brightness(full).enhance(dim), (0, (H - full.height) // 2))
    l = logo.resize((760, round(logo.height * 760 / logo.width)), Image.LANCZOS)
    img.paste(l, ((W - l.width) // 2, 690 - l.height // 2 if not lines else 300 - l.height // 2), l)
    d = ImageDraw.Draw(img)
    font = ImageFont.truetype("C:/Windows/Fonts/impact.ttf", 78)
    for i, t in enumerate(lines):
        d.text((W // 2, 640 + i * 105), t, font=font, fill="white", anchor="mm",
               stroke_width=5, stroke_fill="black")
    return np.asarray(img)


oc = av.open(str(out), "w")
vs = oc.add_stream("libx264", rate=FPS)
vs.width, vs.height, vs.pix_fmt = W, H, "yuv420p"
vs.options = {"crf": "18", "preset": "medium"}
au = oc.add_stream("aac", rate=SR, layout="stereo")
au.bit_rate = 192000
vn = an = 0


def put_video(frame):
    global vn
    frame.pts, frame.time_base = vn, Fraction(1, FPS)
    vn += 1
    oc.mux(vs.encode(frame))


sound = []


def put_audio(samples):
    sound.append(samples)


def level(x):
    """Tasaa voimakkuuden koko videolle: hiljaiset kohdat ylös, kovat alas, piikit kuriin."""
    hop = SR // 100
    p = np.mean(x ** 2, axis=0)
    p = p[: len(p) // hop * hop].reshape(-1, hop).mean(axis=1)
    rms = np.sqrt(np.convolve(p, np.ones(60) / 60, "same"))
    gain = np.clip((0.12 / np.maximum(rms, 1e-4)) ** 0.85, 0.25, 5.0)
    gain = np.convolve(np.pad(gain, 25, mode="edge"), np.ones(51) / 51, "valid")
    y = x * np.interp(np.arange(x.shape[1]), np.arange(len(gain)) * hop + hop / 2, gain)
    knee = 0.4
    a = np.abs(y)
    y = np.where(a > knee, np.sign(y) * (knee + (0.9 - knee) * np.tanh((a - knee) / (0.9 - knee))), y)
    return y.astype(np.float32)


def write_audio():
    global an
    x = level(np.concatenate(sound, axis=1))
    for i in range(0, x.shape[1], 1024):
        f = av.AudioFrame.from_ndarray(np.ascontiguousarray(x[:, i:i + 1024]), format="fltp", layout="stereo")
        f.sample_rate, f.pts, f.time_base = SR, an, Fraction(1, SR)
        an += f.samples
        oc.mux(au.encode(f))


def fade(i, n, edge):
    return min(1.0, (i + 1) / edge, (n - i) / edge)


def still(rgb, seconds):
    n = round(seconds * FPS)
    for i in range(n):
        k = fade(i, n, 20)
        put_video(av.VideoFrame.from_ndarray((rgb * k).astype(np.uint8), format="rgb24").reformat(format="yuv420p"))
    put_audio(np.zeros((2, round(seconds * SR)), np.float32))


def caption(text):
    """Läpinäkyvä tekstikerros ruudun alaosaan."""
    img = Image.new("RGBA", (W, H))
    ImageDraw.Draw(img).text((W // 2, 900), text, font=ImageFont.truetype("C:/Windows/Fonts/impact.ttf", 110),
                             fill="white", anchor="mm", stroke_width=7, stroke_fill="black")
    return img


def clip(num, start, dur, text=None):
    if isinstance(num, str):
        path = str(root / "Recordings" / f"Movie_{int(num[1:]):03d}.mp4")
    else:
        path = str(videos[num - 1])
    n = round(dur * FPS)
    over = caption(text) if text else None
    with av.open(path) as c:
        s = c.streams.video[0]
        c.seek(int(start * 1e6))
        frames = c.decode(s)
        cur, nxt = next(frames), next(frames)
        for i in range(n):  # ajan mukaan: 30 fps tallenteet pysyvät oikeassa nopeudessa
            t = start + (i + 0.5) / FPS
            while nxt is not None and nxt.time <= t:
                cur, nxt = nxt, next(frames, None)
            k = fade(i, n, 6)
            h = round(cur.height * W / cur.width / 2) * 2
            if h < H - 8:  # leveä tallenne: mustat palkit, ei venytystä
                a = np.zeros((H, W, 3), np.uint8)
                a[(H - h) // 2:(H - h) // 2 + h] = cur.reformat(W, h, "rgb24").to_ndarray()
                f = av.VideoFrame.from_ndarray(a, format="rgb24")
            else:
                f = cur.reformat(W, H, "rgb24")
            if over and i < 3 * FPS:  # teksti näkyy pätkän ensimmäiset 3 s
                img = f.to_image().convert("RGBA")
                img.alpha_composite(over)
                f = av.VideoFrame.from_image(img.convert("RGB"))
            if k < 1:
                f = av.VideoFrame.from_ndarray((f.to_ndarray() * k).astype(np.uint8), format="rgb24")
            put_video(f.reformat(format="yuv420p"))
    want = round(dur * SR)
    buf = np.zeros((2, want), np.float32)
    with av.open(path) as c:
        s = c.streams.audio[0]
        c.seek(int(max(0, start - 0.5) * 1e6))
        rs = av.AudioResampler(format="fltp", layout="stereo", rate=SR)
        for f in c.decode(s):
            if f.time > start + dur:
                break
            t = f.time
            for g in rs.resample(f):
                a = g.to_ndarray()
                at = round((t - start) * SR)
                lo, hi = max(0, -at), min(a.shape[1], want - at)
                if hi > lo:
                    buf[:, at + lo:at + hi] = a[:, lo:hi]
    ramp = np.minimum(1, np.minimum(np.arange(want), np.arange(want)[::-1]) / (0.08 * SR))
    put_audio((buf * ramp).astype(np.float32))


still(card([], 1.0), 2.5)
for c_ in CLIPS:
    clip(*c_)
    print(c_, flush=True)
still(card(["EARLY ACCESS TULOSSA", "TILAA KANAVA"], 0.35), 4.0)
write_audio()
oc.mux(vs.encode(None))
oc.mux(au.encode(None))
oc.close()
print(out, vn / FPS, "s")
