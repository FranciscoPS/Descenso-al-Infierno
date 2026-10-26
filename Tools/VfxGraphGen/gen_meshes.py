"""Mallas OBJ para el humo. OJO: Unity espeja el eje X al importar OBJ; escribimos X negada y caras invertidas para compensar.
Cintas curvas (Bezier) con ancho variable.
UV: u a lo largo de la cinta (0 inicio, 1 final), v a lo ancho (0 borde inferior, 1 superior)."""
import math, os, sys

def bezier(p0, p1, p2, p3, t):
    mt = 1 - t
    return (mt**3*p0[0] + 3*mt*mt*t*p1[0] + 3*mt*t*t*p2[0] + t**3*p3[0],
            mt**3*p0[1] + 3*mt*mt*t*p1[1] + 3*mt*t*t*p2[1] + t**3*p3[1])

def ribbon(name, ctrl, width_fn, segments=64, rows=8, z_bulge=0.0):
    lines = [f"# Velo de humo: cinta curva {name}", f"o {name}", f"g {name}"]
    verts, uvs, norms = [], [], []
    for i in range(segments + 1):
        t = i / segments
        x, y = bezier(*ctrl, t)
        # tangente numérica
        e = 1e-3
        xa, ya = bezier(*ctrl, max(0.0, t - e)); xb, yb = bezier(*ctrl, min(1.0, t + e))
        tx, ty = xb - xa, yb - ya; ln = math.hypot(tx, ty) or 1.0
        nx, ny = -ty / ln, tx / ln          # normal en el plano (perpendicular a la tangente)
        w = width_fn(t)
        for j in range(rows + 1):
            s = j / rows
            off = (s - 0.5) * w
            # ligera curvatura en Z para que la cinta "abombe" hacia la cámara en el centro
            z = -z_bulge * (1 - (2 * s - 1) ** 2)
            verts.append((x + nx * off, y + ny * off, z)); uvs.append((t, s)); norms.append((0.0, 0.0, -1.0))
    for p in verts: lines.append(f"v {-p[0]:.5f} {p[1]:.5f} {p[2]:.5f}")
    for q in uvs: lines.append(f"vt {q[0]:.5f} {q[1]:.5f}")
    for n in norms: lines.append(f"vn {-n[0]:.5f} {n[1]:.5f} {n[2]:.5f}")
    stride = rows + 1
    for i in range(segments):
        for j in range(rows):
            a = i * stride + j + 1; b = a + 1; c = a + stride; d = c + 1
            lines.append(f"f {a}/{a}/{a} {b}/{b}/{b} {d}/{d}/{d}")
            lines.append(f"f {a}/{a}/{a} {d}/{d}/{d} {c}/{c}/{c}")
    return "\n".join(lines) + "\n"

# Las cintas se definen en un espacio local de 1 unidad de largo aprox; se escalan en la escena.
RIBBONS = {
    # nombre: (puntos de control, ancho(t))  -- ancho relativo al largo
    "VeloHumo_A": ([(-0.5, -0.25), (-0.15, -0.05), (0.05, 0.12), (0.5, 0.28)], lambda t: 0.10 + 0.20 * math.sin(math.pi * min(1.0, t * 1.15)) ** 0.8),
    "VeloHumo_B": ([(-0.5, -0.05), (-0.2, 0.10), (0.15, 0.08), (0.5, 0.30)], lambda t: 0.08 + 0.17 * math.sin(math.pi * t) ** 0.7),
    "VeloHumo_C": ([(-0.5, -0.30), (-0.1, -0.20), (0.1, 0.20), (0.5, 0.35)], lambda t: 0.06 + 0.14 * math.sin(math.pi * t) ** 0.9),
}


def tube(name, ctrl, radius_fn, segments=110, around=64):
    """Tubo que sigue una curva Bezier en el plano XY con radio variable. UV: u alrededor (costura en +Z, lejos de la
    cámara), v a lo largo. Normales hacia fuera. Caras con orden antihorario visto desde fuera."""
    lines = [f"# Columna de humo: tubo curvo {name}", f"o {name}", f"g {name}"]
    verts, uvs, norms = [], [], []
    for i in range(segments + 1):
        t = i / segments
        x, y = bezier(*ctrl, t)
        e = 1e-3
        xa, ya = bezier(*ctrl, max(0.0, t - e)); xb, yb = bezier(*ctrl, min(1.0, t + e))
        tx, ty = xb - xa, yb - ya; ln = math.hypot(tx, ty) or 1.0
        tx, ty = tx / ln, ty / ln
        nx, ny = -ty, tx                 # perpendicular en el plano
        r = radius_fn(t)
        for j in range(around + 1):
            u = j / around
            a = u * 2 * math.pi + math.pi / 2       # u=0 -> +Z (atrás)
            ca, sa = math.cos(a), math.sin(a)
            # base ortonormal: n (en plano), z (fuera del plano)
            px = x + nx * r * ca; py = y + ny * r * ca; pz = r * sa
            verts.append((px, py, pz)); uvs.append((u, t)); norms.append((nx * ca, ny * ca, sa))
    for p in verts: lines.append(f"v {-p[0]:.5f} {p[1]:.5f} {p[2]:.5f}")
    for q in uvs: lines.append(f"vt {q[0]:.5f} {q[1]:.5f}")
    for n in norms: lines.append(f"vn {-n[0]:.5f} {n[1]:.5f} {n[2]:.5f}")
    stride = around + 1
    for i in range(segments):
        for j in range(around):
            a = i * stride + j + 1; b = a + 1; c = a + stride; d = c + 1
            lines.append(f"f {a}/{a}/{a} {d}/{d}/{d} {c}/{c}/{c}")
            lines.append(f"f {a}/{a}/{a} {b}/{b}/{b} {d}/{d}/{d}")
    return "\n".join(lines) + "\n"

def flare(t, r0, r1, p=0.9, tip=0.82, tip_shrink=0.3):
    """radio que crece de r0 (base) a r1 (arriba) y se cierra un poco en la punta"""
    r = r0 + (r1 - r0) * (t ** p)
    if t > tip: r *= 1.0 - tip_shrink * (t - tip) / (1.0 - tip)
    return r

TUBES = {
    "ColumnaHumo_A": ([(-0.5, -0.30), (-0.18, -0.10), (0.08, 0.10), (0.5, 0.34)], lambda t: flare(t, 0.035, 0.165)),
    "ColumnaHumo_B": ([(-0.5, -0.08), (-0.2, 0.08), (0.15, 0.10), (0.5, 0.34)], lambda t: flare(t, 0.024, 0.090)),
    "ColumnaHumo_C": ([(-0.5, -0.34), (-0.1, -0.24), (0.1, 0.16), (0.5, 0.38)], lambda t: flare(t, 0.020, 0.070)),
}

def helix_ribbon(name, ctrl, radius_fn, turns, phase, width, rad_scale=1.05, segments=200, t0=0.03, t1=0.97):
    """Cinta fina que gira en hélice alrededor del eje del tubo, apoyada sobre su superficie.
    UV: u = parámetro a lo largo del eje (0..1), v = a lo ancho de la cinta (0..1). Normal radial."""
    def frame(t):
        x, y = bezier(*ctrl, t); e = 1e-3
        xa, ya = bezier(*ctrl, max(0.0, t - e)); xb, yb = bezier(*ctrl, min(1.0, t + e))
        tx, ty = xb - xa, yb - ya; ln = math.hypot(tx, ty) or 1.0
        return (x, y), (-ty / ln, tx / ln)
    def point(t, a):
        (x, y), (nx, ny) = frame(t); r = radius_fn(t) * rad_scale
        ca, sa = math.cos(a), math.sin(a)
        rad = (nx * ca, ny * ca, sa)
        return (x + rad[0] * r, y + rad[1] * r, rad[2] * r), rad
    lines = [f"# Estela de humo: cinta helicoidal {name}", f"o {name}", f"g {name}"]
    verts, uvs, norms = [], [], []
    for i in range(segments + 1):
        s = i / segments; t = t0 + (t1 - t0) * s
        a = phase + turns * 2 * math.pi * s
        p, rad = point(t, a)
        ds = 1e-3
        p2, _ = point(t0 + (t1 - t0) * min(1.0, s + ds), phase + turns * 2 * math.pi * min(1.0, s + ds))
        h = (p2[0] - p[0], p2[1] - p[1], p2[2] - p[2]); hl = math.sqrt(sum(c * c for c in h)) or 1.0
        h = tuple(c / hl for c in h)
        wd = (rad[1] * h[2] - rad[2] * h[1], rad[2] * h[0] - rad[0] * h[2], rad[0] * h[1] - rad[1] * h[0])
        wl = math.sqrt(sum(c * c for c in wd)) or 1.0; wd = tuple(c / wl for c in wd)
        half = 0.5 * width * radius_fn(t) * (math.sin(math.pi * s) ** 0.35)
        for j, off in enumerate((-half, half)):
            verts.append((p[0] + wd[0] * off, p[1] + wd[1] * off, p[2] + wd[2] * off)); uvs.append((s, float(j))); norms.append(rad)
    for p in verts: lines.append(f"v {-p[0]:.5f} {p[1]:.5f} {p[2]:.5f}")
    for q in uvs: lines.append(f"vt {q[0]:.5f} {q[1]:.5f}")
    for n in norms: lines.append(f"vn {-n[0]:.5f} {n[1]:.5f} {n[2]:.5f}")
    for i in range(segments):
        a = i * 2 + 1; b = a + 1; c = a + 2; d = c + 1
        lines.append(f"f {a}/{a}/{a} {d}/{d}/{d} {c}/{c}/{c}")
        lines.append(f"f {a}/{a}/{a} {b}/{b}/{b} {d}/{d}/{d}")
    return "\n".join(lines) + "\n"

# estelas por columna: (giros, fase, ancho relativo al radio)
WISPS = {
    "ColumnaHumo_A": [("Estela_A1", 1.6, 0.3, 0.16), ("Estela_A2", 1.1, 2.4, 0.11), ("Estela_A3", 2.2, 4.1, 0.08), ("Estela_A4", 0.8, 5.3, 0.13)],
    "ColumnaHumo_B": [("Estela_B1", 1.4, 1.0, 0.15), ("Estela_B2", 2.0, 3.6, 0.09)],
    "ColumnaHumo_C": [("Estela_C1", 1.3, 0.7, 0.16), ("Estela_C2", 1.9, 2.9, 0.10)],
}


def strip(name, along=200, across=12):
    """Tira plana: x a lo ancho (-0.5..0.5), y a lo largo (0..1). UV.x = a lo largo, UV.y = a lo ancho.
    El shader (SG_VeloHumo / SG_EstelaCinta) ignora estas posiciones y construye la cinta retorcida desde las UV."""
    lines = [f"# Tira para cintas de humo ({along}x{across})", f"o {name}", f"g {name}"]
    for i in range(along + 1):
        for j in range(across + 1):
            x, y = j / across - 0.5, i / along
            lines.append(f"v {-x:.5f} {y:.5f} 0.00000")
    for i in range(along + 1):
        for j in range(across + 1):
            lines.append(f"vt {i / along:.5f} {j / across:.5f}")
    lines.append("vn 0.00000 0.00000 -1.00000")
    s = across + 1
    for i in range(along):
        for j in range(across):
            a = i * s + j + 1; b = a + 1; c = a + s; d = c + 1
            lines.append(f"f {a}/{a}/1 {d}/{d}/1 {c}/{c}/1")
            lines.append(f"f {a}/{a}/1 {b}/{b}/1 {d}/{d}/1")
    return "\n".join(lines) + "\n"

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "meshes"
    os.makedirs(out, exist_ok=True)
    for name, (ctrl, wfn) in RIBBONS.items():
        open(os.path.join(out, name + ".obj"), "w").write(ribbon(name, ctrl, wfn, z_bulge=0.03))
        print("mesh", name)
    for name, (ctrl, rfn) in TUBES.items():
        open(os.path.join(out, name + ".obj"), "w").write(tube(name, ctrl, rfn))
        print("mesh", name)
        for wname, turns, phase, width in WISPS[name]:
            open(os.path.join(out, wname + ".obj"), "w").write(helix_ribbon(wname, ctrl, rfn, turns, phase, width))
            print("mesh", wname)
