# La llama de los braseros: estudio y prototipo

La llama de los braseros (`Shaders/VFX/LlamaPlana.shader`) es un diseño propio, procedimental y continuo
("llama viva"), hecho con lo aprendido el 2026-11-18 de las referencias que dio Francisco: el estilo cel de
Castlevania: Belmont's Curse, el fuego 2D de @ducvu_fx ("2D Game VFX Fire", Spine 2D) y los fundamentos de
animación de fuego. Esta carpeta guarda el prototipo del shader y las herramientas con las que se estudió la
referencia.

| Archivo | Qué hace |
|---|---|
| `proto_viva.py <salida.png> [param=valor]` | **Prototipo del shader final** en numpy, con los mismos parámetros y valores por defecto: espina que se inclina y se curva en gancho con ondas que suben, tubo con bultos que suben por cada costado, mordiscos que suben y crecen (picos por intersección dura), garra en la punta, lenguas que se desprenden, bandas cel con núcleo que parpadea y espinas de cuerpo. Dibuja doce cuadros seguidos a 12 fps y doce cada 0,3 s, para iterar sin Unity. |
| `calcar_video.py <video.mp4> <carpeta> [N=48]` | Estudio de la referencia: de una grabación de pantalla del Short, descarta cuadros repetidos, encuentra el ciclo de la animación y calca cada dibujo como polígono con el ápice seguido de un dibujo al siguiente (OpenCV). Escribe `poses_llama.txt`, `calco_video.png` y `ciclo.png`. |
| `poses_llama.txt` | El ciclo calcado del vídeo (15 dibujos a ~13 por segundo, 48 puntos cada uno, más sus trozos sueltos). Sirvió para medir ritmo, proporciones y formas; el shader final no lo lee. |
| `proto_calco.py poses_llama.txt <salida.png>` | Prototipo de la versión que reproducía ese ciclo tal cual (descartada: se veía a saltos). Queda como registro del estudio. |

Requisitos: Python 3 con `numpy`, `pillow` y, para `calcar_video.py`, `opencv-python-headless`.

Para ajustar la llama: cambiar los valores en el Inspector del material (`M_Cel_LlamaPlana_Cian_Mundo` y
`_Sangre_Mundo`); si se cambian los valores por defecto del shader, *Tools > Descenso al Infierno > VFX >
Restablecer los materiales de la llama de los braseros* los lleva a los materiales.
