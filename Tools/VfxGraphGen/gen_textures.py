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

def luna(S=1024, seed=4):
    """Luna roja plana: disco con borde claro fino y grietas oscuras, como la del cielo de París."""
    rng = np.random.default_rng(seed)
    SS = 2; s = S * SS
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0)); dr = ImageDraw.Draw(img)
    r = 0.48 * s; cx = cy = s / 2
    dr.ellipse([cx - r, cy - r, cx + r, cy + r], fill=c255((1.0, 0.42, 0.42)))
    r2 = r * 0.985
    dr.ellipse([cx - r2, cy - r2, cx + r2, cy + r2], fill=c255((0.90, 0.16, 0.25)))
    # zonas algo más claras y grietas
    for k in range(5):
        a0 = rng.uniform(0, 6.28); rr = r * rng.uniform(0.2, 0.7)
        px, py = cx + math.cos(a0) * rr, cy + math.sin(a0) * rr
        er = r * rng.uniform(0.12, 0.3)
        dr.ellipse([px - er, py - er * 0.6, px + er, py + er * 0.6], fill=c255((0.94, 0.22, 0.28)))
    for k in range(14):
        a0 = rng.uniform(0, 6.28); rr = r * rng.uniform(0.1, 0.85)
        px, py = cx + math.cos(a0) * rr, cy + math.sin(a0) * rr
        pts = [(px, py)]
        ang = rng.uniform(0, 6.28)
        for j in range(rng.integers(3, 7)):
            ang += rng.normal(0, 0.6); step = r * rng.uniform(0.04, 0.10)
            px += math.cos(ang) * step; py += math.sin(ang) * step
            if math.hypot(px - cx, py - cy) > r2 * 0.97: break
            pts.append((px, py))
        if len(pts) > 1: dr.line(pts, fill=c255((0.70, 0.09, 0.18)), width=int(rng.uniform(3, 7)), joint="curve")
    return img.resize((S, S), Image.LANCZOS)

def hebras_velo(W=2048, H=1024, SS=2, seed=11):
    """Interior de la sábana de humo como en la referencia: zonas grandes casi planas de rosa con poco contraste,
    muchas líneas finas claras onduladas que siguen el flujo, pocas hebras salmón gruesas y algunas líneas oscuras.
    Repetible en X e Y."""
    rng = np.random.default_rng(seed)
    w, h = W * SS, H * SS
    base = (0.785, 0.170, 0.320)
    patches = [(0.720, 0.140, 0.300), (0.830, 0.200, 0.340), (0.860, 0.235, 0.360), (0.690, 0.125, 0.290)]
    img = Image.new("RGBA", (w, h), c255(base)); dr = ImageDraw.Draw(img)
    def wrap_poly(pts, col):
        for oy in (-1, 0, 1):
            for ox in (-1, 0, 1):
                dr.polygon([((x + ox) * w, (y + oy) * h) for x, y in pts], fill=col)
    def wrap_line(pts, wid, col):
        for oy in (-1, 0, 1):
            for ox in (-1, 0, 1):
                dr.line([((x + ox) * w, (y + oy) * h) for x, y in pts], fill=col, width=max(1, int(round(wid * SS))), joint="curve")
    def path(x0, y0, length, amp, freq, zig=0.0, n=None):
        n = n or max(12, int(length * 120)); ph = rng.uniform(0, 6.28); pts = []
        for i in range(n + 1):
            t = i / n; x = x0 + length * t
            y = y0 + amp * math.sin(ph + freq * 6.2832 * t) + (zig * (1 if i % 2 else -1) * rng.uniform(0.3, 1.0) if zig else 0.0)
            pts.append((x, y))
        return pts
    # 1) zonas grandes de poco contraste (formas largas y suaves)
    for i in range(22):
        length = rng.uniform(0.6, 1.3); wid = rng.uniform(0.10, 0.30)
        top = path(rng.uniform(0, 1), rng.uniform(0, 1), length, rng.uniform(0.005, 0.02), rng.uniform(0.5, 1.5), n=40)
        prof = [math.sin(math.pi * (k / (len(top) - 1))) ** 0.6 for k in range(len(top))]
        bot = [(x, y + wid * p) for (x, y), p in zip(top, prof)]
        top2 = [(x, y + wid * 0.08 * p) for (x, y), p in zip(top, prof)]
        wrap_poly(top2 + bot[::-1], c255(patches[rng.integers(len(patches))]))
    # 2) muchas líneas finas claras onduladas (la firma de la referencia)
    for i in range(22):
        L = rng.uniform(0.3, 0.9)
        pts = path(rng.uniform(0, 1), rng.uniform(0, 1), L, rng.uniform(0.004, 0.016), rng.uniform(0.8, 2.5), zig=rng.uniform(0.0, 0.0012), n=max(8, int(L * 45)))
        col = (0.96, 0.52, 0.50) if rng.random() < 0.75 else (0.93, 0.42, 0.45)
        wrap_line(pts, rng.uniform(2.0, 4.5), c255(col))
    # 3) algunas líneas oscuras finas
    for i in range(14):
        pts = path(rng.uniform(0, 1), rng.uniform(0, 1), rng.uniform(0.2, 0.6), rng.uniform(0.003, 0.01), rng.uniform(1, 3))
        wrap_line(pts, rng.uniform(2.0, 3.5), c255((0.62, 0.10, 0.25)))
    # 4) pocas hebras salmón gruesas, afiladas en los extremos
    for i in range(5):
        x0, y0, length = rng.uniform(0, 1), rng.uniform(0, 1), rng.uniform(0.3, 0.7)
        mid = path(x0, y0, length, rng.uniform(0.004, 0.012), rng.uniform(0.5, 1.5), n=60)
        wid = rng.uniform(0.008, 0.016)
        prof = [math.sin(math.pi * (k / (len(mid) - 1))) ** 0.7 for k in range(len(mid))]
        top = [(x, y - wid * p) for (x, y), p in zip(mid, prof)]; bot = [(x, y + wid * p) for (x, y), p in zip(mid, prof)]
        wrap_poly(top + bot[::-1], c255((0.97, 0.45, 0.40)))
    return img.resize((W, H), Image.LANCZOS).convert("RGB")

def luna_media(S=1024, seed=4):
    """Luna roja con la parte de arriba tapada por una nube oscura (como en la referencia): se ve ~60% inferior."""
    img = luna(S, seed)
    a = np.asarray(img).copy()
    H, W = a.shape[:2]
    rng = np.random.default_rng(seed + 1)
    xs = np.arange(W) / W
    edge = 0.40 + 0.03 * np.sin(xs * 9.0 + 1.3) + 0.015 * np.sin(xs * 23.0 + 0.4)
    ys = (np.arange(H) / H)[:, None]
    hide = ys < edge[None, :]
    a[..., 3] = np.where(hide, 0, a[..., 3])
    return Image.fromarray(a)

def ciudad_color(W=2048, H=512, seed=8):
    """Ciudad en llamas: tejados y agujas en malva oscuro, bruma clara arriba y fuegos naranjas."""
    rng = np.random.default_rng(seed)
    SS = 2; w, h = W * SS, H * SS
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0)); dr = ImageDraw.Draw(img)
    far = c255((0.56, 0.16, 0.31)); mid = c255((0.47, 0.13, 0.27)); near = c255((0.38, 0.10, 0.23))
    def row(base_y, hmin, hmax, wmin, wmax, col, spire_p):
        x = -0.02
        while x < 1.02:
            bw = rng.uniform(wmin, wmax); bh = rng.uniform(hmin, hmax); top = base_y - bh
            dr.rectangle([x * w, top * h, (x + bw) * w, h], fill=col)
            roof = rng.uniform(0.03, 0.09)
            dr.polygon([(x * w, top * h), ((x + bw / 2) * w, (top - roof) * h), ((x + bw) * w, top * h)], fill=col)
            if rng.random() < spire_p:
                sx = x + bw * rng.uniform(0.3, 0.7); sw = rng.uniform(0.004, 0.009); sh = rng.uniform(0.18, 0.42)
                dr.polygon([((sx - sw) * w, (top - roof * 0.3) * h), (sx * w, (top - roof - sh) * h), ((sx + sw) * w, (top - roof * 0.3) * h)], fill=col)
            x += bw * rng.uniform(0.55, 0.95)
    row(0.50, 0.04, 0.14, 0.02, 0.05, far, 0.25)
    row(0.66, 0.05, 0.16, 0.03, 0.07, mid, 0.18)
    # fuegos: lenguas naranjas sobre los tejados del medio
    for i in range(14):
        fx, fy = rng.uniform(0, 1), rng.uniform(0.52, 0.70); fw, fh = rng.uniform(0.01, 0.03), rng.uniform(0.05, 0.14)
        for k in range(4):
            ox = fx + rng.uniform(-fw, fw); oh = fh * rng.uniform(0.5, 1.0)
            dr.polygon([((ox - fw * 0.5) * w, fy * h), (ox * w, (fy - oh) * h), ((ox + fw * 0.5) * w, fy * h)], fill=c255((0.98, rng.uniform(0.38, 0.52), 0.26)))
    row(0.82, 0.04, 0.12, 0.04, 0.09, near, 0.10)
    dr.rectangle([0, 0.90 * h, w, h], fill=near)
    return img.resize((W, H), Image.LANCZOS)

def catedral(W=1024, H=1024, seed=12):
    """Silueta de catedral gótica (dos torres, rosetón, arcos) en rojo oscuro con vitrales brillantes."""
    rng = np.random.default_rng(seed)
    SS = 2; w, h = W * SS, H * SS
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0)); dr = ImageDraw.Draw(img)
    body = c255((0.56, 0.09, 0.22)); dark = c255((0.46, 0.07, 0.19)); glow = c255((0.86, 0.13, 0.25)); glow2 = c255((0.93, 0.24, 0.31))
    P = lambda pts, col: dr.polygon([(x * w, y * h) for x, y in pts], fill=col)
    R = lambda x0, y0, x1, y1, col: dr.rectangle([x0 * w, y0 * h, x1 * w, y1 * h], fill=col)
    R(0.08, 0.10, 0.36, 1.0, body); R(0.64, 0.10, 0.92, 1.0, body); R(0.30, 0.30, 0.70, 1.0, body)
    P([(0.30, 0.30), (0.50, 0.16), (0.70, 0.30)], body)
    for x0 in (0.08, 0.64):
        for k in range(7):
            R(x0 + 0.02 + k * 0.038, 0.05, x0 + 0.035 + k * 0.038, 0.10, body)
        for k in range(3):
            cx = x0 + 0.06 + k * 0.08
            R(cx - 0.018, 0.22, cx + 0.018, 0.40, dark); dr.ellipse([(cx - 0.018) * w, 0.20 * h, (cx + 0.018) * w, 0.24 * h], fill=dark)
            R(cx - 0.010, 0.25, cx + 0.010, 0.38, glow)
        for k in range(2):
            cx = x0 + 0.09 + k * 0.10
            R(cx - 0.03, 0.60, cx + 0.03, 1.0, dark); dr.ellipse([(cx - 0.03) * w, 0.56 * h, (cx + 0.03) * w, 0.64 * h], fill=dark)
            R(cx - 0.015, 0.66, cx + 0.015, 0.95, glow)
    dr.ellipse([0.40 * w, 0.36 * h, 0.60 * w, 0.56 * h], fill=dark)
    dr.ellipse([0.42 * w, 0.38 * h, 0.58 * w, 0.54 * h], fill=glow)
    for k in range(12):
        ang = k / 12 * 6.2832
        dr.line([(0.50 * w, 0.46 * h), ((0.50 + 0.08 * math.cos(ang)) * w, (0.46 + 0.08 * math.sin(ang)) * h)], fill=dark, width=6)
    dr.ellipse([0.47 * w, 0.43 * h, 0.53 * w, 0.49 * h], fill=glow2)
    # contrafuertes y pináculos
    for bx in (0.08, 0.20, 0.34, 0.64, 0.78, 0.90):
        R(bx - 0.012, 0.12, bx + 0.012, 1.0, dark)
        P([(bx - 0.014, 0.12), (bx, 0.02), (bx + 0.014, 0.12)], dark)
    # galería de arcos entre torres
    for k in range(10):
        cx = 0.33 + k * 0.037
        R(cx - 0.010, 0.31, cx + 0.010, 0.36, dark); dr.ellipse([(cx - 0.010) * w, 0.30 * h, (cx + 0.010) * w, 0.32 * h], fill=dark)
    # aguja central detrás
    P([(0.49, 0.18), (0.50, 0.0), (0.51, 0.18)], body)
    R(0.30, 0.62, 0.70, 0.66, dark)
    for k in range(9):
        R(0.315 + k * 0.042, 0.66, 0.335 + k * 0.042, 0.72, dark)
    for cx in (0.38, 0.50, 0.62):
        R(cx - 0.04, 0.78, cx + 0.04, 1.0, dark); dr.ellipse([(cx - 0.04) * w, 0.73 * h, (cx + 0.04) * w, 0.83 * h], fill=dark)
    return img.resize((W, H), Image.LANCZOS)

if __name__ == "__main__":
    hebras_humo().save(os.path.join(OUT, "T_HumoRojo_Hebras.png"))
    silueta_ciudad().save(os.path.join(OUT, "T_Silueta_Ciudad.png"))
    silueta_rocas().save(os.path.join(OUT, "T_Silueta_Rocas.png"))
    brasero().save(os.path.join(OUT, "T_Silueta_Brasero.png"))
    llama_suave().save(os.path.join(OUT, "T_Llama_Suave.png"))
    luna().save(os.path.join(OUT, "T_Luna.png"))
    hebras_velo().save(os.path.join(OUT, "T_Velo_Hebras.png"))
    luna_media().save(os.path.join(OUT, "T_Luna_Media.png"))
    ciudad_color().save(os.path.join(OUT, "T_Ciudad_Color.png"))
    catedral().save(os.path.join(OUT, "T_Catedral.png"))
    print("texturas generadas en", OUT)
