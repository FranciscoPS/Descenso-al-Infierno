# VfxGraphGen — generador de los Shader Graph de VFX

Scripts de Python (sin dependencia de Unity) que describen una sola vez los efectos de
`Assets/DescensoCartas3D/Shaders/VFX` y, a partir de esa descripción:

- **evalúan el grafo en numpy** con la misma matemática que genera Shader Graph 17.3
  (ruido gradiente con hash Tchou, Rotate About Axis, smoothstep, posterize, etc.) para previsualizar en PNG;
- **emiten los `.shadergraph`** (formato JSON multiobjeto de Shader Graph), los materiales `.mat`
  y la escena `VFX_Sample.unity` con sus `.meta`.

Archivos:

- `sgdsl.py`: el DSL. Tabla de nodos y slots, evaluador numpy y emisor del `.shadergraph`.
- `fx.py`: los grafos (`velo_humo`, `estela_cinta`, `cielo_rojo`, `niebla_verde`, `llama_verde`, `resplandor`, `chispas`, `silueta`).
- `humo_scene.py`: fuente única de la estación del humo rojo, con los valores de cada material y la posición, escala y rotación de cada cinta.
- `build_assets.py`: escribe todos los assets en una carpeta de staging (`python build_assets.py stage`).
- `preview3d.py` y `prev_humo.py`: previsualización 3D de las cintas sin Unity (`python prev_humo.py salida.png 10`).
- `place.py`: calcula posición, escala, rotación Z y `_Bend` de una cinta a partir de dos puntos de pantalla y dos ángulos.
- `probe.py`: imprime dónde cae en pantalla cada punto (a, c) de una cinta y el ángulo de sus hebras.
- `render.py`: previsualización 2D de un grafo.
- `validate_sg.py`: comprueba que todas las referencias internas de un `.shadergraph` resuelven.
- `gen_meshes.py`, `gen_textures.py`: la tira `CintaHumo.obj` y las texturas de fondo.
- `scene_header.yaml`, `model_meta_template.yaml`: cabeceras copiadas de assets existentes.

Cómo está hecho el humo rojo (`SG_VeloHumo`), de vértice a píxel:

1. Una tira plana (UV.x a lo largo, UV.y a lo ancho) se estrecha hacia la punta (`_WidthBase`, `_WidthTop`, `_WidthPow`, `_WidthNeck`).
2. Torsión: la sección gira alrededor del eje de la tira (`_TwistTurns` vueltas a lo largo, `_SpinSpeed` vueltas por segundo). La torsión recorre la tela y hace que se dé vuelta sobre sí misma.
3. Pañuelo: una onda lenta (`_WaveCount`, `_WaveSpeed`) mueve el eje hacia la cámara (`_WaveAmpZ`) y de lado (`_WaveAmpX`) y ahueca la tela (`_WaveCup`). La normal se inclina con la misma onda para que la luz y la cara trasera acompañen.
4. Trayectoria: sube recta, se dobla en arco (`_Bend`, `_BendStart`, `_BendEnd`), se inclina (`_Shear`) y una segunda curva (`_Bend2`) la saca de cuadro. La tela mide el doble de lo visible para que su final nunca se vea.
5. Dibujo: hebras casi paralelas a la tela (`_BandSkew`) que suben con el flujo (`_FlowSpeed`, frenado `_FlowPow`) como trazos de tono plano (`_ToneVar`, `_ToneScale`), con líneas claras, destello salmón, cara trasera, canto claro y borde rasgado.

Requisitos: Python 3 con `numpy` y `pillow` (`python3 -m venv venv && venv/bin/pip install numpy pillow`).

Los GUID de los assets se derivan de forma determinista del nombre, así que regenerar
no rompe las referencias de la escena ni de los materiales.
