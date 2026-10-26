"""Mapa de luz de la sábana (T_HumoLuz.png): dónde la tela del juego tiene más facetas claras (pliegues iluminados) y
dónde más oscuras. Se mide una sola vez sobre el cuadro de referencia, "desenrollado" con la malla de sabana_mesh.py,
y queda como PNG editable en el proyecto (blanco = más luz, gris 50 % = neutro, negro = más sombra).

Solo guarda la luz a gran escala (suavizado de ~35 px de pantalla), no el dibujo: el dibujo lo pone T_HumoHebras.
En el juego estas franjas de luz quedan fijas en la tela y cambian despacio mientras el dibujo fluye a través de ellas.

Eje X = t (0 en el pellizco, 1 en la punta); eje Y = v (fila de abajo = v 0, borde exterior; fila de arriba = v 1).

Uso: python luz_desde_referencia.py cuadro_referencia.png [raíz del proyecto]
"""
import os, sys
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sabana_mesh
from unity_assets import texture_meta

ANCHO, ALTO = 256, 64            # resolución del mapa (t x v)
SUAVIZADO_PX = 35.0              # escala de la luz que se copia (en px de pantalla de la referencia)


def desenfoque(a, sigma):
    """Gaussiana aproximada con tres pasadas de caja por eje (solo numpy)."""
    r = max(1, int(round(np.sqrt(12 * sigma * sigma / 3 + 1) / 2)))
    def caja(x, eje):
        x = np.moveaxis(x, eje, 0)
        c = np.cumsum(np.pad(x, ((r + 1, r),) + ((0, 0),) * (x.ndim - 1), mode="edge"), axis=0)
        return np.moveaxis((c[2 * r + 1:] - c[:-2 * r - 1]) / (2 * r + 1), 0, eje)
    for eje in (0, 1):
        for _ in range(3):
            a = caja(a, eje)
    return a


def bilinear(img, x, y):
    h, w = img.shape[:2]
    x = np.clip(x, 0, w - 1.001); y = np.clip(y, 0, h - 1.001)
    x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int); fx = (x - x0)[..., None]; fy = (y - y0)[..., None]
    a, b, c, d = img[y0, x0], img[y0, x0 + 1], img[y0 + 1, x0], img[y0 + 1, x0 + 1]
    return (a * (1 - fx) * (1 - fy) + b * fx * (1 - fy) + c * (1 - fx) * fy + d * fx * fy)


def mapa(ref_path):
    ref = np.asarray(Image.open(ref_path).convert("RGB"), np.float32)
    r, g, b = ref[..., 0], ref[..., 1], ref[..., 2]
    lum = r * 0.3 + g * 0.59 + b * 0.11
    tela = ((r > 170) & ~((g > 120) & (r > 225))).astype(np.float32)      # la tela, sin estelas salmón ni cielo
    num, den = desenfoque(lum * tela, SUAVIZADO_PX), desenfoque(tela, SUAVIZADO_PX)
    luz = num / np.maximum(den, 1e-3)
    data, P = sabana_mesh.build()
    R = sabana_mesh.world_to_ref(P, data["z"])                                # (N_T+1, N_V+1, 2) píxeles de la referencia
    t = np.linspace(0, R.shape[0] - 1, ANCHO); v = np.linspace(0, R.shape[1] - 1, ALTO)
    T, V = np.meshgrid(t, v)                                                  # filas = v, columnas = t
    xy = bilinear(R, V, T)                                                    # R indexado [t, v] -> usar (x = v, y = t)
    vals = bilinear(luz[..., None], xy[..., 0], xy[..., 1])[..., 0]
    cobertura = bilinear(den[..., None], xy[..., 0], xy[..., 1])[..., 0]     # cuánta tela hay alrededor (0..1)
    ok = cobertura > 0.4
    z = (vals - vals[ok].mean()) / vals[ok].std()
    peso = np.clip((cobertura - 0.1) / 0.3, 0, 1)                             # cerca del borde y en las puntas, hacia neutro
    out = np.clip(0.5 + 0.25 * z * peso, 0, 1)                                # ±2 desvíos -> 0..1
    return out[::-1]                                                          # fila de arriba = v 1 (convención de Unity)


if __name__ == "__main__":
    ref_path = sys.argv[1]
    project = sys.argv[2] if len(sys.argv) > 2 else os.path.abspath(os.path.join(HERE, "..", ".."))
    rel = "Assets/DescensoCartas3D/Textures/VFX/T_HumoLuz.png"
    img = (mapa(ref_path) * 255 + 0.5).astype(np.uint8)
    Image.fromarray(img).save(os.path.join(project, rel))
    with open(os.path.join(project, rel + ".meta"), "w", encoding="utf-8") as fh:
        fh.write(texture_meta(rel, 1, 1, mips=0, max_size=256, srgb=0))
    print(rel, img.shape, "media", round(float(img.mean()) / 255, 3))
