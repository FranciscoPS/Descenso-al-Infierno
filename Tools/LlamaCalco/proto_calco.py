"""Prototipo del shader LlamaPlana: el ciclo calcado del video (poses_llama.txt) reproducido a su ritmo, en estilo cel.

Dibuja la hoja que el shader dibujaria: los dibujos del ciclo a FPS_DIBUJOS (fila 1 y 2, con la paleta del video y la
cian) y un cuadro cada 0,3 s de un brasero con espejo y desfase (fila 3 y 4). Con suavizado > 0 cada dibujo se funde
con el siguiente en la ultima parte de su tiempo.
Uso: python -I proto_calco.py <poses_llama.txt> <salida.png> [param=valor ...]
"""
import sys, math
import numpy as np
from PIL import Image

P = dict(
    aspecto=1.6, velocidad=1.0, suavizado=0.35, respira=0.03,
    s1=0.025, k1=3.0, v1=1.6, s2=0.01, k2=6.5, v2=2.7,
    escala=3.0, sube=1.4, rasgado=0.03, desgarro=0.5, volumen=0.02,
    borde=0.045, extra=0.085, filo=0.012,
    espinas=2, ritmo_esp=0.5, esp_largo=0.28, esp_ancho=0.045, esp_incl=0.5,
    tinta_px=0.0, semilla=0.0, espejo=1.0, desfase=0.0,
)
poses_path, salida = sys.argv[1], sys.argv[2]
for a in sys.argv[3:]:
    k, v = a.split("=")
    P[k] = float(v)

PALETAS = {
    "fuego": ("FFF7C0", "FFE45A", "FF8A1E", "E9401A", "5A1406"),
    "cian": ("F4FFFC", "A6FFF0", "5BE8DA", "1FA39C", "0B4A4C"),
    "sangre": ("FFE0C8", "FF8A5C", "F0283A", "A80C22", "3A0410"),
}
FONDO = np.array([0x2A, 0x5A, 0x55]) / 255.0

lineas = [l.rstrip("\n") for l in open(poses_path, encoding="utf-8")]
cab = dict(kv.split("=") for kv in lineas[0].lstrip("# ").split())
N, FPS = int(cab["N"]), float(cab["fps"])
POSES, SUELTOS = [], []
for l in lineas[1:]:
    if not l.strip():
        continue
    a, _, b = l.partition("|")
    xs = [float(v) for v in a.split()]
    POSES.append(np.array([(xs[i], xs[i + 1]) for i in range(0, len(xs), 2)]))
    bs = [float(v) for v in b.split()]
    SUELTOS.append([(bs[i], bs[i + 1], bs[i + 2]) for i in range(0, len(bs), 3)][:2])
NP = len(POSES)


def hexc(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)]) / 255.0
def frac(x): return x - np.floor(x)
def sat(x): return np.clip(x, 0.0, 1.0)


def smoothstep(a, b, x):
    t = sat((x - a) / (b - a))
    return t * t * (3 - 2 * t)


def az(n):
    return frac(np.sin(n * 127.1 + 311.7) * 43758.5453)


def hash2(px, py):
    px = frac(px * 123.34); py = frac(py * 456.21)
    d = px * (px + 45.32) + py * (py + 45.32)
    return frac((px + d) * (py + d))


def ruido2(px, py):
    cx = np.floor(px); cy = np.floor(py)
    fx = px - cx; fy = py - cy
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
    a = hash2(cx, cy); b = hash2(cx + 1, cy); c = hash2(cx, cy + 1); d = hash2(cx + 1, cy + 1)
    ab = a + (b - a) * fx; cd = c + (d - c) * fx
    return ab + (cd - ab) * fy


def sdf_poligono(px, py, V):
    n = len(V)
    d = (px - V[0, 0]) ** 2 + (py - V[0, 1]) ** 2
    s = np.ones_like(px)
    for i in range(n):
        j = (i + n - 1) % n
        ex, ey = V[j, 0] - V[i, 0], V[j, 1] - V[i, 1]
        wx, wy = px - V[i, 0], py - V[i, 1]
        h = np.clip((wx * ex + wy * ey) / max(ex * ex + ey * ey, 1e-12), 0, 1)
        bx, by = wx - ex * h, wy - ey * h
        d = np.minimum(d, bx * bx + by * by)
        c1 = py >= V[i, 1]; c2 = py < V[j, 1]; c3 = ex * wy > ey * wx
        flip = (c1 & c2 & c3) | (~c1 & ~c2 & ~c3)
        s = np.where(flip, -s, s)
    return s * np.sqrt(d)


def llama(W, H, T, paleta):
    sem = P["semilla"]
    T = T + sem * 3.17
    u = (np.arange(W) + 0.5) / W
    v = 1 - (np.arange(H) + 0.5) / H
    x, y = np.meshgrid((u - 0.5) * P["aspecto"] * P["espejo"], v)
    xs = x - (np.sin(y * P["k1"] - T * P["v1"] + sem) * P["s1"] + np.sin(y * P["k2"] - T * P["v2"] + sem * 2.3) * P["s2"]) * y

    c = T * P["velocidad"] * FPS + P["desfase"] * NP
    k = math.floor(c)
    f = sat((c - k - (1 - P["suavizado"])) / max(P["suavizado"], 1e-4)); f = f * f * (3 - 2 * f)
    ia, ib = k % NP, (k + 1) % NP
    escala = 1 + P["respira"] * math.sin(T * 2.1 + sem)
    V = (POSES[ia] + (POSES[ib] - POSES[ia]) * f) * escala
    d = sdf_poligono(xs, y, V)
    for (sx, sy, sr), fac in [(s, 1 - f) for s in SUELTOS[ia]] + [(s, f) for s in SUELTOS[ib]]:
        r = sr * fac * escala
        if r > 1e-4:
            d = np.minimum(d, np.sqrt((xs - sx * escala) ** 2 + (y - sy * escala) ** 2) - r)
    subeT = T * P["sube"]
    qx = xs * P["escala"] + sem * 37; qy = y * P["escala"] * 0.75 - subeT
    grande = ruido2(qx, qy)
    fino = ruido2(qx * 2.2 + 7.3, qy * 2.2 - subeT * 0.7)
    d = d + (grande * 0.55 + fino * 0.45 - 0.5) * P["rasgado"] * smoothstep(P["desgarro"], 1.0, y)
    dn = d + P["borde"] + (fino - 0.5) * P["volumen"]
    dnu = dn + P["extra"] + y * 0.03 + (grande - 0.5) * P["volumen"]

    for e in range(int(P["espinas"])):
        ciclo = T * P["ritmo_esp"] + e / max(P["espinas"], 1) + az(e + 90 + sem) * 0.3
        vuelta = math.floor(ciclo); q = ciclo - vuelta
        s = e * 6.7 + vuelta * 2.1 + sem + 90
        lado = 1.0 if az(s) > 0.5 else -1.0
        cy = 0.12 + q * 0.7
        fila = int(np.clip((1 - cy) * H, 0, H - 1))
        dentro_fila = np.where(dnu[fila] < 0)[0]
        if len(dentro_fila) == 0: continue
        col = dentro_fila.max() if lado > 0 else dentro_fila.min()
        cx = xs[fila, col]
        L = P["esp_largo"] * (0.7 + 0.6 * az(s + 1)) * min(1.0, q / 0.2) * min(1.0, (1 - q) / 0.2)
        a = P["esp_ancho"]
        dx, dy = -lado * math.cos(P["esp_incl"]), math.sin(P["esp_incl"])
        R = (L * L * 0.25 + a * a) / (2 * a)
        nx, ny = -dy * (R - a), dx * (R - a)
        dA = np.sqrt((xs - (cx + nx)) ** 2 + (y - (cy + ny)) ** 2) - R
        dB = np.sqrt((xs - (cx - nx)) ** 2 + (y - (cy - ny)) ** 2) - R
        dnu = np.maximum(dnu, -np.maximum(dA, dB))

    gy, gx = np.gradient(d)
    fw = np.maximum(np.abs(gx) + np.abs(gy), 1e-6)
    dentro = smoothstep(0.5, -0.5, d / fw)
    nuc, cla, cue, som, tin = (hexc(c) for c in PALETAS[paleta])
    col = np.broadcast_to(som, d.shape + (3,)).copy()
    def mezcla(col, c, m): return col + (c - col) * m[..., None]
    def bajo(val): return smoothstep(0.5, -0.5, val / fw)
    col = mezcla(col, cue, bajo(d + P["filo"]))
    col = mezcla(col, cla, bajo(dn))
    col = mezcla(col, nuc, bajo(dnu))
    if P["tinta_px"] > 0:
        col = mezcla(col, tin, smoothstep(-P["tinta_px"] - 0.5, -P["tinta_px"] + 0.5, d / fw) * 0.9)
    out = col * dentro[..., None] + FONDO * (1 - dentro[..., None])
    return (np.clip(out, 0, 1) * 255).astype(np.uint8)


def hoja(salida, W=176):
    H = int(W / P["aspecto"])
    filas = []
    n = NP + 1
    for paleta in ("fuego", "cian"):
        filas.append(np.concatenate([llama(W, H, i / FPS / P["velocidad"], paleta) for i in range(n)], axis=1))
    P["espejo"], P["desfase"], P["semilla"] = -1.0, 0.4, 1.0
    for paleta in ("fuego", "sangre"):
        filas.append(np.concatenate([llama(W, H, 10 + i * 0.3, paleta) for i in range(n)], axis=1))
    Image.fromarray(np.concatenate(filas, axis=0)).save(salida)
    print(salida)


if __name__ == "__main__":
    hoja(salida)
