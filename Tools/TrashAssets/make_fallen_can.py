"""Kaatunut roskapönttö + kansi maassa käyttäjän kuvasta (9.12.2026) -> Assets/Resources/Roskis/.
Koko: pöntön leveys W_CAN px (ppu 100, Crate.visualScale 0,64). Sävy sovitetaan pystypöntön (roskis.png) kirkkauteen: V' = A*V + B (kiilto pois).
Ajo: python Tools/TrashAssets/make_fallen_can.py <kuva.png>"""
import sys, cv2, numpy as np
W_CAN = 240
A, B = 0.56, 38.0   # kaatunut: keskiarvo 134 -> 113, 90 % 218 -> 160 (pystypönttö 113 / 160)

def main(src):
    im = cv2.imread(src, cv2.IMREAD_UNCHANGED)
    a = (im[:, :, 3] > 10).astype(np.uint8)
    n, lab, st, cen = cv2.connectedComponentsWithStats(a, 8)
    big = [i for i in range(1, n) if st[i, 4] > 500]
    can = np.isin(lab, [i for i in big if cen[i][0] < im.shape[1] * 0.56]); lid = np.isin(lab, [i for i in big if cen[i][0] >= im.shape[1] * 0.56])
    k = W_CAN / (np.where(can.any(0))[0].max() - np.where(can.any(0))[0].min() + 1)
    for name, m in (("roskis_kaatunut", can), ("roskis_kansi_maassa", lid)):
        ys, xs = np.where(m); x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
        c = im[y0:y1, x0:x1].copy(); c[~m[y0:y1, x0:x1]] = 0
        hsv = cv2.cvtColor(c[:, :, :3], cv2.COLOR_BGR2HSV).astype(np.float32)
        hsv[:, :, 2] = np.clip(hsv[:, :, 2] * A + B, 0, 255)
        c[:, :, :3] = cv2.cvtColor(hsv.astype(np.uint8), cv2.COLOR_HSV2BGR)
        f = c.astype(np.float32); al = f[..., 3:4] / 255; f[..., :3] *= al
        r = cv2.resize(f, (round((x1 - x0) * k), round((y1 - y0) * k)), interpolation=cv2.INTER_AREA); al = r[..., 3:4] / 255
        r[..., :3] = np.where(al > 1e-3, r[..., :3] / np.maximum(al, 1e-3), 0)
        out = np.zeros((r.shape[0] + 4, r.shape[1] + 4, 4), np.uint8); out[2:-2, 2:-2] = r.clip(0, 255)
        ok, buf = cv2.imencode(".png", out); open(f"Assets/Resources/Roskis/{name}.png", "wb").write(buf.tobytes())
        hv = cv2.cvtColor(out[:, :, :3], cv2.COLOR_BGR2HSV)[:, :, 2][out[:, :, 3] > 200]
        print(name, out.shape, "kirkkaus ka", round(hv.mean(), 1), "90%", np.percentile(hv, 90))

if __name__ == "__main__":
    main(sys.argv[1])
