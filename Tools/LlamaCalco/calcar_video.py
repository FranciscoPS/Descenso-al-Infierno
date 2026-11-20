"""Calca el ciclo de la llama de @ducvu_fx de una grabacion de pantalla del video (YouTube Short en Chrome, 2560 x 1380).

1. Mascara por cuadro: la llama es naranja/amarilla y brillante; el suelo es rojo oscuro y el fondo casi negro.
2. Dibujos unicos: el video repite cuadros (la animacion va a ~12 dibujos por segundo dentro de un video a 30), asi
   que se descartan los cuadros iguales al anterior; tambien el tramo inicial parado (el video en pausa).
3. Ciclo: el periodo P (en dibujos) con mas parecido medio entre dibujos separados P, y el arranque con mejor cierre.
4. Por dibujo del ciclo: contorno mayor (OpenCV), simplificado conservando los picos y remuestreado en dos arcos
   (base -> costado -> apice -> costado) de N/2 puntos; el apice se sigue de un dibujo al siguiente (el maximo local
   de altura mas cercano al anterior), para que los puntos no salten de lengua. Los trozos sueltos (contornos menores)
   se guardan como circulos (centro y radio), hasta dos por dibujo.

Uso: python -I calcar_video.py <video.mp4> <carpeta de salida> [N=48]
Escribe poses_llama.txt (cabecera "# N=.. fps=.. dibujos=.." y una linea por dibujo: "x y ... | bx by br ..."),
calco_video.png (los dibujos del ciclo con el poligono encima) y ciclo.png (los dibujos tal cual, en fila).
"""
import sys, os, math
import numpy as np
import cv2
from PIL import Image, ImageDraw

video, salida = sys.argv[1], sys.argv[2]
N = int(sys.argv[3]) if len(sys.argv) > 3 else 48
os.makedirs(salida, exist_ok=True)

# Recorte del reproductor en la grabacion: la llama, sin el titulo ni el @ del pie.
X0, X1, Y0, Y1 = 1046, 1692, 380, 1250
UMBRAL_IGUAL = 0.002       # fraccion de pixeles de mascara distintos por debajo de la cual el cuadro es repetido
PERIODOS = range(5, 21)    # dibujos por ciclo que se prueban


def mascara(bgr):
    im = bgr[Y0:Y1, X0:X1].astype(np.int32)
    B, G, R = im[..., 0], im[..., 1], im[..., 2]
    m = ((R > 150) & (G > 70) & (R + G > 300)).astype(np.uint8)
    return cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))


def remuestrear(arco, n):
    seg = np.linalg.norm(np.diff(arco, axis=0), axis=1)
    L = np.r_[0, np.cumsum(seg)]
    out = []
    for t in np.linspace(0, L[-1], n, endpoint=False):
        k = min(int(np.searchsorted(L, t, side="right") - 1), len(seg) - 1)
        f = (t - L[k]) / max(seg[k], 1e-9)
        out.append(arco[k] * (1 - f) + arco[k + 1] * f)
    return np.array(out)


def trazar(m, apice_prev):
    cnts, _ = cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    cnts = sorted(cnts, key=cv2.contourArea, reverse=True)
    pts = cv2.approxPolyDP(cnts[0], 2.0, True)[:, 0, :].astype(np.float64)
    a2 = 0.5 * np.sum(pts[:, 0] * np.roll(pts[:, 1], -1) - np.roll(pts[:, 0], -1) * pts[:, 1])
    if a2 < 0:
        pts = pts[::-1]                     # horaria en imagen = antihoraria con y hacia arriba
    ymax = pts[:, 1].max(); alto = ymax - pts[:, 1].min()
    bajos = pts[pts[:, 1] > ymax - 0.06 * alto]
    xc = bajos[:, 0].mean()
    base_i = int(np.argmin((pts[:, 0] - xc) ** 2 + (pts[:, 1] - ymax) ** 2))
    pts = np.roll(pts, -base_i, axis=0)
    ys = pts[:, 1]
    cand = [i for i in range(1, len(pts) - 1) if ys[i] <= ys[i - 1] and ys[i] <= ys[i + 1] and ys[i] < ymax - 0.45 * alto]
    if not cand:
        cand = [int(np.argmin(ys))]
    if apice_prev is None:
        apice = min(cand, key=lambda i: ys[i])
    else:
        apice = min(cand, key=lambda i: (pts[i, 0] - apice_prev[0]) ** 2 + (pts[i, 1] - apice_prev[1]) ** 2 + 0.15 * (ys[i] - ys.min()) ** 2)
    re = np.vstack([remuestrear(pts[:apice + 1], N // 2), remuestrear(np.vstack([pts[apice:], pts[:1]]), N - N // 2)])
    sueltos = []
    for c in cnts[1:3]:
        a = cv2.contourArea(c)
        if a < 150:
            continue
        mm = cv2.moments(c)
        sueltos.append((mm["m10"] / mm["m00"], mm["m01"] / mm["m00"], math.sqrt(a / math.pi)))
    return re, pts[apice].copy(), sueltos, (xc, ymax, alto)


# 1 y 2: mascaras de los dibujos unicos
cap = cv2.VideoCapture(video)
fps = cap.get(cv2.CAP_PROP_FPS)
unicos, prev, arranco = [], None, False
cuadro, cuadro_ini = -1, None
while True:
    ok, fr = cap.read()
    if not ok:
        break
    cuadro += 1
    m = mascara(fr)
    if prev is not None:
        cambio = np.logical_xor(m > 0, prev > 0).mean()
        if cambio > UMBRAL_IGUAL:
            if not arranco:
                cuadro_ini = cuadro
            arranco = True
            unicos.append(m)
        elif not arranco:
            pass
    else:
        unicos.append(m)
    prev = m
if not arranco:
    sys.exit("el video no se mueve")
unicos = unicos[1:]          # el primero es el cuadro parado
print(f"{len(unicos)} dibujos unicos; video a {fps:.2f} fps")
chicos = [cv2.resize(m, (162, 218), interpolation=cv2.INTER_AREA) > 0 for m in unicos]


def iou(a, b):
    return np.logical_and(a, b).sum() / max(np.logical_or(a, b).sum(), 1)


# 3: periodo y arranque
mejor_p, mejor_s = None, 0.0
for p in PERIODOS:
    s = np.mean([iou(chicos[i], chicos[i + p]) for i in range(len(chicos) - p)])
    print(f"  periodo {p:2d}: parecido medio {s:.3f}")
    if s > mejor_s:
        mejor_p, mejor_s = p, s
P = mejor_p
cierres = [iou(chicos[s], chicos[s + P]) for s in range(len(chicos) - P)]
s0 = int(np.argmax(cierres))
print(f"ciclo de {P} dibujos (parecido medio {mejor_s:.3f}); arranca en el dibujo {s0} (cierre {cierres[s0]:.3f})")
ciclo = unicos[s0:s0 + P]

# 4: trazar el ciclo (dos vueltas de seguimiento del apice, para que el cierre tambien corresponda)
apice_prev = None
for vuelta in range(2):
    polys, sueltos_todos, bases = [], [], []
    for m in ciclo:
        re, ap, su, base = trazar(m, apice_prev)
        apice_prev = ap
        polys.append(re); sueltos_todos.append(su); bases.append(base)
alto_ref = max(b[2] for b in bases)
dibujos_por_segundo = len(unicos) / ((cuadro - cuadro_ini + 1) / fps)   # dibujos unicos entre el arranque y el final
print("alto de referencia px", int(alto_ref), "; dibujos por segundo ~", round(dibujos_por_segundo, 1))

lineas = [f"# N={N} fps={dibujos_por_segundo:.3f} dibujos={P} alto_px={alto_ref:.1f}"]
hoja, fila = [], []
for k, (re, su, base, m) in enumerate(zip(polys, sueltos_todos, bases, ciclo)):
    xc, ymax, _ = base
    norm = np.c_[(re[:, 0] - xc) / alto_ref, (ymax - re[:, 1]) / alto_ref]
    partes = [f"{x:.4f} {y:.4f}" for x, y in norm]
    su_n = [f"{(sx - xc) / alto_ref:.4f} {(ymax - sy) / alto_ref:.4f} {sr / alto_ref:.4f}" for sx, sy, sr in su]
    lineas.append(" ".join(partes) + " | " + " ".join(su_n))
    vis = Image.fromarray((m * 255).astype(np.uint8)).convert("RGB")
    dr = ImageDraw.Draw(vis)
    dr.polygon([(float(x), float(y)) for x, y in re], outline=(255, 0, 0), width=2)
    px, py = re[N // 2]
    dr.ellipse((px - 7, py - 7, px + 7, py + 7), fill=(0, 255, 0))
    dr.ellipse((re[0, 0] - 7, re[0, 1] - 7, re[0, 0] + 7, re[0, 1] + 7), fill=(0, 128, 255))
    for sx, sy, sr in su:
        dr.ellipse((sx - sr, sy - sr, sx + sr, sy + sr), outline=(0, 160, 255), width=3)
    hoja.append(vis.resize((243, 327)))
    fila.append(Image.fromarray((m * 255).astype(np.uint8)).resize((162, 218)))
open(os.path.join(salida, "poses_llama.txt"), "w").write("\n".join(lineas) + "\n")
s = Image.new("RGB", (len(hoja) * 247, 327))
for j, v in enumerate(hoja):
    s.paste(v, (j * 247, 0))
s.save(os.path.join(salida, "calco_video.png"))
f = Image.new("L", (len(fila) * 166, 218))
for j, v in enumerate(fila):
    f.paste(v, (j * 166, 0))
f.save(os.path.join(salida, "ciclo.png"))
print("poses_llama.txt, calco_video.png y ciclo.png escritos")
