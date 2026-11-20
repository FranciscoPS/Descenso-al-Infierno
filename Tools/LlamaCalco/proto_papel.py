"""Prototipo de la llama "papel recortado": lenguaje de Belmont's Curse + movimiento de @ducvu_fx, continuo.

- Silueta: gota (fondo redondo, vientre, punta) doblada por un flujo que sube: ruido suave que desplaza mas arriba,
  balanceo lento con gancho en la punta y una onda en S que recorre la llama (ducvu).
- Erosion con RUIDO FACETADO (lineal por triangulos): sus curvas de nivel son tramos rectos, asi los bordes salen
  angulosos, de papel recortado (Belmont), y todo se mueve de forma continua al subir el ruido.
- Tres capas, como las llamas del suelo de la catedral de Belmont: jirones lejanos en el tono oscuro, una capa de
  atras en el color fuerte que asoma rota por los costados, y delante la llama clara, con huecos que dejan ver la de
  atras y el nucleo casi blanco abajo. Vetas claras que suben.
- Brillo suave en la base y pavesas en rombo que suben, se mecen y se encogen.
Es el prototipo de Assets/DescensoCartas3D/Shaders/VFX/LlamaPlana.shader: mismos calculos y mismos valores por defecto.
Uso: python -I proto_papel.py <salida.png> [param=valor ...]   (si la salida acaba en _g.png, cuadros grandes)
"""
import sys, math
import numpy as np
from PIL import Image

P = dict(
    aspecto=1.67,
    # silueta
    ancho=0.19, alto=0.9, vientre=0.22, fondo=0.08, afinado=0.85,
    # flujo
    warp=0.11, fx=2.2, fy=1.5, vsube=1.7, mece=0.10, vmece=0.32, gancho=0.10, onda=0.05, konda=4.5, vonda=2.6,
    # erosion facetada
    ex=6.0, ey=1.35, ve=2.0, ero0=0.18, ero1=1.5, ero_pot=1.5,
    # capa de atras (color fuerte) y jirones lejanos (tono oscuro)
    atras_ancho=1.5, atras_alto=1.12, atras_ero=0.8,
    lejos_ancho=1.9, lejos_alto=1.02, lejos_ero=1.2, lejos_alfa=0.85,
    # huecos dentro de la llama clara
    huecos=0.6, hx=7.5, hy=1.4, vh=1.6,
    # nucleo: calor suave que sube desde la base (el unico degradado, como el bloom de Belmont) y un corazon duro
    calor=0.75, calor_rx=0.09, calor_ry=0.30, c_nucleo=0.55, nucleo_caida=1.6,
    # los jirones de atras asoman de media altura para arriba
    jirones_desde=0.12, jirones_hasta=0.45,
    # vetas claras
    vetas=1.0, vx=6.0, vy=0.9, vv=1.5, veta_ancho=0.045,
    # brillo y pavesas
    brillo=0.4, brillo_r=0.30, pavesas=7, vpav=0.5, pav_r=0.018,
    semilla=0.0,
)
salida = sys.argv[1]
for a in sys.argv[2:]:
    k, v = a.split("=")
    P[k] = float(v)

PALETAS = {
    "fuego": ("FFFBE3", "FFE98A", "FF9A2E", "B4451C", "4A1405"),
    "cian": ("F2FFFD", "86F5E8", "32CFC3", "137F7A", "0B4A4C"),
    "sangre": ("FFE0C8", "FF8A5C", "F0283A", "A80C22", "3A0410"),
}
FONDO = np.array([0x2A, 0x5A, 0x55]) / 255.0


def hexc(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)]) / 255.0
def sat(x): return np.clip(x, 0.0, 1.0)


def smoothstep(a, b, x):
    t = sat((x - a) / (b - a))
    return t * t * (3 - 2 * t)


def hash2(ix, iy):
    n = np.sin(ix * 127.1 + iy * 311.7) * 43758.5453
    return n - np.floor(n)


def ruido_suave(px, py):
    cx = np.floor(px); cy = np.floor(py)
    fx = px - cx; fy = py - cy
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
    a = hash2(cx, cy); b = hash2(cx + 1, cy); c = hash2(cx, cy + 1); d = hash2(cx + 1, cy + 1)
    return (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fy


K1 = 0.36602540378   # (sqrt(3) - 1) / 2: sesgo a la rejilla triangular


def facetado(px, py):
    """Ruido lineal por triangulos (rejilla de simplex): plano en cada triangulo, asi sus curvas de nivel son rectas."""
    s = (px + py) * K1
    sx, sy = px + s, py + s
    ix, iy = np.floor(sx), np.floor(sy)
    fx, fy = sx - ix, sy - iy
    h00 = hash2(ix, iy); h11 = hash2(ix + 1, iy + 1)
    h10 = hash2(ix + 1, iy); h01 = hash2(ix, iy + 1)
    abajo = h00 * (1 - fx) + h10 * (fx - fy) + h11 * fy
    arriba = h00 * (1 - fy) + h01 * (fy - fx) + h11 * fx
    return np.where(fx >= fy, abajo, arriba)


def facetado_fbm(px, py):
    return 0.62 * facetado(px, py) + 0.38 * facetado(px * 2.13 + 5.2, py * 2.13 + 1.7)


def gota(xw, y, ancho, alto):
    """Campo de la gota: 1 en el eje del vientre, 0 en el borde, negativo fuera."""
    base = np.sqrt(sat(y / P["fondo"]))
    punta = np.power(sat((alto - y) / (alto * (1 - P["vientre"]))), P["afinado"])
    hw = ancho * base * np.where(y < alto * P["vientre"], 1.0, punta)
    return 1 - np.abs(xw) / np.maximum(hw, 1e-4)


def llama(W, H, T, paleta):
    sem = P["semilla"]
    T = T + sem * 3.17
    u = (np.arange(W) + 0.5) / W
    v = 1 - (np.arange(H) + 0.5) / H
    x, y = np.meshgrid((u - 0.5) * P["aspecto"], v)

    # flujo: todo se desplaza mas cuanto mas arriba, y lo que lo desplaza sube
    n1 = ruido_suave(x * P["fx"] + sem * 13, y * P["fy"] - T * P["vsube"])
    w = 6.2832 * P["vmece"]
    mece = math.sin(T * w + sem) * 0.6 + math.sin(T * w * 1.7 + sem * 2) * 0.4
    gancho = math.sin(T * w * 0.6 + sem * 3) * P["gancho"]
    dx = ((n1 - 0.5) * 2 * P["warp"] * y ** 1.2 + mece * P["mece"] * y * y
          + gancho * smoothstep(0.5, 1.0, y) ** 2
          + np.sin(y * P["konda"] - T * P["vonda"] + sem) * P["onda"] * y)
    xw = x - dx

    fuerza = P["ero0"] + P["ero1"] * y ** P["ero_pot"]
    # delante: la llama clara
    F = gota(xw, y, P["ancho"], P["alto"]) - facetado_fbm(xw * P["ex"] + sem * 7, y * P["ey"] - T * P["ve"]) * fuerza
    # atras: color fuerte, mas ancha y alta, otro ruido
    Fb = gota(xw, y, P["ancho"] * P["atras_ancho"], P["alto"] * P["atras_alto"]) - facetado_fbm(xw * P["ex"] * 0.8 + 17, y * P["ey"] * 0.9 - T * P["ve"] * 1.1) * fuerza * P["atras_ero"]
    # lejos: jirones en el tono oscuro
    Fl = gota(xw, y, P["ancho"] * P["lejos_ancho"], P["alto"] * P["lejos_alto"]) - facetado_fbm(xw * P["ex"] * 0.7 + 41, y * P["ey"] * 0.8 - T * P["ve"] * 1.2) * fuerza * P["lejos_ero"]
    sube = smoothstep(P["jirones_desde"], P["jirones_hasta"], y)
    Fl = Fl - (1 - sube) * 0.9
    Fb = Fb - (1 - sube) * 0.25
    # huecos en la llama clara: donde un ruido facetado que sube pasa de un umbral (crece con la altura)
    hueco = facetado_fbm(xw * P["hx"] + 63, y * P["hy"] - T * P["vh"]) > (P["huecos"] + (1 - y) * 0.25)
    # vetas claras que suben
    vn = ruido_suave(xw * P["vx"] + 31 + sem, y * P["vy"] - T * P["vv"])
    veta = (np.abs(vn - 0.5) < P["veta_ancho"]) & (y > 0.15)

    nuc, cla, cue, som, tin = (hexc(c) for c in PALETAS[paleta])
    col = np.broadcast_to(FONDO, F.shape + (3,)).copy()
    alfa = np.zeros(F.shape)

    def pinta(mask, c, a=1.0):
        col[mask] = col[mask] * (1 - a) + c * a; alfa[mask] = np.maximum(alfa[mask], a)

    pinta(Fl > 0, som, P["lejos_alfa"])
    pinta(Fb > 0, cue)
    pinta((Fb > 0) & veta, cla)
    delante = (F > 0) & ~(hueco & (F < 0.55))
    pinta(delante, cla)
    # calor: degradado suave desde la base del eje, solo dentro de la llama clara
    calor = np.exp(-((xw / P["calor_rx"]) ** 2 + ((y - 0.06) / P["calor_ry"]) ** 2)) * P["calor"]
    col[delante] = col[delante] + (nuc - col[delante]) * calor[delante][..., None]
    pinta(F - y * P["nucleo_caida"] > P["c_nucleo"], nuc)

    # pavesas: rombos que suben, se mecen y se encogen
    for k in range(int(P["pavesas"])):
        fase = k / P["pavesas"] + float(hash2(k, 3.1 + sem)) * 0.5
        c = T * P["vpav"] + fase
        vuelta = math.floor(c); p = c - vuelta
        hx = float(hash2(k + vuelta * 7, 1.3 + sem)) - 0.5
        px = hx * P["ancho"] * 1.8 + math.sin(p * 7 + k) * 0.035 * p
        py = 0.3 + p * 0.8
        r = P["pav_r"] * (1 - p) * (0.6 + 0.8 * float(hash2(k + vuelta * 7, 9.9)))
        m = (np.abs(x - px) + np.abs(y - py) * 0.6) < r
        pinta(m, nuc if k % 2 else cla)

    # brillo suave en la base (aditivo)
    g = np.exp(-((x / (P["brillo_r"] * 1.3)) ** 2 + ((y - 0.1) / P["brillo_r"]) ** 2)) * P["brillo"]
    col = col + cla * g[..., None] * (1 - alfa[..., None] * 0.7)
    return (np.clip(col, 0, 1) * 255).astype(np.uint8)


def hoja(salida, W=200):
    H = int(W / P["aspecto"])
    filas = []
    for paso, paletas in ((1 / 24.0, ("fuego", "cian", "sangre")), (0.25, ("fuego", "cian"))):
        for paleta in paletas:
            filas.append(np.concatenate([llama(W, H, 10 + i * paso, paleta) for i in range(12)], axis=1))
    Image.fromarray(np.concatenate(filas, axis=0)).save(salida)
    print(salida)


def grande(salida, tiempos=(10.0, 10.6, 11.3), W=420):
    H = int(W / P["aspecto"])
    filas = []
    for paleta in ("fuego", "cian", "sangre"):
        filas.append(np.concatenate([llama(W, H, t, paleta) for t in tiempos], axis=1))
    lienzo = np.concatenate(filas, axis=0)
    Image.fromarray(lienzo).save(salida); print(salida)


if __name__ == "__main__":
    if salida.endswith("_g.png"):
        grande(salida)
    else:
        hoja(salida)
