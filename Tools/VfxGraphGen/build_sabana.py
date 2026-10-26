"""Escribe en el proyecto solo los assets de la sábana de humo rojo calcada del juego, sin tocar la escena:
textura T_HumoHebras, grafo SG_SabanaHumo, materiales de humo_scene.SABANA_MATERIALS y las mallas en out/*.json
(el editor las convierte en assets con Tools > Descenso al Infierno > VFX > Importar mallas de humo).

Uso: python build_sabana.py [raíz del proyecto]
"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np
from PIL import Image
import fx, sgdsl, humo_scene, gen_humo_hebras, sabana_mesh
from unity_assets import guid, SG_MAIN_FILEID, native_meta, texture_meta, material, shadergraph_meta

PROJECT = sys.argv[1] if len(sys.argv) > 1 else os.path.abspath(os.path.join(HERE, "..", ".."))
ROOT = "Assets/DescensoCartas3D"
SH_DIR, MAT_DIR, TEX_DIR = f"{ROOT}/Shaders/VFX", f"{ROOT}/Materials/VFX", f"{ROOT}/Textures/VFX"


def write(rel, text):
    p = os.path.join(PROJECT, rel)
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "w", encoding="utf-8") as fh:
        fh.write(text)


# textura de hebras: se repite a lo largo (U) y se sujeta a lo ancho (V); son datos, no color (sin sRGB)
tex_rel = f"{TEX_DIR}/T_HumoHebras.png"
os.makedirs(os.path.join(HERE, "tex"), exist_ok=True)
img = gen_humo_hebras.generate(humo_scene.SABANA_TEXTURA_SEMILLA)
Image.fromarray(img).save(os.path.join(HERE, "tex", "T_HumoHebras.png"))
Image.fromarray(img).save(os.path.join(PROJECT, tex_rel))
write(tex_rel + ".meta", texture_meta(tex_rel, 0, 1, mips=1, max_size=4096, srgb=0))
tex_guid = guid("asset:" + tex_rel)

# mapa de luz: lo escribe luz_desde_referencia.py una sola vez (PNG editable en el proyecto); aquí solo se referencia
luz_rel = f"{TEX_DIR}/T_HumoLuz.png"
if not os.path.exists(os.path.join(PROJECT, luz_rel)):
    raise SystemExit(f"Falta {luz_rel}: corre luz_desde_referencia.py con el cuadro de referencia")
tex_guids = {"_HebrasTex": tex_guid, "_LuzTex": guid("asset:" + luz_rel)}

# grafo
g = fx.ALL["sabana_humo"]()
for p in g.props:
    if p.kind == "tex":
        p.tex_guid = tex_guids[p.ref]
errs = sgdsl.validate(g)
if errs:
    raise SystemExit(f"SG_SabanaHumo: {errs}")
sg_rel = f"{SH_DIR}/SG_SabanaHumo.shadergraph"
write(sg_rel, sgdsl.emit(g))
write(sg_rel + ".meta", shadergraph_meta(sg_rel))
print(f"SG_SabanaHumo: {len(g.nodes)} nodos, {len(g.props)} propiedades")

# materiales
for name, over in humo_scene.SABANA_MATERIALS.items():
    over = dict(over)
    queue = over.pop("queue", -1)
    floats, colors, texs = {}, {}, {}
    for p in g.props:
        v = over.get(p.ref, p.default)
        if p.kind == "float": floats[p.ref] = v
        elif p.kind == "vec2": colors[p.ref] = (v[0], v[1], 0.0, 0.0)
        elif p.kind == "color": colors[p.ref] = tuple(v) if len(v) == 4 else tuple(v) + (1.0,)
        elif p.kind == "tex": texs[p.ref] = tex_guids[p.ref]
    rel = f"{MAT_DIR}/{name}.mat"
    write(rel, material(name, f"{{fileID: {SG_MAIN_FILEID}, guid: {guid('sg:' + sg_rel)}, type: 3}}", floats, colors, texs, queue))
    write(rel + ".meta", native_meta(rel))
    print("material", name)

# mallas (las importa el editor: Tools > Descenso al Infierno > VFX > Importar mallas de humo)
sabana_mesh.write_all(os.path.join(HERE, "out"))
