"""Prototipo de la "llama viva": diseno propio, procedimental y continuo, con lo aprendido de las referencias.

Fundamentos que aplica:
- flujo hacia arriba: todo lo que modula la forma (ondas de la espina, bultos del ancho, mordiscos) viaja de la base
  a la punta; la base queda quieta y la punta se mueve mas y mas rapido;
- formas de @ducvu_fx: curvas largas que acaban en picos (los mordiscos se restan con interseccion dura), gancho en
  la punta, garra de media luna, trozos que se desprenden y desaparecen;
- estilo cel de Belmont: bandas planas (filo de sombra, cuerpo, claro, nucleo), el nucleo parpadea mas rapido;
- nada se repite: ruido lento para la inclinacion, cada mordisco y cada lengua con su azar, respiracion.
Uso: python -I proto_viva.py <salida.png> [param=valor ...]
"""
import sys, math
import numpy as np
from PIL import Image

P = dict(
    aspecto=1.67,
    # espina
    inclina=0.3, vel_inclina=0.35, gancho=0.2, vel_gancho=0.5,
    a1=0.09, k1=3.5, v1=2.6, a2=0.03, k2=9.0, v2=3.5,
    # cuerpo
    ancho=0.27, fondo=0.1, afinado=0.75, alto=0.8,
    bultos=0.35, k_bultos=3.0, v_bultos=1.6,
    respira=0.04, vel_respira=1.1,
    # mordiscos
    mordiscos=4, vel_mord=0.5, r_mord=0.15, crece=1.0, hunde=0.45,
    # garra y lenguas
    garra=0.13, lenguas=2, vel_lengua=0.7, r_lengua=0.07, sube_lengua=0.4,
    # interior
    filo=0.012, borde=0.045, extra=0.08, parpadeo=0.015, k_nucleo=6.0, v_nucleo=2.6,
    espinas=2, vel_esp=0.5, esp_largo=0.26, esp_ancho=0.04, esp_incl=0.5,
    tinta_px=0.0, cuadros=0.0, semilla=0.0,
)
salida = sys.argv[1]
for a in sys.argv[2:]:
    k, v = a.split("=")
    P[k] = float(v)

PALETAS = {
    "fuego": ("FFF7C0", "FFE45A", "FF8A1E", "E9401A", "5A1406"),
    "cian": ("F4FFFC", "A6FFF0", "5BE8DA", "1FA39C", "0B4A4C"),
    "sangre": ("FFE0C8", "FF8A5C", "F0283A", "A80C22", "3A0410"),
}
FONDO = np.array([0x2A, 0x5A, 0x55]) / 255.0


def hexc(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)]) / 255.0
def frac(x): return x - np.floor(x)
def sat(x): return np.clip(x, 0.0, 1.0)


def smoothstep(a, b, x):
    t = sat((x - a) / (b - a))
    return t * t * (3 - 2 * t)


def az(n):
    return frac(np.sin(n * 127.1 + 311.7) * 43758.5453)


def ruido1(t):
    c = np.floor(t); f = t - c; f = f * f * (3 - 2 * f)
    return az(c) + (az(c + 1) - az(c)) * f


def espina(s, T, sem):
    """x del eje de la llama a la altura s (0..1)."""
    L = (ruido1(T * P["vel_inclina"] + sem) - 0.5) * 2 * P["inclina"]
    g = (ruido1(T * P["vel_gancho"] + 7.7 + sem) - 0.5) * 2 * P["gancho"]
    ondas = (np.sin(s * P["k1"] - T * P["v1"] + sem) * P["a1"] + np.sin(s * P["k2"] - T * P["v2"] + sem * 2.3) * P["a2"])
    return L * s * s + g * smoothstep(0.55, 1.0, s) ** 2 + ondas * s ** 1.5


def radio(s, lado, T, sem):
    """Medio ancho del cuerpo a la altura s, por costado; los bultos suben."""
    base = np.sqrt(sat(s / P["fondo"]))
    punta = np.power(sat((P["alto"] - s) / P["alto"]), P["afinado"])
    bul = (ruido1(s * P["k_bultos"] - T * P["v_bultos"] + lado * 31.0 + sem) - 0.5) * 2 * P["bultos"]
    return P["ancho"] * base * punta * (1 + bul * s)


def llama(W, H, T, paleta):
    sem = P["semilla"]
    if P["cuadros"] > 0.5:
        T = math.floor(T * P["cuadros"]) / P["cuadros"]
    T = T + sem * 3.17
    u = (np.arange(W) + 0.5) / W
    v = 1 - (np.arange(H) + 0.5) / H
    x, y = np.meshgrid((u - 0.5) * P["aspecto"], v)
    esc = 1 + P["respira"] * math.sin(T * P["vel_respira"] * 2 * math.pi + sem)
    y = y / esc; x = x / esc

    xs = x - espina(y, T, sem)
    lado = np.where(xs >= 0, 1.0, -1.0)
    r = np.where(xs >= 0, radio(y, 1.0, T, sem), radio(y, -1.0, T, sem))
    d = np.abs(xs) - r                              # tubo alrededor de la espina (distancia aproximada)
    d = np.where(y > P["alto"], np.maximum(d, y - P["alto"]), d)

    # mordiscos: suben por los costados, crecen, y donde su arco corta el cuerpo queda un pico
    for i in range(int(P["mordiscos"])):
        ciclo = T * P["vel_mord"] + i / P["mordiscos"] + az(i + sem * 5) * 0.4
        vuelta = math.floor(ciclo); p = ciclo - vuelta
        s_ = i * 7.31 + vuelta * 3.7 + sem
        lado_m = 1.0 if az(s_) > 0.5 else -1.0
        ym = 0.05 + p * 1.1
        R = P["r_mord"] * (0.6 + 0.8 * az(s_ + 1)) * (0.4 + P["crece"] * p)
        rm = float(radio(np.array(min(ym, P["alto"] - 1e-3)), lado_m, T, sem))
        xm = float(espina(np.array(ym), T, sem)) + lado_m * (rm + R * P["hunde"])
        dm = R - np.sqrt((x - xm) ** 2 + (y - ym) ** 2)
        d = np.maximum(d, dm)

    # garra: media luna en la punta, girada hacia donde se inclina
    rg = P["garra"]
    L = (ruido1(T * P["vel_inclina"] + sem) - 0.5) * 2
    ya = P["alto"] - rg * 0.6                                       # anclada dentro del tubo, cerca de la punta
    cxg, cyg = float(espina(np.array(ya), T, sem)) + L * rg * 0.5, ya
    hueco = (cxg - L * rg * 0.9, cyg - rg * 0.5)                   # el hueco abajo y hacia dentro: la garra apunta afuera y arriba
    dg = np.maximum(np.sqrt((x - cxg) ** 2 + (y - cyg) ** 2) - rg, -(np.sqrt((x - hueco[0]) ** 2 + (y - hueco[1]) ** 2) - rg * 0.95))
    d = np.minimum(d, dg)

    # lenguas que se desprenden de la punta: nacen donde estaba la punta, suben, se encogen y desaparecen
    for i in range(int(P["lenguas"])):
        ciclo = T * P["vel_lengua"] + i / max(P["lenguas"], 1) + az(i + 80 + sem) * 0.3
        vuelta = math.floor(ciclo); p = ciclo - vuelta
        t0 = (vuelta + i / max(P["lenguas"], 1) + az(i + 80 + sem) * 0.3) / P["vel_lengua"]   # instante en que nacio
        x0 = float(espina(np.array(P["alto"]), t0 - sem * 3.17 + sem * 3.17, sem))
        lado_l = 1.0 if az(vuelta * 1.9 + i) > 0.5 else -1.0
        yl = P["alto"] - 0.02 + p * P["sube_lengua"]
        xl = x0 + lado_l * p * 0.1 + math.sin(p * 6.0 + vuelta) * 0.03 * p
        rl = P["r_lengua"] * (1 - p) * (0.7 + 0.6 * az(vuelta + i * 3.3))
        if rl < 1e-3: continue
        ang = math.atan2(1.0, lado_l * 0.6)
        hx, hy = xl - math.cos(ang) * rl * 0.6, yl - math.sin(ang) * rl * 0.6
        dl = np.maximum(np.sqrt((x - xl) ** 2 + (y - yl) ** 2) - rl, -(np.sqrt((x - hx) ** 2 + (y - hy) ** 2) - rl * 0.9))
        d = np.minimum(d, dl)

    # interior: claro y nucleo por distancia; el nucleo parpadea mas rapido
    dn = d + P["borde"]
    parp = (ruido1(y * P["k_nucleo"] - T * P["v_nucleo"] + sem) - 0.5) * 2 * P["parpadeo"]
    dnu = dn + P["extra"] + y * 0.04 + parp
    for e in range(int(P["espinas"])):
        ciclo = T * P["vel_esp"] + e / max(P["espinas"], 1) + az(e + 90 + sem) * 0.3
        vuelta = math.floor(ciclo); q = ciclo - vuelta
        s_ = e * 6.7 + vuelta * 2.1 + sem + 90
        lado_e = 1.0 if az(s_) > 0.5 else -1.0
        cy = 0.12 + q * 0.65
        cx = float(espina(np.array(cy), T, sem)) + lado_e * (float(radio(np.array(cy), lado_e, T, sem)) - P["borde"])
        Le = P["esp_largo"] * (0.7 + 0.6 * az(s_ + 1)) * min(1.0, q / 0.2) * min(1.0, (1 - q) / 0.2)
        a = P["esp_ancho"]
        dx, dy = -lado_e * math.cos(P["esp_incl"]), math.sin(P["esp_incl"])
        R = (Le * Le * 0.25 + a * a) / (2 * a)
        nx, ny = -dy * (R - a), dx * (R - a)
        dA = np.sqrt((x - (cx + nx)) ** 2 + (y - (cy + ny)) ** 2) - R
        dB = np.sqrt((x - (cx - nx)) ** 2 + (y - (cy - ny)) ** 2) - R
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


def hoja(salida, n=12, W=260):
    H = int(W / P["aspecto"])
    filas = []
    for paso, paletas in ((1 / 12.0, ("fuego", "cian")), (0.3, ("fuego", "sangre"))):
        for paleta in paletas:
            filas.append(np.concatenate([llama(W, H, 10 + i * paso, paleta) for i in range(n)], axis=1))
    Image.fromarray(np.concatenate(filas, axis=0)).save(salida)
    print(salida)


if __name__ == "__main__":
    hoja(salida)
