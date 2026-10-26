"""Imprime dónde cae en pantalla (coords Unity 0..1) cada punto (a, c) de una cinta y el ángulo de la hebra.
Uso: probe.py 'json {pos, scale, rot_z, mat}' [objeto]"""
import sys, json, math
sys.path.insert(0, ".")
import numpy as np
import fx, humo_scene, preview3d
v = json.loads(sys.argv[1]); objname = sys.argv[2] if len(sys.argv) > 2 else "Velo_Frente"
name, mat, pos, s, rz = [o for o in humo_scene.OBJECTS if o[0] == objname][0]
gk, base = humo_scene.MATERIALS[mat]
g = fx.ALL[gk]()
over = dict(base); over.update(v.get("mat", {}))
props = preview3d.mat_props(g, over)
pos = v.get("pos", pos); s = v.get("scale", s); rz = v.get("rot_z", rz)
A = np.array(v.get("a", [0.02, 0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9, 1.0]), np.float32)
C = np.array(v.get("c", [0.02, 0.25, 0.5, 0.75, 0.98]), np.float32)
da = 0.01
U, V = np.meshgrid(np.concatenate([A, A + da]), C)
geo = g.eval_uv(U, V, 10.0 + v.get("dt", 0.0), props, want=("position", "normal"))
P = geo["position"]; N = geo["normal"]
th = math.radians(rz); R = np.array([[math.cos(th), -math.sin(th), 0], [math.sin(th), math.cos(th), 0], [0, 0, 1]], np.float32)
Pw = (P.reshape(-1, 3) * s) @ R.T + np.array(pos, np.float32); Pw = Pw.reshape(P.shape)
Nw = (N.reshape(-1, 3) @ R.T).reshape(N.shape)
f = 1 / math.tan(math.radians(18))
z = Pw[..., 2] + 12
ux = 0.5 + Pw[..., 0] / z * f / (16 / 9) * 0.5; uy = 0.5 - Pw[..., 1] / z * f * 0.5
n = len(A)
print("filas c, columnas a. Cada celda: u_x,u_y [ángulo de la hebra en pantalla, ° sobre la horizontal] (B = cara trasera, E = de canto)")
print("      " + "".join("    a=%-12.2f" % x for x in A))
for j, cc in enumerate(C):
    cells = []
    for i in range(n):
        dx = (ux[j, n + i] - ux[j, i]) * 16; dy = -(uy[j, n + i] - uy[j, i]) * 9
        ang = math.degrees(math.atan2(dy, dx))
        nz = Nw[j, i, 2]
        tag = "E" if abs(nz) < 0.25 else ("B" if nz > 0 else " ")
        cells.append("%.3f,%.3f[%4.0f%s]" % (ux[j, i], uy[j, i], ang, tag))
    print("c=%.2f " % cc + " ".join(cells))
