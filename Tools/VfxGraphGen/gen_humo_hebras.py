"""Textura de hebras del humo rojo (T_HumoHebras.png): una ilustración vectorial a mano alzada, dibujada en el espacio
de las hebras, que imita lo medido en la grabación del juego (Screen Recording 7.10.48, cuadro 140 "desenrollado"
a lo largo de las hebras con la malla de sabana_mesh.py).

Eje X = a lo largo de la hebra (se repite: la textura avanza con el flujo). Eje Y = a lo ancho de la tela.
Unity pone la fila de arriba del PNG en v = 1 (borde interior) y la de abajo en v = 0 (borde exterior).
Canales (datos, el color lo pone el material):
- R: tono de la faceta codificado como (nivel + fracción) / 4: nivel 0 = fondo de la tela, 1, 2, 3 = faceta más clara; la
  fracción (al azar por faceta, y un ruido suave alargado en el fondo) decide qué facetas suben o bajan de nivel donde
  el mapa de luz (T_HumoLuz) aclara u oscurece la tela.
- G: líneas claras (0..1: hay líneas tenues y brillantes).
- B: unas pocas hebras más gruesas y brillantes (el destello salmón).

Lo que se midió en el juego y reproduce:
- Las hebras ondulan juntas: el ángulo de las hebras respecto del flujo varía ~10° (p90 ~16°), con ondas de
  120-900 px y 2-10 px de amplitud. Las vecinas se mueven juntas (manojos) y las lejanas por separado, así que se
  juntan y se separan sin cruzarse.
- Líneas de ~2 px a mano alzada: tiemblan cada 12-30 px, tienen quiebres en "Z" de 2-6 px, se bifurcan y se afinan
  en las puntas. En promedio ~5 cruzan la tela de borde a borde, agrupadas.
- Facetas planas largas (120-700 px) y angostas (6-40 px), con bordes dentados y puntas afiladas; tonos 45/23/20/11 %.
  Las claras se juntan en franjas a lo largo (pliegues: dan el volumen) y muchas llevan una línea en el borde iluminado.
- Cerca de los bordes, algunas líneas en zigzag apretado (la tela arrugada en el canto).

Estilos (ESTILOS): "sabana" es la cara delantera de la tela; "panel" es la tira trasera del borde derecho de la columna
(T_HumoPanel.png): una franja angosta con muchas líneas finas, largas y casi rectas, y pocas facetas (medido en el juego:
~7 % de píxeles de línea y ~23 % de facetas, contra ~2 % y ~48 % en la cara delantera). "tubo" es el dibujo de la
sábana para el prototipo de tubos torcidos (T_HumoTubo.png): se repite también a lo ancho, porque da la vuelta al tubo.

Uso: python gen_humo_hebras.py salida.png [semilla] [vista_en_color.png] [estilo]
"""
import sys
import numpy as np
from PIL import Image, ImageDraw

SS = 2                      # sobremuestreo para bordes suaves
ESTILOS = {
    # Cara delantera de la sábana: W x H texeles; TX, TY = texeles por píxel de pantalla a lo largo y a lo ancho
    # (58 unidades de mundo = 1854 px a 1920 x 1080; la tela mide ~400 px de ancho).
    "sabana": dict(W=4096, H=1024, TX=4096 / 1854.0, TY=1024 / 400.0,
                   COBERTURA=(0.42, 0.23, 0.075),       # fracción con tono >= 1, >= 2 y = 3 (medido: 52 % de fondo)
                   LINEAS_POR_COLUMNA=2.3,               # líneas sueltas por sección (con las de borde y las ramas cruzan ~5)
                   # ondulación compartida: (largo de onda a lo largo, ancho de coherencia a lo ancho, amplitud), en px
                   ONDAS=((900, 170, 11.0), (420, 100, 6.5), (220, 60, 3.2), (120, 40, 1.4)),
                   FACETA_LARGO=(200, 900), FACETA_ANCHO=(5, 32), LINEA_LARGO=(250, 1300), LINEA_ANCHO=(1.2, 2.2),
                   LINEA_INTENSIDAD=(0.15, 0.95), LINEA_Z_CADA=450.0, BIFURCA=0.2, ZIGZAG=2, DESTELLOS=3, MANOJO=(1, 5),
                   NIVELES_LINEA=(0.35, 0.6, 0.9)),          # medido por zonas: en el brazo y la punta las líneas son claras
    # Tira trasera (panel del borde derecho de la columna): misma escala a lo largo que la sábana, ~145 px de ancho.
    "panel": dict(W=4096, H=512, TX=4096 / 1854.0, TY=512 / 145.0,
                  COBERTURA=(0.22, 0.07, 0.0),
                  LINEAS_POR_COLUMNA=3.6,
                  ONDAS=((600, 110, 3.0), (300, 60, 1.6), (150, 30, 0.7)),
                  FACETA_LARGO=(150, 600), FACETA_ANCHO=(4, 18), LINEA_LARGO=(500, 1600), LINEA_ANCHO=(1.0, 1.6),
                  LINEA_INTENSIDAD=(0.45, 1.0), LINEA_Z_CADA=900.0, BIFURCA=0.1, ZIGZAG=0, DESTELLOS=1, MANOJO=(1, 3),
                  NIVELES_LINEA=(0.35, 0.6, 0.85)),
    # Tubos del prototipo de tubos torcidos (tubos_mesh.py): la textura da la vuelta al tubo, así que se repite también a
    # lo ancho (V). De cada tubo se ve solo la mitad de la vuelta (~160-200 px de pantalla en la columna y el brazo): con la
    # vuelta completa en ~256 px de dibujo, facetas y manchas de luz se ven 1,3-1,6 veces más grandes que en la sábana
    # (Francisco: "más grande y masivo", no pelo fino). Líneas algo más finas en el dibujo para que en pantalla queden de ~2 px.
    "tubo": dict(W=4096, H=1024, TX=4096 / 1854.0, TY=1024 / 256.0, PERIODICO_V=True,
                 COBERTURA=(0.42, 0.23, 0.075), LINEAS_POR_COLUMNA=2.0,
                 ONDAS=((900, 170, 11.0), (420, 100, 6.5), (220, 60, 3.2), (120, 40, 1.4)),
                 FACETA_LARGO=(260, 1100), FACETA_ANCHO=(9, 42), LINEA_LARGO=(300, 1400), LINEA_ANCHO=(1.0, 1.8),
                 LINEA_INTENSIDAD=(0.3, 1.0), LINEA_Z_CADA=450.0, BIFURCA=0.25, ZIGZAG=0, DESTELLOS=3, MANOJO=(1, 4),
                 NIVELES_LINEA=(0.45, 0.7, 1.0)),   # líneas más claras que en la sábana: en la trenza se leen nítidas
}
# Valores del estilo activo (generate() los fija; los usan Campo, quiebres, poligono y Lienzo).
W = H = 0
TX = TY = 1.0
ONDAS = ()
PERIODICO_V = False          # el estilo "tubo" se repite también a lo ancho


def usar_estilo(nombre):
    global W, H, TX, TY, ONDAS, PERIODICO_V
    e = ESTILOS[nombre]
    W, H, TX, TY, ONDAS = e["W"], e["H"], e["TX"], e["TY"], e["ONDAS"]
    PERIODICO_V = e.get("PERIODICO_V", False)
    return e


class Campo:
    """Suma de ondas aleatorias, exactamente periódica a lo largo (cada onda da un número entero de vueltas en W) y,
    si el estilo lo pide, también a lo ancho (un número entero de vueltas en H)."""
    def __init__(self, rng, octavas, modos=20):
        ks, qs, ps, amps = [], [], [], []
        for lx, ly, amp in octavas:
            k = np.maximum(1, np.round(W / (lx * TX) * rng.uniform(0.7, 1.4, modos)))
            q = rng.choice([-1, 1], modos) * rng.uniform(0.6, 1.4, modos) / (ly * TY)
            if PERIODICO_V:
                q = np.round(q * H) / H
            ks.append(k); qs.append(q); ps.append(rng.uniform(0, 2 * np.pi, modos))
            amps.append(np.full(modos, amp * TY * np.sqrt(2.0 / modos)))
        self.k, self.q, self.p, self.a = (np.concatenate(v) for v in (ks, qs, ps, amps))

    def __call__(self, x, y):
        x = np.asarray(x, np.float64)[..., None]; y = np.asarray(y, np.float64)[..., None]
        return np.sum(self.a * np.cos(2 * np.pi * self.k * x / W + 2 * np.pi * self.q * y + self.p), axis=-1)


def quiebres(rng, x, paso_px, sigma_px, z_cada_px=0.0, z_px=(2.0, 6.0)):
    """Temblor de mano alzada: desvío lineal a trozos entre nudos cada paso_px, más saltos en "Z" ocasionales (en texeles)."""
    x0, x1 = x[0], x[-1]
    n = max(2, int((x1 - x0) / (paso_px * TX)) + 2)
    nudos = np.linspace(x0, x1, n) + np.r_[0, rng.uniform(-0.3, 0.3, n - 2) * (x1 - x0) / n, 0]
    off = np.interp(x, np.sort(nudos), rng.normal(0, sigma_px * TY, n))
    if z_cada_px > 0:
        for _ in range(rng.poisson((x1 - x0) / (z_cada_px * TX))):
            xz = rng.uniform(x0, x1); paso = rng.uniform(*z_px) * TY * rng.choice([-1, 1]); ancho = rng.uniform(2, 6) * TX
            off += paso * np.clip((x - xz) / ancho + 0.5, 0, 1)
    return off


def poligono(xc, yc, mitad_px):
    """Trazo de ancho variable alrededor de la línea central (xc, yc) en texeles; mitad_px = medio ancho en px de pantalla."""
    sx, sy = xc / TX, yc / TY                                    # a píxeles de pantalla para que el ancho sea real
    dx, dy = np.gradient(sx), np.gradient(sy)
    n = np.hypot(dx, dy) + 1e-9
    nx, ny = -dy / n, dx / n
    izq = np.stack([(sx + nx * mitad_px) * TX, (sy + ny * mitad_px) * TY], 1)
    der = np.stack([(sx - nx * mitad_px) * TX, (sy - ny * mitad_px) * TY], 1)
    return np.vstack([izq, der[::-1]])


def perfil_punta(u, a, b, potencia=0.8):
    """0 en las puntas, 1 en el cuerpo: sube en la fracción a del largo y baja en la fracción b."""
    return np.clip(np.minimum(u / max(a, 1e-3), (1 - u) / max(b, 1e-3)), 0, 1) ** potencia


class Lienzo:
    """Capa en escala de grises sobremuestreada que se repite a lo largo (cada polígono se dibuja también desplazado W) y,
    en el estilo "tubo", también a lo ancho (desplazado H)."""
    def __init__(self, fondo=None):
        self.img = Image.new("L", (W * SS, H * SS), 0) if fondo is None else fondo
        self.draw = ImageDraw.Draw(self.img)

    def poligono(self, pts, valor):
        pts = np.asarray(pts) * SS
        for dy in ((-H * SS, 0, H * SS) if PERIODICO_V else (0,)):
            ys = pts[:, 1] + dy
            if ys.max() < 0 or ys.min() > H * SS:
                continue
            for dx in (-W * SS, 0, W * SS):
                xs = pts[:, 0] + dx
                if xs.max() < 0 or xs.min() > W * SS:
                    continue
                self.draw.polygon([(float(a), float(b)) for a, b in zip(xs, ys)], fill=int(round(valor * 255)))

    def cobertura(self, umbral):
        return float((np.asarray(self.img) >= umbral * 255 - 1).mean())

    def final(self):
        return np.asarray(self.img.reduce(SS), np.float32) / 255.0


def generate(seed=7, estilo="sabana"):
    E = usar_estilo(estilo)
    rng = np.random.default_rng(seed)
    campo = Campo(rng, ONDAS)                                   # ondulación compartida por todas las hebras
    pliegue = Campo(rng, ((1400, 260, 1.0), (700, 160, 0.6)), modos=12)   # franjas de luz a lo largo (volumen)

    def hebra(y0, x):
        """Altura (texeles) de la hebra que pasa por la fila y0, a lo largo de x."""
        return y0 + campo(x, y0)

    def luz(x, y):
        return float(np.clip(0.5 + 0.5 * pliegue(x, y) / (1.2 * TY), 0, 1))

    # fondo del canal R: nivel 0 con una fracción en vetas finas a lo largo del flujo; donde el mapa de luz aclara, una parte
    # de esas vetas sube de tono (como más facetas claras), repartida parejo para que la luz grande la decida el mapa
    frac = Campo(rng, ((180, 14, 1.0), (90, 8, 0.5)), modos=14)
    xs = np.arange(0, W, 4, dtype=np.float64); ys = np.arange(0, H, 4, dtype=np.float64)
    arg = 2 * np.pi * (frac.k[:, None] * xs[None, :] / W)
    fondo = np.zeros((len(ys), len(xs)))
    for k in range(len(frac.k)):                                  # cos(a + b) separado en productos exteriores
        by = 2 * np.pi * frac.q[k] * ys + frac.p[k]
        fondo += frac.a[k] * (np.outer(np.cos(by), np.cos(arg[k])) - np.outer(np.sin(by), np.sin(arg[k])))
    fondo = 0.5 + 0.5 * fondo / (2.2 * fondo.std())
    fondo = (np.clip(fondo, 0.08, 0.92) / 4 * 255).astype(np.uint8)
    if PERIODICO_V:
        # ampliar con dos celdas de margen tomadas del lado opuesto: sin costura al dar la vuelta al tubo
        celda = 4 * SS
        fondo = Image.fromarray(np.pad(fondo, 2, mode="wrap")).resize(((fondo.shape[1] + 4) * celda, (fondo.shape[0] + 4) * celda), Image.BICUBIC)
        fondo = fondo.crop((2 * celda, 2 * celda, 2 * celda + W * SS, 2 * celda + H * SS))
    else:
        fondo = Image.fromarray(fondo).resize((W * SS, H * SS), Image.BICUBIC)
    tono = Lienzo(fondo)
    lineas = [Lienzo() for _ in range(3)]                       # líneas tenues, medias y brillantes
    brillo = Lienzo()

    def linea(xa, largo_px, y0, ancho_px, intensidad, z_cada=E["LINEA_Z_CADA"], temblor=0.35, bifurca=E["BIFURCA"], punta=(0.15, 0.3)):
        x = np.arange(xa, xa + largo_px * TX, 3 * TX)
        if len(x) < 4:
            return
        y = hebra(y0, x) + quiebres(rng, x, rng.uniform(20, 45), temblor, z_cada)
        u = (x - x[0]) / (x[-1] - x[0])
        mitad = 0.5 * ancho_px * perfil_punta(u, rng.uniform(*punta), rng.uniform(*punta), 0.6) + 0.15
        # la intensidad cambia por tramos a lo largo de la línea (en el juego se apagan y se encienden)
        tramos = np.clip(intensidad + rng.normal(0, 0.18, 4), 0, 1)
        corte = np.sort(rng.uniform(0, 1, 3))
        nivel = np.select([u < corte[0], u < corte[1], u < corte[2]], tramos[:3], tramos[3])
        capa = np.clip(np.round(nivel * 3 - 0.5), 0, 2).astype(int)
        for c in range(3):
            idx = np.where(capa == c)[0]
            if len(idx) < 2:
                continue
            for gidx in np.split(idx, np.where(np.diff(idx) > 1)[0] + 1):
                if len(gidx) < 2:
                    continue
                gidx = np.r_[max(gidx[0] - 1, 0), gidx, min(gidx[-1] + 1, len(x) - 1)]
                lineas[c].poligono(poligono(x[gidx], y[gidx], mitad[gidx]), 1.0)
        if rng.random() < bifurca:                               # rama que se separa y se afina
            i0 = int(rng.integers(len(x) // 5, max(len(x) // 5 + 1, 3 * len(x) // 4)))
            xr = np.arange(x[i0], x[i0] + rng.uniform(80, 280) * TX, 3 * TX)
            if len(xr) > 4:
                ur = (xr - xr[0]) / (xr[-1] - xr[0])
                sep = rng.choice([-1, 1]) * rng.uniform(8, 26) * TY * (ur ** 1.4)
                yr = hebra(y0, xr) + sep + quiebres(rng, xr, rng.uniform(12, 30), temblor, z_cada) + (y[i0] - hebra(y0, x[i0:i0 + 1])[0])
                mr = 0.5 * ancho_px * 0.85 * perfil_punta(ur, 0.05, rng.uniform(0.3, 0.6), 0.6) + 0.15
                lineas[int(capa[i0])].poligono(poligono(xr, yr, mr), 1.0)

    def faceta(xa, largo_px, yc, ancho_px, linea_borde=0.0):
        """Faceta larga con puntas afiladas y bordes dentados. Devuelve (polígono, línea de borde o None)."""
        x = np.arange(xa, xa + largo_px * TX, 3 * TX)
        if len(x) < 4:
            return None, None
        u = (x - x[0]) / (x[-1] - x[0])
        a, b = rng.uniform(0.08, 0.4), rng.uniform(0.25, 0.65)
        if rng.random() < 0.5:
            a, b = b, a
        forma = perfil_punta(u, a, b, rng.uniform(0.45, 0.75))           # puntas curvas (convexas), no rectas
        hmax = 0.5 * ancho_px * TY
        centro = hebra(yc, x)
        # cada borde sigue la hebra de su propio carril (así la faceta se ensancha y se afina con el flujo) y tiene dientes;
        # todo se escala con la forma para que los dos bordes se junten en las puntas
        arriba = centro + forma * (campo(x, yc - hmax) - campo(x, yc) - hmax + quiebres(rng, x, rng.uniform(15, 35), 0.5, 320.0, (1.5, 4.0)))
        abajo = centro + forma * (campo(x, yc + hmax) - campo(x, yc) + hmax + quiebres(rng, x, rng.uniform(15, 35), 0.5, 320.0, (1.5, 4.0)))
        abajo = np.maximum(abajo, arriba)
        pol = np.vstack([np.stack([x, arriba], 1), np.stack([x[::-1], abajo[::-1]], 1)])
        borde_pol = None
        if rng.random() < linea_borde:                           # línea clara en el borde iluminado de la faceta
            borde = arriba if rng.random() < 0.5 else abajo
            i0 = int(rng.uniform(0, 0.4) * len(x)); i1 = int(rng.uniform(0.6, 1.0) * len(x))
            if i1 - i0 > 4:
                xs, ys = x[i0:i1], borde[i0:i1]
                us = (xs - xs[0]) / (xs[-1] - xs[0])
                borde_pol = poligono(xs, ys, 0.5 * rng.uniform(1.4, 2.2) * perfil_punta(us, 0.15, 0.25, 0.6) + 0.15)
        return pol, borde_pol

    # --- facetas hasta llegar a la cobertura medida. Se eligen de la más clara a la más oscura midiendo la unión en otra
    # capa (la cobertura de "tono >= k" es la unión de las facetas de tono >= k) y se dibujan de la más oscura a la más clara.
    # Las claras se juntan en los pliegues iluminados.
    union = Lienzo()
    facetas = []

    def centros():
        """Centros repartidos parejo (rejilla con desvío al azar, en orden al azar): la luz a gran escala la pone T_HumoLuz,
        así que la textura no debe amontonar facetas por su cuenta."""
        while True:
            gx, gy = int(W / (160 * TX)), int(H / (26 * TY))
            celdas = [(i, j) for i in range(gx) for j in range(gy)]
            for k in rng.permutation(len(celdas)):
                i, j = celdas[k]
                yield (i + rng.random()) * W / gx, ((j + rng.random()) * 1.1 / gy - 0.05) * H
    proximo = centros()
    for nivel, objetivo in ((1.0, E["COBERTURA"][2]), (2 / 3, E["COBERTURA"][1]), (1 / 3, E["COBERTURA"][0])):
        intentos = 0
        while union.cobertura(1.0) < objetivo and intentos < 8000:
            for _ in range(4):
                intentos += 1
                xa, yc = next(proximo)
                if rng.random() > 0.85 + 0.15 * luz(xa, yc) ** (1.0 + 2.0 * nivel):    # la luz grande la pone T_HumoLuz
                    continue
                largo = float(np.exp(rng.uniform(*np.log(E["FACETA_LARGO"]))))
                ancho = float(np.exp(rng.uniform(*np.log(E["FACETA_ANCHO"]))))
                pol, borde = faceta(xa, largo, yc, ancho, linea_borde=0.08 + 0.25 * nivel)
                if pol is not None:
                    union.poligono(pol, 1.0)
                    facetas.append((nivel, pol, borde))
    for nivel, pol, borde in sorted(facetas, key=lambda f: f[0]):
        tono.poligono(pol, (round(nivel * 3) + rng.uniform(0.12, 0.88)) / 4)
        if borde is not None:
            lineas[1 if nivel < 0.9 else 2].poligono(borde, 1.0)

    # --- líneas en manojos: cada manojo tiene 1-4 líneas casi paralelas
    largo_total = E["LINEAS_POR_COLUMNA"] * W / TX               # px de línea para que ~5 crucen cada sección
    hecho = 0.0
    carriles = rng.permutation(np.linspace(0.01, 0.99, 40))           # manojos repartidos parejo a lo ancho
    while hecho < largo_total:
        y_manojo, xa = (carriles[int(hecho / largo_total * 40) % 40] + rng.uniform(-0.012, 0.012)) * H, rng.uniform(0, W)
        for j in range(int(rng.integers(*E["MANOJO"]))):
            largo = float(np.exp(rng.uniform(*np.log(E["LINEA_LARGO"]))))
            y0 = y_manojo + j * rng.uniform(5, 14) * TY * rng.choice([-1, 1])
            linea(xa + rng.uniform(-150, 150) * TX, largo, y0, rng.uniform(*E["LINEA_ANCHO"]), rng.uniform(*E["LINEA_INTENSIDAD"]))
            hecho += largo
    # --- líneas arrugadas cerca de los bordes (zigzag apretado)
    for _ in range(E["ZIGZAG"]):
        y0 = (rng.uniform(0.02, 0.12) if rng.random() < 0.5 else rng.uniform(0.88, 0.98)) * H
        xa, largo = rng.uniform(0, W), rng.uniform(120, 300)
        x = np.arange(xa, xa + largo * TX, 1.5 * TX)
        n = int(largo / 9) + 2                                   # vértices del zigzag cada 6-12 px, alturas al azar
        xk = xa + np.cumsum(np.r_[0, rng.uniform(6, 12, n - 1)]) * TX
        yk = rng.choice([-1, 1]) * np.where(np.arange(n) % 2 == 0, 1, -1) * rng.uniform(0.6, 1.8, n) * TY
        y = hebra(y0, x) + np.interp(x, xk, yk) + quiebres(rng, x, 25, 0.6)
        u = (x - x[0]) / (x[-1] - x[0])
        lineas[1].poligono(poligono(x, y, 0.5 * 1.2 * perfil_punta(u, 0.15, 0.25, 0.6) + 0.15), 1.0)
    # --- destello salmón: pocas hebras largas y más gruesas
    for _ in range(E["DESTELLOS"]):
        y0, xa, largo = rng.uniform(0.15, 0.85) * H, rng.uniform(0, W), rng.uniform(600, 1300)
        x = np.arange(xa, xa + largo * TX, 3 * TX)
        y = hebra(y0, x) + quiebres(rng, x, rng.uniform(15, 30), 0.9, 300.0)
        u = (x - x[0]) / (x[-1] - x[0])
        brillo.poligono(poligono(x, y, 0.5 * rng.uniform(2.0, 3.2) * perfil_punta(u, 0.2, 0.4, 0.7) + 0.15), 1.0)

    g = np.maximum.reduce([capa.final() * v for capa, v in zip(lineas, E["NIVELES_LINEA"])])     # en el juego casi todas son tenues
    rgb = np.stack([tono.final(), g, brillo.final()], axis=-1)
    return (np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8)


def palette_preview(img):
    """Vista con los colores medidos (para revisar sin Unity), sin mapa de luz."""
    base = np.array([183, 3, 77], np.float32); light = np.array([209, 38, 84], np.float32)
    line = np.array([243, 82, 117], np.float32); glow = np.array([245, 95, 112], np.float32)
    d = img.astype(np.float32) / 255.0
    nivel = np.floor(np.clip(d[..., :1] * 4, 0, 3.999)) / 3
    col = base + (light - base) * nivel
    col = col + (line - col) * d[..., 1:2]
    col = col + (glow - col) * d[..., 2:3]
    return col.astype(np.uint8)


if __name__ == "__main__":
    out = sys.argv[1]
    seed = int(sys.argv[2]) if len(sys.argv) > 2 else 7
    img = generate(seed, sys.argv[4] if len(sys.argv) > 4 else "sabana")
    Image.fromarray(img).save(out)
    if len(sys.argv) > 3:
        Image.fromarray(palette_preview(img)).save(sys.argv[3])
    t = np.floor(img[..., 0].astype(np.float32) / 255 * 4).clip(0, 3)
    print(out, "tonos (%):", [round(100 * float(np.mean(t == v)), 1) for v in range(4)],
          "líneas (%):", round(100 * float((img[..., 1] > 100).mean()), 2), "brillo (%):", round(100 * float((img[..., 2] > 128).mean()), 2))
