# VfxGraphGen — generador de los Shader Graph de VFX

Scripts de Python (sin dependencia de Unity) que describen una sola vez los cinco efectos de
`Assets/DescensoCartas3D/Shaders/VFX` y a partir de esa descripción:

- **evalúan el grafo en numpy** con la misma matemática que genera Shader Graph 17.3
  (ruido gradiente con hash Tchou, rotate, tiling, smoothstep, posterize, etc.) para previsualizar en PNG;
- **emiten los `.shadergraph`** (formato JSON multiobjeto de Shader Graph), los materiales `.mat`
  y la escena `VFX_Sample.unity` con sus `.meta`.

Archivos:

- `sgdsl.py` — el DSL: tabla de nodos/slots, evaluador numpy y emisor del `.shadergraph`.
- `fx.py` — los cinco grafos: `humo_gris`, `humo_rojo`, `fuego_verde`, `halo`, `chispas`.
- `render.py` — previsualización: `python render.py humo_rojo salida.png --t 3 _Tiling=0.35,2.4`.
- `build_assets.py` — escribe todos los assets en una carpeta de staging: `python build_assets.py stage`.
- `validate_sg.py` — comprueba que todas las referencias internas de un `.shadergraph` resuelven.
- `scene_header.yaml` — cabecera de escena (ajustes de render/lightmaps) copiada de una escena existente.

Requisitos: Python 3 con `numpy` y `pillow` (`python3 -m venv venv && venv/bin/pip install numpy pillow`).

Los GUID de los assets se derivan de forma determinista del nombre, así que regenerar
no rompe las referencias de la escena ni de los materiales.
