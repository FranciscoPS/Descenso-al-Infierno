"""Genera las texturas pintadas de los VFX (hebras del humo rojo y siluetas).
Todo es determinista (semillas fijas). Las hebras se dibujan supermuestreadas y repetibles en X."""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
import warnings; warnings.filterwarnings('ignore')

OUT = sys.argv[1] if len(sys.argv) > 1 else "tex"
os.makedirs(OUT, exist_ok=True)

def c255(c, a=1.0):
    return tuple(int(round(max(0, min(1, x)) * 255)) for x in c) + (int(round(a * 255)),)

# ------------------------------------------------------------------ humo rojo: hebras
def hebras_humo(W=2048, H=1024, SS=2, seed=7):
    """Hebras pintadas como pinceladas: trazos afilados en los extremos, ligeramente divergentes y curvados,
    sobre un fondo con degradado (más claro hacia el borde superior). Repetible en X."""
    rng = np.random.default_rng(seed)
    w, h = W * SS, H * SS
    base = (0.700, 0.128, 0.305)
    tones = [(0.520, 0.080, 0.240), (0.615, 0.100, 0.272), (0.790, 0.150, 0.318), (0.875, 0.225, 0.360), (0.925, 0.330, 0.395)]
    tone_p = [0.20, 0.22, 0.26, 0.20, 0.12]
    line_cols = [(0.95, 0.44, 0.42), (0.97, 0.54, 0.46), (0.92, 0.36, 0.40)]
    salmon = [(0.973, 0.403, 0.375), (0.985, 0.47, 0.40)]
    img = Image.new("RGBA", (w, h), c255(base))
    dr = ImageDraw.Draw(img)

    def stroke(x0, y0, length, wmax, angle, curve, tip_in=0.35, tip_out=0.65):
        """Polígono de una pincelada: centro = recta con ángulo + curvatura cuadrática; ancho = perfil afilado."""
        n = max(20, int(length * 160))
        top, bot = [], []
        ca, sa = math.cos(angle), math.sin(angle)
        for i in range(n + 1):
            t = i / n
            d = length * t
            # centro: avanza en la dirección del trazo y se curva
            cx = x0 + ca * d - sa * curve * d * d
            cy = y0 + sa * d + ca * curve * d * d
            prof = (math.sin(math.pi * t) ** 0.55) if 0 < t < 1 else 0.0
            half = 0.5 * wmax * prof
            # normal aproximada (perpendicular a la dirección)
            nx, ny = -sa, ca
            top.append((cx + nx * half, cy + ny * half)); bot.append((cx - nx * half, cy - ny * half))
        return top, bot

    def draw_poly(top, bot, col):
        pts = top + bot[::-1]
        for offy in (-1.0, 0.0, 1.0):
            for off in (-1.0, 0.0, 1.0):
                dr.polygon([((x + off) * w, (y + offy) * h) for x, y in pts], fill=col)

    def draw_line(path, width_px, col):
        for offy in (-1.0, 0.0, 1.0):
            for off in (-1.0, 0.0, 1.0):
                dr.line([((x + off) * w, (y + offy) * h) for x, y in path], fill=col, width=max(1, int(round(width_px * SS))), joint="curve")

    strokes = []
    for i in range(34):
        length = rng.uniform(0.4, 1.2)
        wmax = rng.choice([rng.uniform(0.03, 0.07), rng.uniform(0.07, 0.16), rng.uniform(0.16, 0.30)], p=[0.30, 0.40, 0.30])
        angle = math.radians(rng.normal(0.0, 4.0))          # casi horizontales, con pequeña divergencia
        curve = rng.normal(0.0, 0.06)
        strokes.append((wmax, length, rng.uniform(0, 1), rng.uniform(-0.05, 1.05), angle, curve))
    strokes.sort(key=lambda st: -st[0])
    edges = []
    for wmax, length, x0, y0, angle, curve in strokes:
        col = tones[rng.choice(len(tones), p=tone_p)]
        top, bot = stroke(x0, y0, length, wmax, angle, curve)
        draw_poly(top, bot, c255(col))
        if rng.random() < 0.35:
            a = rng.uniform(0.1, 0.4); b = min(1.0, a + rng.uniform(0.2, 0.5))
            seg = top[int(a * len(top)):int(b * len(top))]
            if len(seg) > 3: edges.append(seg)
    # líneas claras finas sobre el borde superior de algunas pinceladas
    for seg in edges:
        draw_line(seg, rng.uniform(9.0, 14.0), c255(line_cols[rng.integers(len(line_cols))]))
    # hilos salmón largos y finos (pocos)
    for i in range(6):
        top, bot = stroke(rng.uniform(0, 1), rng.uniform(0.05, 0.95), rng.uniform(0.5, 1.2), rng.uniform(0.010, 0.024), math.radians(rng.normal(0, 3)), rng.normal(0, 0.05))
        draw_poly(top, bot, c255(salmon[rng.integers(len(salmon))]))
    return img.resize((W, H), Image.LANCZOS).convert("RGB")

# ------------------------------------------------------------------ siluetas
def silueta_ciudad(W=2048, H=512, seed=3):
    rng = np.random.default_rng(seed)
    SS = 2; w, h = W * SS, H * SS
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0)); dr = ImageDraw.Draw(img)
    col = (255, 255, 255, 255)
    base_y = 0.62
    dr.rectangle([0, base_y * h, w, h], fill=col)
    x = 0.0
    while x < 1.0:
        bw = rng.uniform(0.02, 0.06); bh = rng.uniform(0.05, 0.22)
        top = base_y - bh
        dr.rectangle([x * w, top * h, (x + bw) * w, h], fill=col)
        roof = rng.uniform(0.03, 0.10)
        dr.polygon([(x * w, top * h), ((x + bw / 2) * w, (top - roof) * h), ((x + bw) * w, top * h)], fill=col)
        if rng.random() < 0.22:   # aguja
            sx = x + bw * rng.uniform(0.3, 0.7); sw = rng.uniform(0.006, 0.012); sh = rng.uniform(0.25, 0.5)
            dr.polygon([((sx - sw) * w, (top - roof * 0.3) * h), (sx * w, (top - roof - sh) * h), ((sx + sw) * w, (top - roof * 0.3) * h)], fill=col)
        x += bw * rng.uniform(0.6, 1.0)
    img = img.resize((W, H), Image.LANCZOS)
    a = np.asarray(img)[..., 3]
    out = np.zeros((H, W, 4), np.uint8); out[..., :3] = 255; out[..., 3] = a
    return Image.fromarray(out, "RGBA")

def silueta_rocas(W=1024, H=512, seed=11):
    rng = np.random.default_rng(seed)
    SS = 2; w, h = W * SS, H * SS
    img = Image.new("L", (w, h), 0); dr = ImageDraw.Draw(img)
    for cx, cw, ch in ((0.06, 0.12, 0.95), (0.30, 0.09, 0.62), (0.62, 0.07, 0.38), (0.88, 0.16, 0.55)):
        pts = []
        n = 14
        for i in range(n + 1):
            t = i / n
            ang = math.pi * t
            r = 1.0 + rng.uniform(-0.12, 0.12)
            px = cx + math.cos(math.pi - ang) * cw * 0.5 * r
            py = 1.0 - math.sin(ang) * ch * r * (0.85 + 0.3 * (1 - abs(t - 0.45)))
            pts.append((px * w, py * h))
        pts += [((cx + cw * 0.55) * w, h), ((cx - cw * 0.55) * w, h)]
        dr.polygon(pts, fill=255)
    img = img.resize((W, H), Image.LANCZOS)
    out = np.zeros((H, W, 4), np.uint8); out[..., :3] = 255; out[..., 3] = np.asarray(img)
    return Image.fromarray(out, "RGBA")

def brasero(W=512, H=512, seed=5):
    """Brasero de huesos/púas visto de frente: barras verticales oscuras que se abren hacia arriba."""
    rng = np.random.default_rng(seed)
    SS = 2; w, h = W * SS, H * SS
    img = Image.new("L", (w, h), 0); dr = ImageDraw.Draw(img)
    cx = 0.5
    # base
    dr.polygon([((cx - 0.30) * w, 0.62 * h), ((cx + 0.30) * w, 0.62 * h), ((cx + 0.14) * w, 0.82 * h), ((cx - 0.14) * w, 0.82 * h)], fill=255)
    dr.rectangle([(cx - 0.05) * w, 0.80 * h, (cx + 0.05) * w, 1.0 * h], fill=255)
    # barras/huesos
    n = 11
    for i in range(n):
        t = (i / (n - 1)) * 2 - 1
        bx = cx + t * 0.27; tx = cx + t * 0.42 + rng.uniform(-0.01, 0.01)
        ty = 0.26 + abs(t) * 0.05 + rng.uniform(-0.03, 0.03)
        bw = rng.uniform(0.016, 0.026)
        dr.polygon([((bx - bw) * w, 0.64 * h), ((bx + bw) * w, 0.64 * h), ((tx + bw * 0.7) * w, ty * h), ((tx - bw * 0.7) * w, ty * h)], fill=255)
        dr.ellipse([(tx - bw * 1.3) * w, (ty - bw * 1.3) * h, (tx + bw * 1.3) * w, (ty + bw * 1.3) * h], fill=255)
    img = img.resize((W, H), Image.LANCZOS)
    out = np.zeros((H, W, 4), np.uint8); out[..., :3] = 255; out[..., 3] = np.asarray(img)
    return Image.fromarray(out, "RGBA")


def llama_suave(W=512, H=1024, seed=21):
    """Llama fantasmal pintada: nube ancha y luminosa en la base que se afina en una cola. A = forma, R = núcleo."""
    rng = np.random.default_rng(seed)
    ys, xs = np.mgrid[0:H, 0:W].astype(np.float32)
    u = (xs + 0.5) / W; v = 1.0 - (ys + 0.5) / H          # v=0 base, v=1 punta
    def blob(cx, cy, rx, ry, p=2.0):
        d = ((u - cx) / rx) ** 2 + ((v - cy) / ry) ** 2
        return np.exp(-d ** (p / 2.0))
    # línea central ligeramente curvada
    xc = 0.5 + 0.06 * np.sin(v * 6.0) * v
    a = np.zeros((H, W), np.float32)
    a += blob(0.5, 0.10, 0.34, 0.14)                      # base ancha
    a += 0.9 * blob(0.46, 0.22, 0.26, 0.16)
    a += 0.8 * blob(0.55, 0.36, 0.17, 0.18)
    for cy, rx, ry in ((0.50, 0.11, 0.16), (0.62, 0.085, 0.15), (0.73, 0.065, 0.14), (0.83, 0.05, 0.12), (0.91, 0.035, 0.09)):
        cx = 0.5 + 0.06 * np.sin(cy * 6.0) * cy
        a += 0.75 * blob(cx, cy, rx, ry)
    a = np.clip(a, 0, 1.3)
    # bordes "pintados": umbral suave en dos niveles (cuerpo y halo)
    body = np.clip((a - 0.28) / 0.22, 0, 1)
    halo = np.clip((a - 0.10) / 0.25, 0, 1) * 0.55
    alpha = np.maximum(body, halo)
    core = np.clip((a - 0.95) / 0.4, 0, 1) * np.clip(1.0 - v * 1.1, 0, 1)
    out = np.zeros((H, W, 4), np.uint8)
    out[..., 0] = (core * 255).astype(np.uint8)
    out[..., 1] = (body * 255).astype(np.uint8)
    out[..., 2] = 0
    out[..., 3] = (alpha * 255).astype(np.uint8)
    return Image.fromarray(out)

if __name__ == "__main__":
    hebras_humo().save(os.path.join(OUT, "T_HumoRojo_Hebras.png"))
    silueta_ciudad().save(os.path.join(OUT, "T_Silueta_Ciudad.png"))
    silueta_rocas().save(os.path.join(OUT, "T_Silueta_Rocas.png"))
    brasero().save(os.path.join(OUT, "T_Silueta_Brasero.png"))
    llama_suave().save(os.path.join(OUT, "T_Llama_Suave.png"))
    print("texturas generadas en", OUT)
