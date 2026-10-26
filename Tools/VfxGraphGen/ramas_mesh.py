"""Prototipos "ramas torcidas" y "trenza de dos hojas": el humo como ramas trenzadas, fijas, por las que el dibujo sube.

Idea (Francisco, comparándolo con un tronco de árbol): la forma no gira; son tubos torcidos fijos y el humo corre a lo
largo de ellos. Así se hacen los tornados y columnas de humo con mallas: la malla ya viene torcida y solo la textura
avanza; la rotación es una ilusión del flujo sobre la forma torcida (80.lv "Creating a Tornado in Unity": "the rotation
is achieved with simple UV magic... the meshes are natively twisted"; realtimevfx "tapered cylinder with twisted
geo/UVs for spiraling pan", capas de afuera más lentas que las de adentro).
Medido en la cinemática (cámara fija): el dibujo recorre ~300 px en 12 s mientras la silueta queda igual (IoU ~0,91
estable) y la dirección de las hebras cambia ~6°: la forma está quieta y respira; el humo la recorre.

Cómo se arma, sobre la sábana aprobada (sabana_mesh.py) para conservar su silueta, pellizco y punta:
- La sábana es un loft P(t, v) entre sus dos bordes. Cada rama k ocupa una franja de v que gira alrededor del centro:
  centro c_k(t) = 0.5 - 0.5 A cos(phi_k), medio ancho h, y está delante (sin(phi_k) > 0) o detrás.
  phi_k(t) = 2 pi (fase + k / K) + 2 pi * (vueltas acumuladas hasta t): la torsión se concentra en la columna.
- Cada rama es medio tubo achatado visto de frente: sus columnas van a ángulos theta parejos y caen en
  v = c + h sin(redondez theta) / sin(redondez 90°), así las hebras se aprietan un poco hacia los costados de la rama
  (como en un cilindro) y la luz (mapa por theta) la redondea.
  Donde la rama se sale de la sábana se recorta en su borde: la silueta del conjunto es exactamente la de la sábana.
- Las ramas son planas (z de la sábana) y el orden de dibujo hace la profundidad: los triángulos se ordenan de atrás
  hacia adelante con la profundidad virtual sin(phi) + abombado * cos(theta) (la cámara es fija).
- Las hebras siguen a cada rama (corren a lo largo de theta = constante): donde una rama pasa detrás de otra, sus hebras
  terminan contra el borde de la de adelante, como las raíces de un tronco. Cada rama fluye a su velocidad.

Variantes (VARIANTES): "Ramas_Humo" = tres ramas, como un tronco; "Trenza_Humo" = dos hojas anchas que se cruzan
(la de atrás asoma por el costado que la de adelante deja libre, y media vuelta más arriba pasa adelante).

Canales (SG_SabanaHumo): uv0 = (s de la sábana, v de la rama de 0 a 1 entre sus bordes visibles, desvío de v de la
textura respecto de ese v, multiplicador de flujo); uv1 = (t, ancho de la sábana, v de la sábana); uv2 = dirección
transversal de la sábana; uv3 = (distancia a la punta, distancia a la fuente). s, ondulación y contorno son los de la
sábana en ese punto: donde dos ramas comparten silueta su borde es idéntico.

Uso: python ramas_mesh.py [carpeta de salida] [carpeta de previews referencia.png]
"""
import json, math, os, sys
import numpy as np
import sabana_mesh as sm

VARIANTES = {
    # Tronco de tres ramas: cada una ocupa ~80 % del ancho; con 3 ramas, medio ancho >= 0.5 - amplitud / 4 cubre todo.
    "Ramas_Humo": dict(
        ramas=3,
        amplitud=0.5,          # cuánto se aleja el centro de cada rama del centro de la tela (fracción del ancho)
        medio_ancho=0.4,       # medio ancho de cada rama (fracción del ancho)
        abombado=0.35,         # decide quién tapa a quién donde dos ramas a igual fondo se cruzan
        fase=0.10,             # fase de la trenza en t = 0 (vueltas)
        # vueltas por unidad de t (t = 0 fuente, 1 punta): gira sobre todo en la columna y se calma en el brazo
        giro=((0.0, 0.3), (0.08, 1.3), (0.42, 1.3), (0.58, 0.35), (1.0, 0.15)),
        flujo=(1.0, 0.85, 0.7),   # velocidad del dibujo de cada rama (x la del material)
        redondez=0.55,         # 1 = medio cilindro (hebras muy apretadas en los costados), 0 = cinta plana
    ),
    # Dos hojas anchas trenzadas: la delantera cruza la columna de izquierda a derecha mientras sube; la trasera asoma
    # por la derecha (como la tira trasera del juego) y se cierra en la esquina interior, donde la delantera queda centrada.
    "Trenza_Humo": dict(
        ramas=2,
        amplitud=0.55,
        medio_ancho=0.5,
        abombado=0.35,
        fase=-0.16,
        giro=((0.0, 0.6), (0.1, 0.95), (0.45, 0.95), (0.55, 0.1), (1.0, 0.0)),
        flujo=(1.0, 0.6),
        redondez=0.45,
    ),
}
N_THETA = 16                 # columnas por rama


def fases(var, t):
    """phi_k(t) para cada rama (K x len(t))."""
    tk = np.array([p[0] for p in var["giro"]]); rk = np.array([p[1] for p in var["giro"]])
    rate = np.interp(t, tk, rk)
    acum = np.concatenate([[0.0], np.cumsum(0.5 * (rate[1:] + rate[:-1]) * np.diff(t))])
    K = var["ramas"]
    return 2 * np.pi * (var["fase"] + np.arange(K)[:, None] / K + acum[None, :])


def build(nombre):
    var = VARIANTES[nombre]
    _, P = sm.build()
    n_rows, n_v = P.shape[0], P.shape[1]
    t = np.linspace(0, 1, n_rows)
    vv = np.linspace(0, 1, n_v)
    hoja = sm.grids(P)
    Lw, Rw = P[:, 0], P[:, -1]
    ancho = np.linalg.norm(Rw - Lw, axis=1)
    across = (Rw - Lw) / np.maximum(ancho[:, None], 1e-6)
    phi = fases(var, t)
    A, h, rho, nt = var["amplitud"], var["medio_ancho"], var["redondez"], N_THETA
    # tubo achatado: el ángulo theta de la tela (-90° a 90°) cae en c + h sin(rho theta) / sin(rho 90°)
    norm = math.sin(rho * math.pi / 2)
    def theta_de(x):                       # x = (v - c) / h
        return np.arcsin(np.clip(x * norm, -1, 1)) / rho
    verts, uv0, uv1, uv2, uv3, quads = [], [], [], [], [], []
    for k in range(var["ramas"]):
        base = len(verts)
        c = 0.5 - 0.5 * A * np.cos(phi[k])
        th_lo = np.maximum(theta_de((0.0 - c) / h), -np.pi / 2)
        th_hi = np.minimum(theta_de((1.0 - c) / h), np.pi / 2)
        for i in range(n_rows):
            th = th_lo[i] + (th_hi[i] - th_lo[i]) * np.linspace(0, 1, nt + 1)
            v = np.clip(c[i] + h * np.sin(rho * th) / norm, 0, 1)
            pos = (1 - v)[:, None] * Lw[i] + v[:, None] * Rw[i]
            s = np.interp(v, vv, hoja["s"][i])
            d_punta = np.interp(v, vv, hoja["dist_punta"][i])
            d_fuente = np.interp(v, vv, hoja["dist_fuente"][i])
            v_borde = np.linspace(0, 1, nt + 1)
            v_tex = th / np.pi + 0.5                                   # coordenada de la tela de la rama (fija en theta)
            for j in range(nt + 1):
                verts.append([pos[j, 0], pos[j, 1], 0.0])
                uv0.append([s[j] / sm.LARGO_TEXTURA, v_borde[j], v_tex[j] - v_borde[j], var["flujo"][k % len(var["flujo"])]])
                uv1.append([t[i], ancho[i], v[j]])
                uv2.append([across[i, 0], across[i, 1]])
                uv3.append([d_punta[j], d_fuente[j]])
        W = nt + 1
        for i in range(n_rows - 1):
            tm = 0.5 * (phi[k, i] + phi[k, i + 1])
            for j in range(nt):
                thc = 0.5 * (th_lo[i] + th_hi[i]) + (th_hi[i] - th_lo[i]) * ((j + 0.5) / nt - 0.5)
                prof = math.sin(tm) + var["abombado"] * math.cos(thc)
                a, b = base + i * W + j, base + i * W + j + 1
                cc, d = base + (i + 1) * W + j, base + (i + 1) * W + j + 1
                quads.append((prof, k, [a, cc, b, b, cc, d]))
    quads.sort(key=lambda q: q[0])                                     # de atrás hacia adelante
    tris = [x for q in quads for x in q[2]]
    flat = lambda rows: [round(float(x), 5) for r in rows for x in r]
    data = dict(name=nombre, z=sm.Z_SABANA, vertices=flat(verts), uv0=flat(uv0), uv1=flat(uv1), uv2=flat(uv2), uv3=flat(uv3),
                triangles=tris)
    return data, quads


def luz_textura(w=256, h=128):
    """Mapa de luz de las ramas (X = t, Y = theta de la rama: 0 a la izquierda, 1 a la derecha): como un tubo iluminado
    desde arriba a la izquierda. 0,5 = neutro; la luz sube facetas enteras de tono y la sombra las baja (nunca más oscuro
    que el fondo de la tela: en el juego el tono más oscuro es el fondo)."""
    y = (np.arange(h) + 0.5) / h
    x = (np.arange(w) + 0.5) / w
    perfil = 0.3 + 0.32 * np.exp(-((y - 0.32) / 0.2) ** 2) - 0.12 * np.clip((y - 0.62) / 0.3, 0, 1)
    img = np.repeat(perfil[:, None], w, axis=1)
    img += 0.04 * np.sin(2 * np.pi * (x[None, :] * 3.0 + y[:, None] * 0.5))   # algo de variación a lo largo
    img = np.clip(img, 0, 1)[::-1]                                              # fila de arriba del PNG = v 1
    return (img * 255 + 0.5).astype(np.uint8)


def preview(data, quads, ref_path, out_path):
    """Cada rama de un color sobre el cuadro de referencia, con sus hebras (en blanco) y el orden de dibujo final."""
    import cv2
    img = cv2.imread(ref_path)
    over = img.copy()
    V = np.array(data["vertices"]).reshape(-1, 3)[:, :2]
    R = sm.world_to_ref(V, sm.Z_SABANA)
    colores = [(60, 60, 230), (60, 200, 60), (230, 140, 40)]
    for prof, k, tri in quads:
        q = R[[tri[0], tri[2], tri[5], tri[1]]].astype(np.int32)     # a, b, d, c
        cv2.fillPoly(over, [q], colores[k % 3])
        cv2.polylines(over, [R[[tri[0], tri[1]]].astype(np.int32)], False, (255, 255, 255), 1)
    cv2.imwrite(out_path, cv2.addWeighted(img, 0.35, over, 0.65, 0))


def write(folder, preview_dir=None, ref_path=None):
    os.makedirs(folder, exist_ok=True)
    for nombre in VARIANTES:
        data, quads = build(nombre)
        path = os.path.join(folder, nombre + ".json")
        with open(path, "w") as fh:
            json.dump(data, fh)
        print(f"{path}: {len(data['vertices']) // 3} vértices, {len(data['triangles']) // 3} triángulos")
        if preview_dir:
            preview(data, quads, ref_path, os.path.join(preview_dir, nombre + "_preview.jpg"))


if __name__ == "__main__":
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "out")
    write(folder, *(sys.argv[2:4] if len(sys.argv) > 3 else (None, None)))
