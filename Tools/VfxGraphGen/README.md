# VfxGraphGen — generador de los Shader Graph de VFX

Scripts de Python (sin dependencia de Unity) que describen una sola vez los efectos de
`Assets/DescensoCartas3D/Shaders/VFX` y, a partir de esa descripción:

- **evalúan el grafo en numpy** con la misma matemática que genera Shader Graph 17.3
  (ruido gradiente con hash Tchou, Rotate About Axis, smoothstep, posterize, etc.) para previsualizar en PNG;
- **emiten los `.shadergraph`** (formato JSON multiobjeto de Shader Graph), los materiales `.mat`
  y la escena `VFX_Sample.unity` con sus `.meta`.

Archivos:

- `sgdsl.py`: el DSL. Tabla de nodos y slots, evaluador numpy y emisor del `.shadergraph`. Los ids internos de cada
  objeto del grafo son al azar, así que el `.shadergraph` cambia en cada build aunque el contenido sea el mismo.
- `fx.py`: los grafos (`velo_humo`, `estela_cinta`, `sabana_humo`, `cielo_rojo`, `niebla_verde`, `llama_verde`, `resplandor`, `chispas`, `silueta`).
- `humo_scene.py`: fuente única de la estación del humo rojo, con los valores de cada material y la posición, escala y rotación de cada cinta.
- `build_assets.py`: escribe todos los assets en una carpeta de staging (`python build_assets.py stage`).
- `unity_assets.py`: GUID deterministas y plantillas `.meta`/`.mat` que comparten `build_assets.py` y `build_sabana.py`.
- `sabana_mesh.py`, `gen_humo_hebras.py`, `build_sabana.py`: la sábana de humo calcada del juego (ver más abajo).
- `ramas_mesh.py`: prototipo de ramas torcidas fijas sobre la misma silueta (ver al final).
- `tubos_mesh.py`: prototipo de tubos torcidos 3D con transparencia (`SG_TuboHumo`, ver al final).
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

## Sábana de humo calcada del juego (`SG_SabanaHumo`)

Reemplaza al velo anterior (`Velo_Frente`, desactivado en la escena). Se calcó de la grabación
`Screen Recording 2026-10-25 at 7.10.48 p.m..mov` (cuadro 140), midiendo silueta, campo de orientación de las hebras,
paleta y movimiento. Lo que se aprendió de la referencia:

- **Forma de hoja**: todas las hebras nacen en un punto pellizcado abajo a la izquierda de la columna, se abren en abanico
  (la base en U es la hebra más baja), cruzan la columna en diagonal, se doblan a la derecha en el brazo y vuelven a
  juntarse en la punta de arriba a la derecha; el final del brazo es una "cortina" por la que las hebras suben.
- **Dibujo plano a mano alzada** (medido "desenrollando" la tela del juego a lo largo de las hebras): fondo #B7034D
  (≈53 % de la tela), tres tonos de faceta hasta #D12654 (20/15/9 %), líneas #F35275 finas y casi todas tenues.
  Las hebras ondulan juntas: su ángulo varía ~8° respecto del flujo local (ondas de 120-900 px); las líneas tiemblan,
  tienen quiebres en "Z", se bifurcan y se afinan; las facetas son largas, angostas, de bordes dentados y puntas curvas.
  La columna tiene más hebras finas que el brazo. Estelas color salmón (#EC6268) cruzan delante.
- **Luz (volumen)**: hay franjas claras y oscuras a gran escala (pliegues) que en el juego quedan fijas en la tela y
  cambian despacio (correlación 0,91 → 0,68 en 6 s) mientras el dibujo fluye a través de ellas.
- **Contorno y movimiento**: borde liso con ondulación suave y canto claro fino; el borde se mueve ~0,2 % del ancho de
  pantalla por segundo (aleteo de toda la tela) y el dibujo corre a lo largo de las hebras (~1 % del ancho por segundo).

Piezas:

- `sabana_mesh.py`: bordes medidos (píxeles del cuadro) → malla "loft" en el plano z=40 con cuatro juegos de UV
  (uv0 = s/v de las hebras, uv1 = t/ancho, uv2 = dirección transversal, uv3 = distancias a la punta y a la fuente).
  También las estelas y lenguas (`ESTELAS`). Con `python sabana_mesh.py carpeta preview.jpg referencia.png` dibuja la malla
  sobre la referencia.
- `gen_humo_hebras.py`: textura de datos `T_HumoHebras` (4096 × 1024, se repite a lo largo), dibujada como ilustración
  vectorial con sobremuestreo: un campo de ondas periódico hace ondular todas las hebras juntas; encima, facetas (R),
  líneas a mano alzada en manojos (G) y destellos (B). R guarda `(nivel + fracción) / 4` para que el mapa de luz pueda
  subir o bajar facetas enteras de tono.
- `luz_desde_referencia.py`: mide una sola vez la luz a gran escala del cuadro de referencia (suavizado ~35 px, sin
  copiar el dibujo) y escribe `T_HumoLuz.png` en el proyecto. Es un PNG editable: blanco = pliegue iluminado,
  gris 50 % = neutro, negro = sombra (X = t de la fuente a la punta, Y = v).
- `fx.py` → `sabana_humo()`: el grafo. Grupos: 1) vértices (onda hacia la punta y aleteo de toda la tela),
  2) hebras (la textura corre; el mapa de luz suma niveles de tono con un Floor filtrado por DDXY, nítido de cerca y sin
  sesgo donde los mipmaps mezclan tonos; segunda capa de líneas solo en la columna), 3) contorno (ondas grandes, rasgado y
  dientes con ruidos centrados que cambian con el tiempo; canto claro a trozos; lenguas opcionales en la punta).
- `humo_scene.py` → `SABANA_*`: valores de los materiales `M_VFX_Sabana`, `M_VFX_Estela_Salmon`, `M_VFX_Lengua` y la cola
  de dibujo (estelas detrás 2989, sábana 2990, estelas delante 2991, ciudad 3000).
- `build_sabana.py`: escribe directo en el proyecto textura, grafo, materiales y `out/*.json` **sin tocar la escena**.
  Luego en Unity: *Tools → Descenso al Infierno → VFX → Importar mallas de humo* (`SabanaHumoMeshImporter.cs`) crea o
  actualiza los `.asset` de malla en `Assets/DescensoCartas3D/3D Models`.

Ojo: volver a correr `build_sabana.py` reescribe los materiales con los valores de `humo_scene.py`; si se ajustan en el
inspector, copiar los valores nuevos a `humo_scene.py` antes.

### Prototipo: ramas torcidas fijas (`ramas_mesh.py`, estación `VFX_1b_HumoRamas`, Display 4)

Prueba de la idea "el humo es un tronco de ramas torcidas fijas y el dibujo sube por ellas" (como los tornados hechos con
mallas: la malla ya viene torcida y solo corre la textura). Dos variantes sobre la silueta aprobada, con el mismo shader:
`Ramas_Humo` (tres ramas trenzadas) y `Trenza_Humo` (dos hojas anchas que se cruzan; activa por defecto). Cada rama es un
medio tubo achatado en coordenadas (t, v) de la sábana, con su luz de tubo (`T_HumoLuzRama`) y su velocidad de flujo; la
profundidad la da el orden de los triángulos (cámara fija). Para eso `SG_SabanaHumo` lee dos canales más: `uv0.z` (desvío
del v de la textura respecto del v de los bordes) y `uv0.w` (multiplicador de flujo); en la sábana valen 0 y 1.
Medido contra el cuadro de referencia: misma silueta y color; ángulo de hebras igual que la sábana con la trenza y peor
con las tres ramas. En esa toma el juego muestra una sola hoja en abanico con la tira trasera en el borde derecho, no una
trenza.

### Prototipo: tubos torcidos 3D (`tubos_mesh.py`, `SG_TuboHumo`, estación `VFX_1c_HumoTubos`)

Malla 3D de cuatro tubos trenzados fijos alrededor de un eje que sube por la columna, dobla y sigue el brazo hasta la
punta; el medio ancho del tronco es el círculo más grande que cabe en la silueta aprobada (y no pasa de 0,8 del radio de
la curva, para que los tubos no se doblen sobre sí mismos). Profundidad real con la proyección conservada (x, y escalados
con la distancia a la cámara), triángulos ordenados de atrás hacia adelante y solo caras de adelante: la opacidad
(`_Opacidad`) deja ver los tubos de atrás. `SG_TuboHumo` corre el dibujo por cada tubo (`T_HumoTubo` se repite también
alrededor), ilumina en niveles de tono (`_LuzX/Y/Z`, `_LuzFuerza`, `_LuzBase`) y recorta el contorno donde el tubo deja
de mirar a la cámara, con el canto claro de la sábana.

Volumen (Francisco: "se ve fino en lugar de grande y masivo"; mirado con los niveles de tono pintados en colores falsos):
con la luz de cada tubo quedaba una franja clara repetida por tubo y bandas anchas de tono intermedio, y el dibujo se
apretaba en los costados de cada tubo (pelo fino). Ahora:

- La luz mezcla la normal del tubo con la del tronco (`_LuzTronco`): todo el haz se ilumina como un solo volumen. Le suma
  el mapa de luz de pantalla medido en el juego (`_LuzMapa` = `T_HumoLuzPantalla`, de
  `luz_desde_referencia.py cuadro.png --pantalla`; uv2.zw = posición en el cuadro de referencia, válida porque la cámara
  es fija) y le resta la sombra de contacto de los tubos de adelante (`_SombraFuerza`).
- Ese campo se corta en dos tonos (`_LuzEscalonado`, `_LuzEscalon`, `_LuzCorte`, `_LuzSuavidad`): el lado iluminado deja
  el dibujo como está (el fondo no sube; las manchas claras son las facetas, como en la trenza) y el lado en sombra baja
  las facetas un nivel. El borde entre los dos, al cruzar las facetas, toma forma de llama.
- El dibujo se reparte como en un medio tubo achatado (`_Aplanado`, uv1.z; `TUBOS_REDONDEZ` = 0,45, la redondez de la
  trenza) y la textura da la vuelta al tubo en ~256 px de dibujo: facetas 1,3-1,6 veces más grandes que en la sábana.
- Líneas extra como en la sábana: pocas en la columna y muchas en el brazo (`_LineasColumna`, `_LineasBrazo`).

Ojo con dos trampas de Unity:

- El target Built-in de Shader Graph no lee uv4. La normal del tronco y la sombra de contacto viajan en el color de
  vértice (RGB = normal × 0,5 + 0,5, A = sombra).
- Si cambia el formato de vértice de una malla ya importada, la malla que queda en memoria puede no dibujarse con este
  shader hasta recargarla desde disco. *Importar mallas de humo* ya la recarga.

### Ver las estaciones: `Selector_VFX` (`VfxSampleCameraSwitcher.cs`)

En Play, las teclas 1-5 cambian la cámara del Display 1: 1 trenza (humo nuevo), 2 sábana (humo anterior), 3 agua (niebla
verde), 4 linterna (llama verde), 5 tubos torcidos. H oculta la ayuda.

### Medir contra el juego

El cuadro de referencia viene de un video: para comparar, las capturas de Unity se desenfocan (sigma 0,9) y se comprimen
(JPEG 80), que es lo que iguala su nitidez. La grabación 7.10.48 tiene cortes (cuadros 123, 232, 263) y la cámara panea
desde el cuadro ~155: el movimiento se mide en los cuadros 123-155. Medido así (octubre 2026): el dibujo corre a 2,8 % del
ancho por segundo a lo largo de las hebras (de ahí `_Velocidad` = 0,029); el brazo tiene más líneas finas que la columna
(`_LineasBrazo`); las estelas cuentan como líneas si no se separan por grosor.

Requisitos: Python 3 con `numpy` y `pillow` (`python3 -m venv venv && venv/bin/pip install numpy pillow`).

Los GUID de los assets se derivan de forma determinista del nombre, así que regenerar
no rompe las referencias de la escena ni de los materiales.
