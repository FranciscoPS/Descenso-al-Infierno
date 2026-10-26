"""Previsualizador 3D de las cintas: evalúa el vertex shader (posición/normal) y el fragment (color/alpha) del grafo
sobre una rejilla densa de UV, transforma con el objeto, proyecta con la cámara de la estación y compone por
profundidad (splatting con z-buffer). Sirve para iterar forma y movimiento sin pasar por Unity."""
import math, sys
import numpy as np
from PIL import Image
sys.path.insert(0, ".")
import sgdsl

F32 = np.float32

def mat_props(graph, overrides):
    """Valores de las propiedades del material (defaults del grafo + overrides del material)."""
    vals = {}
    for p in graph.props:
        if p.kind == "tex": continue
        v = overrides.get(p.ref, p.default)
        if p.kind == "vec2": v = (v[0], v[1])
        vals[p.ref] = v
    return vals

def render(objects, t, W=960, H=540, cam_z=-12.0, fov=36.0, bg=(0.613, 0.092, 0.266), na=900, nc=96, splat=2, return_mask=False):
    """objects: lista de dict(graph=Graph, mat=dict, pos=(x,y,z), scale=s, rot_z=grados)."""
    f = 1.0 / math.tan(math.radians(fov) / 2)
    img = np.ones((H, W, 3), F32) * np.array(bg, F32)
    depth = np.full((H, W), np.inf, F32)
    a = (np.arange(na, dtype=F32) + 0.5) / na
    c = (np.arange(nc, dtype=F32) + 0.5) / nc
    U, V = np.meshgrid(a, c)            # (nc, na)
    all_px, all_py, all_z, all_col = [], [], [], []
    for ob in objects:
        g = ob["graph"]; props = mat_props(g, ob.get("mat", {}))
        geo = g.eval_uv(U, V, t, props, want=("position", "normal"))
        P = geo["position"].reshape(-1, 3); N = geo["normal"].reshape(-1, 3)
        s = ob["scale"]; th = math.radians(ob.get("rot_z", 0.0)); cth, sth = math.cos(th), math.sin(th)
        R = np.array([[cth, -sth, 0], [sth, cth, 0], [0, 0, 1]], F32)
        Pw = (P * s) @ R.T + np.array(ob["pos"], F32)
        Nw = N @ R.T
        nview = np.stack([Nw[:, 0], Nw[:, 1], -Nw[:, 2]], -1)          # vista de Unity: z hacia la cámara
        nview /= np.maximum(np.linalg.norm(nview, axis=1, keepdims=True), 1e-6)
        sh = g.eval_uv(U, V, t, props, view_normal=nview.reshape(nc, na, 3), want=("base_color", "alpha"))
        col = sh["base_color"].reshape(-1, 3); al = sh["alpha"].reshape(-1)
        keep = al >= 0.5
        z = Pw[:, 2] - cam_z
        keep &= z > 0.3
        px = (Pw[:, 0] / z * f / (W / H) * 0.5 + 0.5) * W
        py = (1 - (Pw[:, 1] / z * f * 0.5 + 0.5)) * H
        all_px.append(px[keep]); all_py.append(py[keep]); all_z.append(z[keep]); all_col.append(col[keep])
    if not all_px: return (img, np.zeros((H, W), bool)) if return_mask else img
    px = np.concatenate(all_px); py = np.concatenate(all_py); z = np.concatenate(all_z); col = np.concatenate(all_col)
    order = np.argsort(-z)                  # de lejos a cerca: lo cercano sobrescribe
    px, py, z, col = px[order], py[order], z[order], col[order]
    for dy in range(splat):
        for dx in range(splat):
            ix = np.floor(px).astype(np.int64) + dx; iy = np.floor(py).astype(np.int64) + dy
            m = (ix >= 0) & (ix < W) & (iy >= 0) & (iy < H)
            img[iy[m], ix[m]] = col[m]
            depth[iy[m], ix[m]] = 0
    return (img, np.isfinite(depth)) if return_mask else img

def save(img, path):
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(path)
