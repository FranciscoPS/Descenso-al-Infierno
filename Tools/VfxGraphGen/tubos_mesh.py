"""Prototipo "tubos torcidos" (estación VFX_1c_HumoTubos): una malla 3D de tubos de humo trenzados, fijos, con transparencia.

Idea de Francisco: como el tronco de un árbol, la columna son varios tubos torcidos que no giran; el humo (el dibujo de
la sábana) corre a lo largo de cada tubo y la transparencia deja ver los de atrás. Es la técnica de los tornados hechos con
mallas: la malla viene torcida y solo avanza la textura (80.lv "Creating a Tornado in Unity"; realtimevfx "tapered cylinder
with twisted geo/UVs for spiraling pan").

Cómo se arma:
- Eje: una curva suave (EJE, puesta a mano por el medio de la silueta aprobada de sabana_mesh.py) que sube por el centro de la
  columna desde debajo de la ciudad, dobla y corre por el centro del brazo hasta la punta. El medio ancho del tronco en cada
  punto es el radio del círculo más grande que cabe ahí en la silueta, y en la curva no pasa de una fracción de su radio
  (si no, el lado de adentro de los tubos se dobla sobre sí mismo). Así la trenza llena la silueta del juego sin salirse.
- Tubos: cada uno gira alrededor del eje (centro = eje + ORBITA * medio ancho * (cos phi en el plano, sin phi en
  profundidad)) con radio RADIO * medio ancho; phi avanza con GIRO (vueltas cada 1000 px de eje): se tuercen sobre todo en la
  columna. Sección circular perpendicular al tubo, con marco que se transporta sin girar a lo largo de él: la textura queda
  pegada al tubo y sus hebras siguen la torsión.
- Profundidad real: los tubos de adelante están más cerca de la cámara. Para que la silueta en pantalla sea la diseñada, x e y
  se escalan con la distancia a la cámara (la proyección de la malla coincide con el diseño ortográfico) y las normales son
  las del diseño: el shader recorta el contorno donde la normal deja de mirar a la cámara (-z del objeto).
- Transparencia: los triángulos se ordenan de atrás hacia adelante (la cámara es fija) y el shader dibuja solo las caras de
  adelante; los tubos de atrás se ven a través de los de adelante según la opacidad del material.

- Volumen (tercera pasada, Francisco: "se ve fino en lugar de grande y masivo"): la luz no sale solo de la normal de cada
  tubo sino de la del tronco (la dirección desde el eje: todo el haz se ilumina como un solo volumen grande, como las
  normales de una esfera en los árboles estilizados), los tubos de adelante oscurecen a los de atrás junto a su silueta
  (sombra de contacto) y el dibujo se reparte como en un medio tubo achatado (el de la trenza): no se aprieta en los
  costados de cada tubo, que es lo que lo hacía ver como pelo.

Canales (SG_TuboHumo): uv0 = (s a lo largo del tubo / LARGO_TEXTURA, vuelta alrededor 0..1, multiplicador de flujo, número de
tubo); uv1 = (t a lo largo del eje, radio del tubo en mundo, vuelta del medio tubo achatado); uv2 = (normal del eje en el
plano, para ondular; posición en el cuadro de referencia, para leer el mapa de luz de pantalla T_HumoLuzPantalla);
uv3 = (distancia a la punta, distancia al comienzo) en mundo; color de vértice = (normal del tronco x 0,5 + 0,5, sombra de
los tubos de adelante): el target Built-in de Shader Graph no lee uv4.
Normales = las del tubo diseñado.

Uso: python tubos_mesh.py [carpeta de salida] [preview.jpg referencia.png]
"""
import json, math, os, sys
import numpy as np
import sabana_mesh as sm

TUBOS = 4
TUBOS_ORBITA = 0.55          # distancia de cada tubo al eje (fracción del medio ancho de la columna)
TUBOS_RADIO = 0.5            # radio de cada tubo (fracción del medio ancho); ORBITA + RADIO >= 1 llena la silueta
TUBOS_RADIOS = (1.0, 0.86, 1.1, 0.93)   # variación de radio entre tubos (para que no se vean idénticos)
TUBOS_PROFUNDIDAD = 1.0      # 1 = giran en círculo alrededor del eje; menos = trenza aplanada
TUBOS_FASE = 0.05            # vueltas, en el comienzo del eje
# vueltas cada 1000 px de eje (pantalla de referencia), según t a lo largo del eje: gira en la columna, se calma en el brazo
TUBOS_GIRO = ((0.0, 1.2), (0.4, 1.2), (0.55, 0.5), (1.0, 0.3))
TUBOS_FLUJO = (1.0, 0.85, 0.7, 0.9)   # velocidad del dibujo de cada tubo (x la del material)
# Medio tubo achatado (como la redondez de la trenza en ramas_mesh.py): 1 = tubo redondo (el dibujo se aprieta en los
# costados), menos = el dibujo se reparte parejo a lo ancho de la cara visible del tubo.
TUBOS_REDONDEZ = 0.45
# Sombra de contacto: ancho de la franja oscura que deja un tubo de adelante sobre los de atrás (fracción de su radio).
SOMBRA_ANCHO = 0.45
N_LARGO, N_VUELTA = 260, 32

# Eje (píxeles del cuadro de referencia): sube desde debajo de la ciudad, dobla y corre por el brazo hasta la punta.
EJE = [(578, 980), (575, 820), (572, 680), (578, 580), (592, 480), (615, 390), (655, 310), (715, 250), (800, 212),
       (910, 192), (1050, 185), (1200, 180), (1310, 170), (1390, 140), (1450, 95), (1510, 62), (1600, 34), (1690, 6)]
PX = 2.0 * sm.half_height(sm.Z_SABANA) / sm.REF_H        # unidades de mundo por píxel de referencia en el plano de la sábana
FONDO_Y = 700.0              # debajo de esta altura (px de referencia) el ancho sale de los costados de la columna, no de la U
CURVA_MAX = 0.8              # el medio ancho del tronco no pasa de esta fracción del radio de la curva del eje


def silueta():
    """Polígono de la silueta aprobada (píxeles de referencia), con los bordes suavizados como en la malla de la sábana."""
    L = sm.catmull(sm.EXTERIOR, 400)
    R = sm.catmull(sm.INTERIOR + sm.PUNTA, 600)
    return np.vstack([L, R[::-1]])


def punto_dentro(p, poly):
    """Regla par-impar."""
    x, y = p
    A, B = poly, np.roll(poly, -1, axis=0)
    cruza = ((A[:, 1] > y) != (B[:, 1] > y)) & (x < (B[:, 0] - A[:, 0]) * (y - A[:, 1]) / np.where(B[:, 1] != A[:, 1], B[:, 1] - A[:, 1], 1e-9) + A[:, 0])
    return bool(np.sum(cruza) % 2)


def cortes(P, n, poly):
    """Distancias desde cada punto P a lo largo de +n y de -n hasta el borde del polígono (nan si no lo corta)."""
    A, B = poly, np.roll(poly, -1, axis=0)
    E = B - A
    hp = np.full(len(P), np.nan); hm = np.full(len(P), np.nan)
    for i, (p, d) in enumerate(zip(P, n)):
        # p + l d = a + m e  ->  [d, -e] [l, m]^T = a - p
        det = d[0] * (-E[:, 1]) - d[1] * (-E[:, 0])
        ok = np.abs(det) > 1e-9
        ap = A - p
        l = (ap[:, 0] * (-E[:, 1]) - ap[:, 1] * (-E[:, 0])) / np.where(ok, det, 1)
        m = (d[0] * ap[:, 1] - d[1] * ap[:, 0]) / np.where(ok, det, 1)
        hit = ok & (m >= 0) & (m <= 1)
        pos, neg = l[hit & (l > 0)], -l[hit & (l < 0)]
        if len(pos): hp[i] = pos.min()
        if len(neg): hm[i] = neg.min()
    return hp, hm


def distancia_borde(P, A, B):
    """Distancia de cada punto P a los segmentos A-B del borde (radio del círculo inscrito centrado en P)."""
    E = B - A
    out = np.empty(len(P))
    for i, p in enumerate(P):
        m = np.clip(np.sum((p - A) * E, axis=1) / np.maximum(np.sum(E * E, axis=1), 1e-9), 0, 1)
        out[i] = np.min(np.linalg.norm(A + E * m[:, None] - p, axis=1))
    return out


def suavizar(x, k):
    pad = np.pad(x, ((k, k),) + ((0, 0),) * (x.ndim - 1), mode="edge")
    ker = np.ones(2 * k + 1) / (2 * k + 1)
    if x.ndim == 1:
        return np.convolve(pad, ker, mode="valid")
    return np.stack([np.convolve(pad[:, c], ker, mode="valid") for c in range(x.shape[1])], 1)


def eje():
    """Eje corregido al centro de la silueta y medio ancho de la columna en cada punto (píxeles de referencia)."""
    poly = silueta()
    S = sm.catmull(EJE, N_LARGO)
    d = np.gradient(S, axis=0); d /= np.linalg.norm(d, axis=1, keepdims=True)
    n = np.stack([-d[:, 1], d[:, 0]], 1)
    # el fondo en U queda detrás de la ciudad: los tubos salen de abajo con el ancho de la columna, así que la U no cuenta
    A, B = poly, np.roll(poly, -1, axis=0)
    lado = (A[:, 1] < FONDO_Y) & (B[:, 1] < FONDO_Y)
    w = distancia_borde(S, A[lado], B[lado])
    dentro = np.array([punto_dentro(p, poly) for p in S])
    ok = dentro & (S[:, 1] < FONDO_Y)
    w = np.interp(np.arange(len(w)), np.where(ok)[0], w[ok])        # más abajo: el ancho del último punto que cuenta
    # en la curva, el lado de adentro de los tubos se doblaría sobre sí mismo si el tronco es más ancho que el radio de la curva
    dd = np.gradient(S, axis=0); d2 = np.gradient(dd, axis=0)
    curv = np.abs(dd[:, 0] * d2[:, 1] - dd[:, 1] * d2[:, 0]) / np.maximum(np.linalg.norm(dd, axis=1) ** 3, 1e-9)
    w = np.minimum(w, CURVA_MAX / np.maximum(suavizar(curv, 6), 1e-9))
    w = suavizar(w, 6)
    w[-1] = 0.0
    return S, w


def build():
    S_px, hw_px = eje()
    # a mundo (x a la derecha, y arriba, z hacia el fondo); la cámara mira +z desde z = CAM_Z
    S = np.array([sm.ref_to_world(p) for p in S_px])
    hw = hw_px * PX
    seg = np.linalg.norm(np.diff(S_px, axis=0), axis=1)
    largo_px = np.r_[0, np.cumsum(seg)]
    t = largo_px / largo_px[-1]
    tk = np.array([g[0] for g in TUBOS_GIRO]); rk = np.array([g[1] for g in TUBOS_GIRO])
    vueltas = np.r_[0, np.cumsum(0.5 * (np.interp(t[1:], tk, rk) + np.interp(t[:-1], tk, rk)) * seg / 1000.0)]
    d = np.gradient(S, axis=0); d /= np.linalg.norm(d, axis=1, keepdims=True)
    n_plano = np.stack([-d[:, 1], d[:, 0]], 1)                        # normal del eje en el plano de la pantalla
    hacia_cam = np.array([0.0, 0.0, -1.0])
    S3 = np.c_[S, np.zeros(len(S))]; d3 = np.c_[d, np.zeros(len(d))]  # eje en 3D (profundidad 0)
    # 1) centro, radio y marco de cada tubo (la sombra de contacto de un tubo necesita los demás)
    tubos = []
    for k in range(TUBOS):
        phi = 2 * np.pi * (TUBOS_FASE + k / TUBOS + vueltas)
        a = TUBOS_ORBITA * hw
        C = np.zeros((len(S), 3))
        C[:, :2] = S + n_plano * (a * np.cos(phi))[:, None]
        C[:, 2] = -(a * TUBOS_PROFUNDIDAD * np.sin(phi))                # sin(phi) > 0: adelante (más cerca de la cámara)
        r = TUBOS_RADIO * TUBOS_RADIOS[k % len(TUBOS_RADIOS)] * hw
        # marco que se transporta sin girar a lo largo del tubo (reflexión doble)
        T = np.gradient(C, axis=0); T /= np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-9)
        N = np.zeros_like(T); B = np.zeros_like(T)
        n0 = np.cross(T[0], hacia_cam); n0 /= np.linalg.norm(n0)
        N[0] = n0; B[0] = np.cross(T[0], N[0])
        for i in range(len(C) - 1):
            v1 = C[i + 1] - C[i]; c1 = v1 @ v1
            rL = N[i] - (2 / c1) * (v1 @ N[i]) * v1; tL = T[i] - (2 / c1) * (v1 @ T[i]) * v1
            v2 = T[i + 1] - tL; c2 = v2 @ v2
            N[i + 1] = rL - (2 / c2) * (v2 @ rL) * v2 if c2 > 1e-12 else rL
            B[i + 1] = np.cross(T[i + 1], N[i + 1])
        s_tubo = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]
        tubos.append((C, r, T, N, B, s_tubo))
    # 2) vértices, anillo por anillo
    verts, norms, uv0, uv1, uv2, uv3, colores, tris = [], [], [], [], [], [], [], []
    ang = np.linspace(0, 2 * np.pi, N_VUELTA + 1)
    medio = math.sin(TUBOS_REDONDEZ * math.pi / 2)
    for k, (C, r, T, N, B, s_tubo) in enumerate(tubos):
        base = len(verts)
        # ángulo (en el marco del tubo) de la dirección que mira a la cámara dentro del plano de la sección
        f = hacia_cam - (T @ hacia_cam)[:, None] * T
        f /= np.maximum(np.linalg.norm(f, axis=1, keepdims=True), 1e-9)
        th_cam = np.arctan2(np.sum(f * B, 1), np.sum(f * N, 1))
        for i in range(len(C)):
            nr = np.cos(ang)[:, None] * N[i] + np.sin(ang)[:, None] * B[i]      # (N_VUELTA + 1, 3)
            p = C[i] + r[i] * nr
            # proyección conservada: x, y se escalan con la distancia a la cámara
            kz = (sm.Z_SABANA + p[:, 2] - sm.CAM_Z) / (sm.Z_SABANA - sm.CAM_Z)
            verts.extend(np.c_[p[:, :2] * kz[:, None], p[:, 2]].tolist())
            norms.extend(nr.tolist())
            vuelta = np.arange(N_VUELTA + 1) / N_VUELTA + 0.37 * k
            # medio tubo achatado: en la cara visible (|ángulo a la cámara| < 90°) el dibujo cae donde caería en un medio
            # tubo de esta redondez (como las ramas de la trenza); atrás queda igual, así que la vuelta no tiene costura
            tv = (ang - th_cam[i] + np.pi) % (2 * np.pi) - np.pi
            w = np.where(np.abs(tv) < np.pi / 2, np.arcsin(np.clip(np.sin(tv) * medio, -1, 1)) / TUBOS_REDONDEZ, tv)
            v_plano = vuelta + (w - tv) / (2 * np.pi)
            # normal del tronco: desde el eje, sin la componente a lo largo de él (todo el haz como un solo volumen)
            dv = p - S3[i]
            dv -= (dv @ d3[i])[:, None] * d3[i]
            largo = np.linalg.norm(dv, axis=1, keepdims=True)
            n_tronco = np.where(largo > 1e-6, dv / np.maximum(largo, 1e-9), nr)
            # sombra de contacto: cerca de la silueta de un tubo que está más adelante (en pantalla), el de atrás se oscurece
            sombra = np.zeros(len(p))
            for m, (Cm, rm, Tm, _, _, _) in enumerate(tubos):
                if m == k or rm[i] <= 1e-6:
                    continue
                u = Tm[i, :2] / max(np.linalg.norm(Tm[i, :2]), 1e-6)
                q = p[:, :2] - Cm[i, :2]
                gap = np.abs(q[:, 0] * u[1] - q[:, 1] * u[0]) - rm[i]          # distancia en pantalla a su silueta
                adelante = np.clip((p[:, 2] - Cm[i, 2]) / (0.5 * rm[i]), 0, 1)
                sombra = np.maximum(sombra, np.clip(1 - gap / (SOMBRA_ANCHO * rm[i]), 0, 1) ** 2 * adelante)
            pr = sm.world_to_ref(p[:, :2])                                      # dónde cae en el cuadro de referencia (diseño)
            for j in range(N_VUELTA + 1):
                uv0.append([s_tubo[i] / sm.LARGO_TEXTURA, vuelta[j], TUBOS_FLUJO[k % len(TUBOS_FLUJO)], float(k)])
                uv1.append([t[i], r[i], v_plano[j]])
                uv2.append([n_plano[i, 0], n_plano[i, 1], pr[j, 0] / sm.REF_W, 1.0 - pr[j, 1] / (sm.REF_TOP + sm.REF_H)])
                uv3.append([s_tubo[-1] - s_tubo[i], s_tubo[i]])
                colores.append([0.5 + 0.5 * n_tronco[j, 0], 0.5 + 0.5 * n_tronco[j, 1], 0.5 + 0.5 * n_tronco[j, 2], sombra[j]])
        W = N_VUELTA + 1
        # orden de los vértices de cada cuadro tal que la cara de afuera quede de frente (horario visto desde afuera)
        for i in range(len(C) - 1):
            for j in range(N_VUELTA):
                a0, b0 = base + i * W + j, base + i * W + j + 1
                c0, d0 = base + (i + 1) * W + j, base + (i + 1) * W + j + 1
                tris.append([a0, c0, b0]); tris.append([b0, c0, d0])
    V = np.array(verts); Nn = np.array(norms); tris = np.array(tris)
    # orientación: el producto cruz de cada triángulo debe apuntar como la normal de afuera
    e = np.cross(V[tris[:, 1]] - V[tris[:, 0]], V[tris[:, 2]] - V[tris[:, 0]])
    if np.median(np.sum(e * Nn[tris[:, 0]], axis=1)) < 0:
        tris = tris[:, [0, 2, 1]]
    # de atrás hacia adelante (z del centro del triángulo, la cámara mira +z)
    zc = V[tris].mean(axis=1)[:, 2]
    tris = tris[np.argsort(-zc, kind="stable")]
    flat = lambda rows: [round(float(x), 5) for r_ in rows for x in r_]
    data = dict(name="Tubos_Humo", z=sm.Z_SABANA, vertices=flat(verts), normals=flat(norms), uv0=flat(uv0), uv1=flat(uv1),
                uv2=flat(uv2), uv3=flat(uv3), colors=flat(colores), triangles=[int(x) for x in tris.ravel()])
    return data, S_px, hw_px


def preview(data, S_px, hw_px, ref_path, out_path):
    """Caras de adelante de los tubos sobre el cuadro de referencia (un color por tubo, de atrás hacia adelante) y el eje."""
    import cv2
    img = cv2.imread(ref_path); over = img.copy()
    V = np.array(data["vertices"]).reshape(-1, 3); Nn = np.array(data["normals"]).reshape(-1, 3)
    tris = np.array(data["triangles"]).reshape(-1, 3)
    k_tubo = (np.array(data["uv0"]).reshape(-1, 4)[:, 3]).astype(int)
    # a píxeles: proyección perspectiva de la cámara de la estación
    kz = (sm.Z_SABANA - sm.CAM_Z) / (sm.Z_SABANA + V[:, 2] - sm.CAM_Z)
    R = sm.world_to_ref(V[:, :2] * kz[:, None])
    colores = [(70, 70, 235), (70, 210, 70), (235, 150, 50)]
    for tri in tris:
        if Nn[tri, 2].mean() > 0: continue                              # cara de atrás
        k = k_tubo[tri[0]]
        f = 0.55 + 0.45 * max(0.0, -Nn[tri, 2].mean())
        cv2.fillPoly(over, [R[tri].astype(np.int32)], tuple(int(c * f) for c in colores[k % 3]))
    cv2.polylines(over, [S_px.astype(np.int32)], False, (255, 255, 255), 2)
    cv2.imwrite(out_path, cv2.addWeighted(img, 0.3, over, 0.7, 0))


def write(folder):
    data, S_px, hw_px = build()
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, data["name"] + ".json")
    with open(path, "w") as fh:
        json.dump(data, fh)
    print(f"{path}: {len(data['vertices']) // 3} vértices, {len(data['triangles']) // 3} triángulos")
    return data, S_px, hw_px


if __name__ == "__main__":
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "out")
    data, S_px, hw_px = write(folder)
    if len(sys.argv) > 3:
        preview(data, S_px, hw_px, sys.argv[3], sys.argv[2])
