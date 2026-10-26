"""Escribe en el proyecto solo los assets del humo rojo calcado del juego, sin tocar la escena:
texturas T_HumoHebras, T_HumoPanel, T_HumoLuzRama y T_HumoTubo, grafos SG_SabanaHumo y SG_TuboHumo, materiales de
humo_scene.SABANA_MATERIALS (incluido el del prototipo de ramas) y TUBO_MATERIALS, y las mallas en out/*.json
(el editor las convierte en assets con Tools > Descenso al Infierno > VFX > Importar mallas de humo).

Uso: python build_sabana.py [raíz del proyecto]
"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np
from PIL import Image
import fx, sgdsl, humo_scene, gen_humo_hebras, sabana_mesh, ramas_mesh, tubos_mesh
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
os.makedirs(os.path.join(HERE, "tex"), exist_ok=True)
tex_guid_by_name = {}
for nombre, estilo, semilla in (("T_HumoHebras", "sabana", humo_scene.SABANA_TEXTURA_SEMILLA),
                                ("T_HumoPanel", "panel", humo_scene.PANEL_TEXTURA_SEMILLA)):
    rel = f"{TEX_DIR}/{nombre}.png"
    img = gen_humo_hebras.generate(semilla, estilo)
    Image.fromarray(img).save(os.path.join(HERE, "tex", nombre + ".png"))
    Image.fromarray(img).save(os.path.join(PROJECT, rel))
    write(rel + ".meta", texture_meta(rel, 0, 1, mips=1, max_size=4096, srgb=0))
    tex_guid_by_name[nombre] = guid("asset:" + rel)
tex_guid = tex_guid_by_name["T_HumoHebras"]

# textura de los tubos del prototipo (tubos_mesh.py): el mismo dibujo, pero da la vuelta al tubo: se repite en los dos ejes
rel = f"{TEX_DIR}/T_HumoTubo.png"
img = gen_humo_hebras.generate(humo_scene.TUBO_TEXTURA_SEMILLA, "tubo")
Image.fromarray(img).save(os.path.join(HERE, "tex", "T_HumoTubo.png"))
Image.fromarray(img).save(os.path.join(PROJECT, rel))
write(rel + ".meta", texture_meta(rel, 0, 0, mips=1, max_size=4096, srgb=0))
tex_guid_by_name["T_HumoTubo"] = guid("asset:" + rel)

# luz de tubo de las ramas del prototipo (ramas_mesh.py): mapa chico, sujeto en los dos ejes, datos lineales
rel = f"{TEX_DIR}/T_HumoLuzRama.png"
img = ramas_mesh.luz_textura()
Image.fromarray(img).save(os.path.join(HERE, "tex", "T_HumoLuzRama.png"))
Image.fromarray(img).save(os.path.join(PROJECT, rel))
write(rel + ".meta", texture_meta(rel, 1, 1, mips=0, max_size=256, srgb=0))
tex_guid_by_name["T_HumoLuzRama"] = guid("asset:" + rel)

# mapa de luz: lo escribe luz_desde_referencia.py una sola vez (PNG editable en el proyecto); aquí solo se referencia
luz_rel = f"{TEX_DIR}/T_HumoLuz.png"
if not os.path.exists(os.path.join(PROJECT, luz_rel)):
    raise SystemExit(f"Falta {luz_rel}: corre luz_desde_referencia.py con el cuadro de referencia")
tex_guids = {"_HebrasTex": tex_guid, "_LuzTex": guid("asset:" + luz_rel)}

def grafo_y_materiales(clave, sg_nombre, tex_por_prop, materiales):
    """Escribe el grafo fx.ALL[clave] y sus materiales (valores de humo_scene; una textura se cambia por su nombre)."""
    g = fx.ALL[clave]()
    for p in g.props:
        if p.kind == "tex":
            p.tex_guid = tex_por_prop[p.ref]
    errs = sgdsl.validate(g)
    if errs:
        raise SystemExit(f"{sg_nombre}: {errs}")
    sg_rel = f"{SH_DIR}/{sg_nombre}.shadergraph"
    write(sg_rel, sgdsl.emit(g))
    write(sg_rel + ".meta", shadergraph_meta(sg_rel))
    print(f"{sg_nombre}: {len(g.nodes)} nodos, {len(g.props)} propiedades")
    for name, over in materiales.items():
        over = dict(over)
        queue = over.pop("queue", -1)
        floats, colors, texs = {}, {}, {}
        for p in g.props:
            v = over.get(p.ref, p.default)
            if p.kind == "float": floats[p.ref] = v
            elif p.kind == "vec2": colors[p.ref] = (v[0], v[1], 0.0, 0.0)
            elif p.kind == "color": colors[p.ref] = tuple(v) if len(v) == 4 else tuple(v) + (1.0,)
            elif p.kind == "tex": texs[p.ref] = tex_guid_by_name[over[p.ref]] if p.ref in over else tex_por_prop[p.ref]
        rel = f"{MAT_DIR}/{name}.mat"
        write(rel, material(name, f"{{fileID: {SG_MAIN_FILEID}, guid: {guid('sg:' + sg_rel)}, type: 3}}", floats, colors, texs, queue))
        write(rel + ".meta", native_meta(rel))
        print("material", name)


grafo_y_materiales("sabana_humo", "SG_SabanaHumo", tex_guids, humo_scene.SABANA_MATERIALS)
luzp_rel = f"{TEX_DIR}/T_HumoLuzPantalla.png"      # lo escribe luz_desde_referencia.py --pantalla
if not os.path.exists(os.path.join(PROJECT, luzp_rel)):
    raise SystemExit(f"Falta {luzp_rel}: corre luz_desde_referencia.py cuadro.png --pantalla")
tex_guid_by_name["T_HumoLuzPantalla"] = guid("asset:" + luzp_rel)
grafo_y_materiales("tubo_humo", "SG_TuboHumo", {"_HebrasTex": tex_guid_by_name["T_HumoTubo"], "_LuzMapa": tex_guid_by_name["T_HumoLuzPantalla"]},
                   humo_scene.TUBO_MATERIALS)

# mallas (las importa el editor: Tools > Descenso al Infierno > VFX > Importar mallas de humo)
sabana_mesh.write_all(os.path.join(HERE, "out"))
ramas_mesh.write(os.path.join(HERE, "out"))
tubos_mesh.write(os.path.join(HERE, "out"))
