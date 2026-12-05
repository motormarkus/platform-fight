"""YouTube-kanavan banneri ja profiilikuva pelin omista kuvista (vain rajaus ja yhdistely)."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance

root = Path(__file__).resolve().parents[2]
art = Image.open(root / "Assets/Resources/Valikko/alkuvalikko.png").convert("RGB")
logo = Image.open(root / "Assets/Resources/Valikko/logo.png").convert("RGBA")
logo = logo.crop(logo.getchannel("A").point(lambda a: 255 if a > 20 else 0).getbbox())
out = Path(__file__).resolve().parent
W, H = 2560, 1440
# koordinaatit on mitattu 1916 px leveästä esikatselusta
k = art.width / 1916

full = art.resize((W, round(art.height * W / art.width)), Image.LANCZOS)
top = 375
# tausta: taivaan sini, joka tummuu ylöspäin (yläreunan keskiväri)
sky = full.crop((0, 0, W, 30)).resize((1, 1), Image.BOX).getpixel((0, 0))
bg = Image.new("RGB", (W, H), sky)
g = ImageDraw.Draw(bg)
for y in range(top + 110):
    f = 0.5 + 0.5 * min(1, y / top)
    g.line([(0, y), (W, y)], fill=tuple(round(c * f) for c in sky))
mask = Image.new("L", full.size, 255)
d = ImageDraw.Draw(mask)
for y in range(180):
    d.line([(0, y), (full.width, y)], fill=round(255 * y / 110))
bg.paste(full, (0, top), mask)

lw = 680
l = logo.resize((lw, round(logo.height * lw / logo.width)), Image.LANCZOS)
bg.paste(l, ((W - lw) // 2, 929 - l.height), l)
bg.save(out / "youtube_banneri_2560x1440.png")

# puhelimessa näkyvä alue tarkistusta varten
bg.crop(((W - 1546) // 2, (H - 423) // 2, (W + 1546) // 2, (H + 423) // 2)).save(out / "esikatselu_banneri_puhelin.png")

av = art.crop(tuple(round(v * k) for v in (625, 0, 1175, 550))).resize((800, 800), Image.LANCZOS)
av.save(out / "youtube_profiili_800x800.png")

m = Image.new("L", (800, 800), 0)
ImageDraw.Draw(m).ellipse((0, 0, 799, 799), fill=255)
prev = Image.new("RGB", (800, 800), "white")
prev.paste(av, (0, 0), m)
prev.save(out / "esikatselu_profiili_pyorea.png")
print(art.size)
