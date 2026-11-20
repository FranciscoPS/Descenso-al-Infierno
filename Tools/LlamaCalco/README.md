# La llama de los braseros: estudio y prototipo

La llama de los braseros (`Shaders/VFX/LlamaPlana.shader`) es la "llama de papel recortado": el lenguaje del fuego
de *Castlevania: Belmont's Curse* (estudiado en sus capturas y tráilers oficiales de la ficha de Steam,
2026-11-19) con el movimiento del fuego 2D de @ducvu_fx (la referencia de Francisco del 2026-11-18). Esta carpeta
guarda el prototipo del shader y las herramientas con las que se estudiaron las referencias.

| Archivo | Qué hace |
|---|---|
| `proto_papel.py <salida.png> [param=valor]` | **Prototipo del shader actual** en numpy, con los mismos cálculos y valores por defecto: gota doblada por un flujo que sube (balanceo, gancho, onda en S), erosión con ruido facetado (lineal por triángulos: bordes de papel recortado), tres capas (jirones lejanos, capa de atrás rasgada, llama clara con rendijas), calor y núcleo, vetas, pavesas y resplandor. Dibuja doce cuadros a 24 fps y doce cada 0,25 s; con una salida que acaba en `_g.png`, tres cuadros grandes por paleta. |
| `calcar_video.py <video.mp4> <carpeta> [N=48]` | Estudio de @ducvu_fx: de una grabación de pantalla del Short, descarta cuadros repetidos, encuentra el ciclo de la animación y calca cada dibujo como polígono (OpenCV). Escribe `poses_llama.txt`, `calco_video.png` y `ciclo.png`. |
| `poses_llama.txt` | El ciclo calcado del vídeo (15 dibujos a ~13 por segundo). Sirvió para medir ritmo, proporciones y formas; el shader no lo lee. |
| `proto_calco.py`, `proto_viva.py` | Prototipos de intentos anteriores (el ciclo calcado reproducido tal cual y la "llama viva" de mordiscos y garra), descartados; quedan como registro. |

Requisitos: Python 3 con `numpy`, `pillow` y, para `calcar_video.py`, `opencv-python-headless`.

Para ver la llama real en movimiento sin entrar en Play: `EvidenceCapture` acepta
`-evidenceSecuencia Brasero_0,Brasero_Juez_Izq -evidenceCuadros 24 -evidenceFps 24` y renderiza esos cuadros
seguidos del primer plano de cada brasero (adelanta la global `_TiempoEvidencia`, que el shader suma a su tiempo).

Para ajustar la llama: cambiar los valores en el Inspector del material (`M_Cel_LlamaPlana_Cian_Mundo` y
`_Sangre_Mundo`); si se cambian los valores por defecto del shader, *Tools > Descenso al Infierno > VFX >
Restablecer los materiales de la llama de los braseros* los rehace en limpio (conserva su `.meta`).
