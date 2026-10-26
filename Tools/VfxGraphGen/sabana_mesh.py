"""Malla de la sábana de humo rojo calcada de la grabación del juego (Screen Recording 7.10.48, cuadro 140).

La sábana es un "loft" entre dos bordes medidos sobre el cuadro de referencia. Las líneas de flujo trazadas sobre el
campo de orientación de las hebras muestran que todas nacen en un punto pellizcado abajo a la izquierda de la columna
(como un pañuelo sujeto de una punta) y se abren en abanico hacia el brazo:
- borde exterior: del pellizco sube por el lado izquierdo de la columna y corre por el borde superior del brazo;
- borde interior: del pellizco baja en U por el fondo de la columna, sube por su lado derecho, dobla en la esquina
  interior, corre por el borde inferior del brazo y al final sube por el perfil "<" de la punta.
Los dos bordes se juntan en la punta (arriba a la derecha): la tela es una hoja larga que nace en el pellizco, se abre en
abanico y vuelve a cerrarse en la punta. Las líneas v = constante de la malla son las hebras: cruzan la columna en
diagonal, se doblan a la derecha y al final se curvan hacia arriba, como en el juego.

Canales de la malla (los lee SG_SabanaHumo):
- uv0 = (s, v): s = distancia a lo largo de la hebra en unidades de mundo / LARGO_TEXTURA; v = 0 borde exterior, 1 interior.
- uv1 = (t, ancho, v de la sábana): t = 0 en la fuente y 1 en la punta; ancho local de la tela en unidades de mundo; la v de
  la sábana en ese punto (igual a uv0.y salvo en la tira trasera, que la usa para ondular pegada a la sábana).
- uv2 = dirección transversal (x, y) en espacio del objeto, para ondular la tela de lado.
- uv3 = (distancia a la punta en mundo, distancia a la fuente en mundo).

Las estelas (cintas finas color salmón que cruzan delante de la columna) usan la misma malla con dos bordes paralelos
a una línea central medida, afilados en las puntas.

Tira trasera (Panel_Trasero): la tela se tuerce en el borde derecho de la columna. Ahí el juego muestra otra cara de la
tela, una franja de hebras casi verticales que convergen en la esquina interior, separada de la cara delantera por un
pliegue (medido: ~70-110 px de ancho a media altura, 0 en la esquina; en la cinemática esa cara fluye hacia arriba a menos
de la mitad de la velocidad de la delantera y su ancho va y viene con un periodo de ~9 s). La tira trasera es la franja
v ∈ [1 - ancho(t), 1] de la sábana, con el ancho cerrándose hasta 0 en la esquina: así su borde derecho es exactamente la
silueta de la sábana y sus hebras convergen arriba. La sábana recorta esa franja en el shader (pliegue animado) y la deja ver.

Uso: python sabana_mesh.py [carpeta de salida] [preview.png referencia.png]
"""
import json, math, os, sys
import numpy as np

# Cámara de la estación (Cam_1_HumoRojo): z=-12, FOV vertical 36°, 16:9. La malla se dibuja en el plano Z_SABANA.
FOV_Y, CAM_Z, ASPECT = 36.0, -12.0, 16.0 / 9.0
Z_SABANA = 40.0
# Cuadro de referencia: 1834 x 1010 con una franja negra de 8 px arriba; área de juego 1834 x 1002.
REF_W, REF_TOP, REF_H = 1834.0, 8.0, 1002.0
LARGO_TEXTURA = 58.0          # unidades de mundo que abarca un ciclo de la textura de hebras a lo largo
MARGEN_PX = 4.0               # la malla se ensancha esto hacia afuera: el contorno ondulado del shader la come en promedio
N_T, N_V = 180, 28            # subdivisiones a lo largo y a lo ancho
# Tira trasera: tramo de la sábana (t) donde está, ancho máximo (fracción de v) y largo de una vuelta de su textura (mundo).
PANEL_T = (0.175, 0.455)
PANEL_ANCHO = 0.33            # > _PliegueAncho del material de la sábana, para que el pliegue nunca muestre un hueco
PANEL_CIERRE = (0.41, 0.455)  # entre estos t el ancho baja a 0 (la franja converge en la esquina interior)
PANEL_LARGO_TEXTURA = LARGO_TEXTURA   # la misma escala que la sábana: sus ruidos de borde (por vuelta) quedan iguales

# Bordes medidos (píxeles del cuadro de referencia), desde la fuente hasta la punta.
EXTERIOR = [(365, 712), (355, 670), (352, 620), (360, 570), (376, 520), (390, 475), (402, 425), (410, 380), (416, 330),
            (426, 285), (444, 245), (466, 200), (498, 155), (530, 115), (575, 80), (640, 52), (700, 40), (800, 33), (950, 27),
            (1100, 22), (1300, 17), (1500, 12), (1690, 6)]
INTERIOR = [(365, 712), (372, 750), (385, 790), (410, 815), (450, 832), (510, 843), (575, 848), (630, 838), (690, 815),
            (735, 785), (762, 750), (775, 705), (778, 650), (785, 600), (789, 550), (794, 500), (793, 450), (797, 412),
            (806, 393), (830, 381), (870, 372), (950, 367), (1050, 364), (1150, 361), (1250, 357), (1310, 350)]
# Perfil de la punta, de abajo hacia arriba: la "cortina" con la que termina el brazo. El borde interior sube por aquí
# hasta el vértice (1690, 6); las hebras de cerca del borde se curvan hacia arriba siguiéndola.
PUNTA = [(1360, 325), (1392, 296), (1410, 250), (1425, 200), (1447, 160), (1468, 125), (1520, 100), (1567, 82),
         (1608, 56), (1648, 30), (1690, 6)]


# Estelas: (nombre, línea central en píxeles de la referencia, ancho máximo en px, profundidad z, afilado al inicio, al final).
ESTELAS = [
    ("Estela_Larga", [(150, 840), (195, 818), (265, 790), (332, 769), (420, 740), (520, 708), (610, 684), (686, 663), (748, 628),
                      (805, 583), (853, 528), (899, 474), (950, 420), (978, 396), (1004, 364)], 13.0, Z_SABANA - 0.5, 0.15, 0.25),
    ("Estela_Esquina", [(-30, 205), (5, 182), (60, 147), (110, 115), (155, 87), (183, 52), (203, 12), (215, -20)], 13.0, Z_SABANA - 0.5, 0.2, 0.45),
    # lenguas claras que asoman bajo la cortina final del brazo
    ("Lengua_1", [(1330, 334), (1400, 322), (1470, 309), (1530, 296), (1560, 289)], 15.0, Z_SABANA - 0.4, 0.15, 0.7),
    ("Lengua_2", [(1370, 262), (1420, 257), (1465, 253), (1495, 250)], 8.0, Z_SABANA - 0.4, 0.15, 0.7),
]


def half_height(z):
    return math.tan(math.radians(FOV_Y / 2.0)) * (z - CAM_Z)


def ref_to_world(p, z=Z_SABANA):
    """Píxel de la referencia -> (x, y) local de la estación en el plano z (cámara en x=0, y=0)."""
    x, y = p
    sx = 0.5 + (x - REF_W / 2.0) / (REF_H * ASPECT)     # encaje por altura, recorte centrado a 16:9
    sy = (y - REF_TOP) / REF_H
    hh = half_height(z)
    hw = hh * ASPECT
    return np.array([(sx - 0.5) * 2.0 * hw, (0.5 - sy) * 2.0 * hh])


def world_to_ref(q, z=Z_SABANA):
    hh = half_height(z)
    hw = hh * ASPECT
    sx = q[..., 0] / (2.0 * hw) + 0.5
    sy = 0.5 - q[..., 1] / (2.0 * hh)
    return np.stack([(sx - 0.5) * REF_H * ASPECT + REF_W / 2.0, sy * REF_H + REF_TOP], axis=-1)


def catmull(points, samples):
    """Curva Catmull-Rom centrípeta por los puntos, remuestreada a 'samples' puntos equiespaciados en longitud."""
    P = np.array(points, dtype=float)
    P = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    dense = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        def tj(ti, a, b): return ti + max(np.linalg.norm(b - a), 1e-6) ** 0.5
        t0 = 0.0; t1 = tj(t0, p0, p1); t2 = tj(t1, p1, p2); t3 = tj(t2, p2, p3)
        for t in np.linspace(t1, t2, 24, endpoint=False):
            a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1
            a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2
            a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3
            b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2
            b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3
            dense.append((t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2)
    dense.append(P[-2])
    dense = np.array(dense)
    seg = np.linalg.norm(np.diff(dense, axis=0), axis=1)
    cum = np.concatenate([[0], np.cumsum(seg)])
    target = np.linspace(0, cum[-1], samples)
    return np.stack([np.interp(target, cum, dense[:, 0]), np.interp(target, cum, dense[:, 1])], axis=1)


def build():
    """Sábana: loft entre el borde exterior y el interior, que se juntan en el pellizco y en la punta."""
    L = catmull([ref_to_world(p) for p in EXTERIOR], N_T + 1)
    R = catmull([ref_to_world(p) for p in INTERIOR + PUNTA], N_T + 1)
    m = MARGEN_PX * 2.0 * half_height(Z_SABANA) / REF_H
    L, R = L + outward(L, R) * m, R + outward(R, L) * m
    L[0] = R[0] = 0.5 * (L[0] + R[0])                               # el pellizco sigue siendo un punto
    L[-1] = R[-1] = 0.5 * (L[-1] + R[-1])                           # y la punta también
    v = np.linspace(0, 1, N_V + 1)[None, :]
    P = (1 - v)[..., None] * L[:, None, :] + v[..., None] * R[:, None, :]
    return pack("Sabana_Humo", Z_SABANA, P), P


def outward(A, B):
    """Normal de la curva A que apunta lejos de la curva B (hacia afuera de la tela)."""
    d = np.gradient(A, axis=0)
    n = np.stack([-d[:, 1], d[:, 0]], 1)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
    sign = np.sign(np.sum(n * (A - B), axis=1, keepdims=True))
    sign[sign == 0] = 1
    return n * sign


def build_estela(name, center_px, width_px, z, taper_in, taper_out, n_t=120, n_v=4):
    """Cinta fina: dos bordes paralelos a la línea central, con las puntas afiladas."""
    C = catmull([ref_to_world(p, z) for p in center_px], n_t + 1)
    d = np.gradient(C, axis=0)
    nrm = np.stack([-d[:, 1], d[:, 0]], 1)
    nrm /= np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-6)
    t = np.linspace(0, 1, n_t + 1)
    prof = np.minimum(np.clip(t / taper_in, 0, 1), np.clip((1 - t) / taper_out, 0, 1)) ** 0.6
    half = 0.5 * width_px * (2.0 * half_height(z) / REF_H) * prof
    v = np.linspace(0, 1, n_v + 1)[None, :]
    P = C[:, None, :] + nrm[:, None, :] * (half[:, None, None] * (1 - 2 * v)[..., None])
    return pack(name, z, P), P


def smoothstep(a, b, x):
    k = np.clip((x - a) / (b - a), 0, 1)
    return k * k * (3 - 2 * k)


def build_panel():
    """Tira trasera: la franja v ∈ [1 - ancho(t), 1] de la sábana entre PANEL_T, con el ancho cerrándose en la esquina.
    Su t (uv1.x) es el t de la sábana, así su borde derecho ondula exactamente igual que la silueta de la sábana."""
    _, P = build()
    n_rows = P.shape[0]
    tt = np.linspace(0, 1, n_rows)
    rows = np.where((tt >= PANEL_T[0]) & (tt <= PANEL_T[1]))[0]
    n_u = 12
    u = np.linspace(0, 1, n_u + 1)
    vv = np.linspace(0, 1, P.shape[1])
    # datos de la sábana en cada vértice, para que la tira comparta su borde derecho y se mueva pegada a ella
    hoja = grids(P)
    Q = np.zeros((len(rows), n_u + 1, 2))
    V = np.zeros((len(rows), n_u + 1))
    extra = {k: np.zeros((len(rows), n_u + 1) + hoja[k].shape[2:]) for k in ("s", "dist_punta", "dist_fuente", "across")}
    for k, i in enumerate(rows):
        w = PANEL_ANCHO * (1 - smoothstep(PANEL_CIERRE[0], PANEL_CIERRE[1], tt[i]))
        w = max(w, 0.004)                                   # un hilo en la esquina, para que la malla no se degenere
        v_rows = 1 - w * (1 - u)
        V[k] = v_rows
        Q[k, :, 0] = np.interp(v_rows, vv, P[i, :, 0])
        Q[k, :, 1] = np.interp(v_rows, vv, P[i, :, 1])
        for key in ("s", "dist_punta", "dist_fuente"):
            extra[key][k] = np.interp(v_rows, vv, hoja[key][i])
        for c in range(2):
            extra["across"][k, :, c] = np.interp(v_rows, vv, hoja["across"][i, :, c])
    extra["across"] /= np.maximum(np.linalg.norm(extra["across"], axis=2, keepdims=True), 1e-6)
    return pack("Panel_Trasero", Z_SABANA, Q, largo=PANEL_LARGO_TEXTURA, t_sabana=tt[rows], v_sabana=V, hoja=extra), Q


def grids(P):
    """Por vértice de la grilla P[t, v]: s (largo recorrido, mundo), distancias a la punta y a la fuente, dirección transversal."""
    seg = np.linalg.norm(np.diff(P, axis=0), axis=2)
    s_world = np.vstack([np.zeros((1, P.shape[1])), np.cumsum(seg, axis=0)])
    across = np.gradient(P, axis=1)
    across = across / np.maximum(np.linalg.norm(across, axis=2, keepdims=True), 1e-6)
    return dict(s=s_world, dist_punta=s_world[-1:, :] - s_world, dist_fuente=s_world, across=across)


def pack(name, z, P, largo=LARGO_TEXTURA, t_sabana=None, v_sabana=None, hoja=None):
    """Malla con los cuatro juegos de UV que lee SG_SabanaHumo, a partir de la grilla P[t, v].
    largo: unidades de mundo por vuelta de textura; t_sabana: t de la sábana para cada fila (si la malla es parte de ella);
    v_sabana y hoja: v, s, distancias y dirección transversal de la sábana en cada vértice (la tira trasera los copia)."""
    n_t, n_v = P.shape[0] - 1, P.shape[1] - 1
    t = np.linspace(0, 1, n_t + 1)[:, None] if t_sabana is None else np.asarray(t_sabana, float)[:, None]
    v = np.linspace(0, 1, n_v + 1)[None, :]
    v_hoja = np.broadcast_to(v, (n_t + 1, n_v + 1)) if v_sabana is None else v_sabana

    # s: distancia acumulada a lo largo de cada hebra (mundo); ancho local; dirección transversal.
    g = grids(P) if hoja is None else hoja
    s_world, d_punta, d_fuente, across = g["s"], g["dist_punta"], g["dist_fuente"], g["across"]
    width = np.linalg.norm(P[:, -1, :] - P[:, 0, :], axis=1)[:, None] * np.ones((1, n_v + 1))

    verts, uv0, uv1, uv2, uv3 = [], [], [], [], []
    for i in range(n_t + 1):
        for j in range(n_v + 1):
            verts.append([float(P[i, j, 0]), float(P[i, j, 1]), 0.0])
            uv0.append([float(s_world[i, j] / largo), float(v[0, j])])
            uv1.append([float(t[i, 0]), float(width[i, j]), float(v_hoja[i, j])])
            uv2.append([float(across[i, j, 0]), float(across[i, j, 1])])
            uv3.append([float(d_punta[i, j]), float(d_fuente[i, j])])
    tris = []
    W = n_v + 1
    for i in range(n_t):
        for j in range(n_v):
            a, b, c, d = i * W + j, i * W + j + 1, (i + 1) * W + j, (i + 1) * W + j + 1
            tris += [a, c, b, b, c, d]
    flat = lambda rows: [round(x, 5) for r in rows for x in r]      # listas planas: JsonUtility de Unity no lee listas anidadas
    return dict(name=name, z=z, vertices=flat(verts), uv0=flat(uv0), uv1=flat(uv1), uv2=flat(uv2), uv3=flat(uv3), triangles=tris)


def build_all():
    """Todas las mallas del humo rojo: la sábana, la tira trasera y las estelas."""
    out = [build(), build_panel()]
    out += [build_estela(*e) for e in ESTELAS]
    return out


def preview(meshes, ref_path, out_path):
    import cv2
    img = cv2.imread(ref_path)
    for data, P in meshes:
        R = world_to_ref(P, data["z"])
        nv = P.shape[1] - 1
        for j in range(0, nv + 1, 2 if nv > 4 else 1):
            pts = R[:, j, :].astype(np.int32)
            cv2.polylines(img, [pts], False, (0, 255, 255) if j in (0, nv) else (255, 255, 255), 2 if j in (0, nv) else 1)
        for i in range(0, P.shape[0], 12):
            cv2.polylines(img, [R[i, :, :].astype(np.int32)], False, (0, 200, 0), 1)
    cv2.imwrite(out_path, img)


def write_all(folder):
    meshes = build_all()
    os.makedirs(folder, exist_ok=True)
    for data, P in meshes:
        path = os.path.join(folder, data["name"] + ".json")
        with open(path, "w") as fh:
            json.dump(data, fh)
        print(f"{path}: {len(data['vertices']) // 3} vértices, {len(data['triangles']) // 3} triángulos")
    return meshes


if __name__ == "__main__":
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "out")
    meshes = write_all(folder)
    if len(sys.argv) > 3:
        preview(meshes, sys.argv[3], sys.argv[2])
