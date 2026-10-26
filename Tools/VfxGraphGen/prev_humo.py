"""Previsualiza la estación del humo rojo (solo velos y estelas) con preview3d. Uso: prev_humo.py salida.png t [W H]"""
import sys, time
sys.path.insert(0, ".")
import fx, humo_scene, preview3d
out = sys.argv[1]; t = float(sys.argv[2]) if len(sys.argv) > 2 else 10.0
W = int(sys.argv[3]) if len(sys.argv) > 3 else 960; H = int(sys.argv[4]) if len(sys.argv) > 4 else 540
graphs = {}
objs = []
for name, mat, pos, s, rz in humo_scene.OBJECTS:
    gk, over = humo_scene.MATERIALS[mat]
    if gk not in graphs: graphs[gk] = fx.ALL[gk]()
    objs.append(dict(graph=graphs[gk], mat=over, pos=pos, scale=s, rot_z=rz))
t0 = time.time()
img = preview3d.render(objs, t, W, H)
preview3d.save(img, out); print("preview", out, "%.1fs" % (time.time() - t0))
