# Estudio del lenguaje visual y de VFX de *Castlevania: Belmont's Curse*

Documento de trabajo de *Descenso al Infierno*. Resume qué hace que los efectos y las escenas del juego de referencia se vean como se ven, con medidas y reglas concretas, y cómo se tradujo cada regla a nuestro juego (atlas de formas `Editor/Arte/Vfx.cs`, shader `Descenso/VFX/CelParticula`, prefabs de `Prefabs/Vfx`, catálogo `VfxCatalogo` y entorno `Entorno_Abismo`).

## 1. Fuentes y método

- Capturas oficiales de Steam y de prensa (RPGFan) del juego final: 22 cuadros a 1920×1080 analizados a mano, cuadro a cuadro, midiendo colores, grosores y proporciones.
- Tráiler oficial *Bloody Tears* (IGN, Konami Press Start Showcase 2026) y el artículo de ArtStation que pasaste: solo se pudo leer la ficha del vídeo (título y autor); la página de ArtStation y la instalación de `ffmpeg` para extraer cuadros del tráiler fueron bloqueadas por los permisos del entorno, así que **el timing está estimado por las reglas de animación 2D que las capturas delatan** (estelas de varios cuadros, humo en escalones, erosión), no cronometrado.
- Nuestro propio desglose del humo (devlog *Stylized Smoke in Unity*): medición de siluetas, direcciones de hebra y paleta plana (#B7034D base, #D12654 facetas, #F35275 líneas, #EC6268 estelas). Confirma el principio central: **tonos planos, bordes nítidos, la forma quieta y el dibujo que fluye**.
- Referencia de entorno para el primer nivel: arte conceptual y arte final de la *Spatula Arena* (Teamfight Tactics): plataforma flotante, abismo de niebla teal, ruinas y rocas flotando, cadenas, ojos rojos.

## 2. El color: escenas monocromas y acentos complementarios

Cada escena de Belmont vive en **un solo matiz saturado** que lo tiñe todo (fondo, luz, humo), y usa uno o dos acentos complementarios pequeños que son precisamente los VFX y los puntos de interés:

| Escena | Matiz dominante (medido) | Acentos |
| --- | --- | --- |
| Catedral de vidrieras | Teal #1E6B66 muros, #2FD6A8 vidrieras | Oro de candelabros #E8B64A, rojo del enemigo #D6112A |
| Ciudad en llamas | Ámbar #F2A52C cielo, #FFF1B0 llamas | Negro de las siluetas, sangre #C4111F |
| Sala de sangre | Carmesí #B3122F → #E3182D | Hueso #EDE6D8, teal de la capa de Richter |
| Puente de engranajes | Rojo vino #8E1430 → #D9203E | Siluetas negras, oro del látigo |
| Observatorio | Violeta #4D2A6E / púrpura #7A3AA8 | Oro de los anillos, blanco de los destellos |

Reglas:

1. **La luz no es blanca**: el ambiente tiene el color de la escena y las sombras son el mismo matiz más oscuro y más saturado, nunca grises ni negras.
2. **El negro existe sólo como silueta de tinta** (arquitectura en primer plano, cuerpos quemados, murciélagos). No se usa en los efectos.
3. **Los VFX son los puntos más claros de la pantalla**: el núcleo de cualquier efecto es casi blanco (#FFF4D6 crema, #FFFFFF en los golpes), por encima de cualquier luz del escenario.
4. **Dos colores por efecto, tres tonos por forma**: un matiz principal y, como mucho, un complementario (fuego: amarillo + naranja; magia: salmón + violeta; hielo: celeste + azul profundo).

## 3. La forma: tres tonos planos y bordes duros (el "cel" de los VFX)

Los personajes y escenarios son 3D con sombreado de dos bandas y contorno; los efectos imitan exactamente ese lenguaje: ninguna forma tiene degradado. Cada forma se dibuja en **tres tonos** anidados:

| Capa | Qué es | Proporción del área | Color |
| --- | --- | --- | --- |
| Borde | La silueta completa | 100 % | El matiz oscurecido y saturado (fuego: #F0862B; magia: #4C1C8E; sangre: #6E0410) |
| Cuerpo | La forma menos un filete | 80–90 % | El matiz puro saturado (#FFCF4A, #A64BF0, #D3101B) |
| Núcleo | El corazón de la forma | 45–60 % | Casi blanco teñido (#FFF3B8, #F6E6FF, #FF8C8C) |

Medidas tomadas en las columnas de fuego de la ciudad en llamas: crema ≈ 50 % del área, amarillo ≈ 30 %, naranja ≈ 20 %. En el humo blanco: cuerpo blanco con la cara inferior en gris cálido (#BFB9B4), sin más tonos. En las salpicaduras de sangre: rojo plano con los bordes en granate.

Los bordes tienen antialias de un píxel y nada más. Las puntas de las llamas y de las estelas terminan en **dos o tres lenguas rotas**, no en una punta limpia.

**Traducción a Descenso:** cada celda del atlas `T_Vfx_Atlas` guarda un campo (R tono, G orden de erosión, B hebras, A distancia a la silueta) y el shader `Descenso/VFX/CelParticula` lo corta en tinta + sombra, cuerpo y núcleo con los cuatro colores del material de paleta (`M_Cel_Fuego`, `Arcano`, `Hierro`, `Luz`, `Sangre`, `Icor`, `Humo`...). Las puntas rotas, las lenguas laterales y las hebras claras están pintadas en la propia forma.

## 4. Las capas de un efecto

Un golpe en Belmont nunca es una forma: son entre cinco y ocho capas de distinta naturaleza, cada una con su propia vida. En orden de dibujo (de abajo arriba), medido en el choque de espadas del observatorio y en el espadazo del caballero rojo:

1. **Resplandor aditivo** amplio y tenue, del color del efecto (el único degradado permitido).
2. **Humo**: nubes de varios lóbulos, blancas o del color de la magia, que salen del punto de impacto, suben despacio y crecen.
3. **Forma principal**: la media luna del tajo, la bola, la columna; en tres tonos.
4. **Destello blanco**: estrella de 6–8 puntas *desiguales* (dos largas, el resto cortas), crema, de dos a cuatro cuadros.
5. **Líneas**: anillo fino (2–3 px), rayos rectos de chispa (6–10 líneas de longitud distinta), hebras finas claras dentro del humo y del fuego.
6. **Partículas de materia**: astillas, trozos de piedra o vidrio (polígonos de dos tonos), gotas, brasas; con gravedad y giro.
7. **Chispas rápidas**: guiones cortos alineados con su velocidad, amarillo-blanco, que mueren en 0.2 s.
8. **Número de daño** en serif fina crema, sin fondo, que sube y se desvanece.

**Traducción:** cada efecto es un prefab con un hijo `ParticleSystem` por capa, en este orden de dibujo: `Resplandor` (aditivo), `Humo` (celdas `Nube`, crecen y se rompen por lóbulos), la forma principal (`Tajo`, `Garra`, `Espada`, `Lenguas`, `Escudo`...), `Estrella` de color y `Estrella_Blanca`/`Fogonazo` encima, `Trozos` (esquirlas, cascotes, rombos con gravedad y giro), `Chispas` estiradas en la dirección de su vuelo y `Pavesas`. Quien recibe el golpe añade su propio prefab (`Vfx_Sangre_Heroe` o `Vfx_Icor_Juez`: rociado, gotas y manchas en la dirección del golpe) y los golpes fuertes levantan polvo y rajan la mesa (`Vfx_Onda_Polvo`, `Vfx_Grieta`). El número de daño es el prefab de UI `ValorFlotante`.

## 5. El timing: anticipación, golpe, sostén, erosión

Las capturas delatan animación por cuadros, no interpolación continua:

- **Anticipación (2–3 cuadros)**: antes del proyectil hay un *smear* (la forma estirada en la dirección del disparo) y un destello en la mano.
- **Golpe (1–2 cuadros)**: el destello blanco aparece ya a su tamaño máximo o lo supera (*overshoot*) y encoge: nunca crece desde cero.
- **Sostén (4–8 cuadros)**: la estrella y las líneas se mantienen casi quietas mientras las partículas salen.
- **Erosión (6–15 cuadros)**: las formas no se desvanecen con alfa: **se comen desde fuera**. El borde desaparece primero, luego el cuerpo, al final el núcleo; el humo se rompe en lóbulos. Por eso los efectos se ven "dibujados" hasta su último cuadro.
- **Cadencia**: los estallidos se leen a 12 dibujos por segundo; las estelas largas (látigo, tajo) sí son continuas.

**Traducción:** el alfa del color de la partícula no es opacidad sino vida: cada capa lleva una curva (*Color over Lifetime*) que la mantiene entera y luego la erosiona en el orden pintado en el canal G; el contorno hierve a 12 dibujos por segundo en el shader (`_Hervor`, `_FpsHervor`). Las estrellas nacen pasadas de tamaño y encogen (*Size over Lifetime*), el fogonazo blanco dura dos cuadros, los trazos se dibujan de un extremo a otro (`_Entrada`) y `VfxCel.Congelar` sostiene el cuadro del golpe un instante.

## 6. El movimiento: flujo y arrastre

- **Estelas con retraso**: las lenguas del proyectil se dibujan en posiciones anteriores de la trayectoria (muestreadas a 24 pasos por segundo), cada una más pequeña y más erosionada que la anterior. El arrastre dibuja la velocidad.
- **Líneas de velocidad**: una o dos `Streak` finas detrás de cualquier cosa rápida (astilla de hierro, estrella de luz).
- **Arcos, no rectas**: todo proyectil vuela en parábola y las gotas de sangre caen detrás del cometa.
- **Gravedad y giro**: trozos y gotas caen; el humo sube y se frena (arrastre alto).
- **Lo quieto no está muerto**: los halos de vela respiran (parpadeo de las lenguas), las cadenas se mecen, el fuego del borde ondula.

## 7. Catálogo de efectos observados

| Efecto | Qué se ve en Belmont | Cómo está hecho en Descenso |
| --- | --- | --- |
| Golpe físico | Estrella crema de puntas desiguales + rayos rectos + guiones de chispa; el enemigo parpadea blanco | `Vfx_Impacto_Hierro`: fogonazo y estrella blanca, tajo, esquirlas, chispas y polvo; la carta parpadea (`CombatantVisualFx`) |
| Tajo | Media luna gruesa en el centro y rota en las puntas; núcleo blanco, cuerpo salmón, borde violeta; hebras largas detrás | Celdas `Tajo` y `Garra` con un material de trazo (`M_Cel_Trazo_*`): se dibuja de la cola a la cabeza y se borra por detrás |
| Bola de fuego | Cabeza con corazón amarillo-crema, cola de 3–5 lenguas, brasas detrás | `Vfx_Proyectil_Fuego`: cometa a 12 dibujos por segundo, volutas y humo que se quedan en el mundo, y pavesas |
| Columna de fuego | 3 tonos planos, lenguas laterales, hebras claras, chispas que suben | Celdas `Lengua` (4 variantes) que suben y se erosionan dejando cuernos; braseros `Vfx_Llama_Cian` y `Vfx_Llama_Carmesi` |
| Humo | Nubes de 4–6 lóbulos, cara inferior en sombra, crecen y se rompen | Celdas `Nube`: lóbulos con luz arriba a la izquierda que mueren uno a uno |
| Sangre | Surtidores y salpicaduras rojas planas con borde granate; gotas en lágrima; charco | `Vfx_Sangre_Heroe` / `Vfx_Icor_Juez`: `Rociado`, `Gota` y `Mancha` en la dirección del golpe; charco en `Vfx_Muerte` |
| Magia | Rombo luminoso con halo; estelas con borde oscuro | Paleta `Arcano` (violeta, núcleo casi blanco) en impacto y proyectil del mago |
| Luz | Destellos de cuatro puntas, rayos, plumas | `Vfx_Impacto_Luz`, `Vfx_Curacion`: `Destello`, `Rayo`, `Pluma`, `Hoja`, `Cruz` |
| Veredicto del Juez | (propio) | `Vfx_Impacto_Sangre`: una espada carmesí cae y se clava, zarpazo, llamas rojas; `Vfx_Grieta` raja la mesa |
| Muerte | Siluetas quemadas, ceniza | `Vfx_Muerte`: dos brochazos de tinta tachan la carta sobre el charco, humo oscuro y ceniza |

## 8. El entorno del primer nivel: el abismo teal

Composición medida en la *Spatula Arena*:

- **Paleta**: niebla #1F6467 → #3FA8A3 en las zonas iluminadas, resplandor cian #5BE8DA, rocas #0C2628, piedra de la plataforma #4E6B46 / #2E4633, acento rojo #E63946 (ojos), oro pequeño.
- **Capas de profundidad**: plataforma (nítida, iluminada) → rocas negras que la enmarcan (abajo y a los lados) → ruinas y rocas flotantes a media distancia (más pálidas) → siluetas de ciudad al fondo casi del color de la niebla → niebla luminosa arriba.
- **Elementos**: cadenas de hierro que salen de la plataforma, trozos de roca flotando debajo y alrededor, luz cian que se filtra bajo los bordes rotos, pozo de niebla debajo, puntos de luz pequeños.

**Traducción (`Entorno_Abismo`)**: la plataforma es una isla propia (losa pintada con el sello, canto de sillería, raíz de roca con estalactitas, braseros de fuego de almas); alrededor, piezas 3D de caras planas con sillería y roca pintadas, sombreadas en tres bandas y con contorno de tinta en pantalla: torre rota, puente, columnata y rocas con cristales a la izquierda, puerta apuntada, muro y torre a la derecha, y más hondo la ciudad hundida ya del color de la bruma. El cielo es el pozo (`M_Cielo_Abismo`: degradado por dirección, bancos de niebla en tonos planos, rayos de borde duro); la niebla viva, las motas y los ojos rojos son partículas con el mismo atlas. El Juez (alfombra carmesí con la espada-balanza y dos braseros rojos) sigue siendo el único rojo de la mesa.

## 9. Reglas para cualquier efecto nuevo

1. Una sola llamada por forma, en tres tonos: cuerpo saturado, núcleo casi blanco, borde oscuro saturado. Sin degradados salvo un resplandor aditivo tenue debajo.
2. Mínimo cinco capas de naturaleza distinta para un golpe (humo, forma, destello, líneas, materia); dos para un acento (forma + chispas).
3. Nace grande o con *smear*, nunca creciendo desde cero; muere por erosión, nunca por fundido.
4. Cadencia de 12 dibujos por segundo en estallidos; estelas continuas muestreadas con retraso.
5. Cada forma significa algo del mundo: fuego quema, hierro astilla y chispea, luz destella, sangre salpica y gotea.
6. La paleta vive en el material (`M_Cel_*`) y la elección de prefab en el catálogo; el matiz de la escena manda y los efectos son lo más claro de la pantalla. Nada de anillos ni círculos como efecto principal.

## 10. El fuego en movimiento (tráilers oficiales, 2026-11-19)

- **Fuentes**: los cuatro tráilers de la ficha de Steam (app 4231820: *Bloody Tears*, *Release Date*, *Announcement*, *Gameplay & Commentary*), leídos a 1080p y 60 cuadros por segundo con OpenCV desde su emisión HLS, y las diez capturas oficiales a 1920×1080. Tramos estudiados cuadro a cuadro: la chimenea (*Bloody Tears*, 61–63 s), la fila de llamas del suelo (*Gameplay*, 32,6–33,8 s), las columnas de la ciudad en llamas (*Gameplay*, 72 s) y la fila de llamas de la catedral (captura 9).
- **Papel recortado**: rellenos planos y bordes de tramos rectos con esquinas afiladas, rasgados. Ningún borde de fuego es una curva suave ni un círculo.
- **Capas**: delante, la llama clara (crema o amarillo pálido) con el corazón casi blanco abajo y un brillo suave en la base, que es el único degradado. Detrás, una capa más grande en el color fuerte, más rota, que asoma en jirones por los costados de media altura para arriba. Rendijas altas y estrechas en la llama clara dejan ver la de atrás.
- **Vetas**: en las columnas grandes, líneas claras que suben por dentro, como hebras de una cinta de papel o tela.
- **Movimiento**: las formas suben y se rasgan sin parar. En la chimenea, las lenguas finas, como esquirlas de papel, cambian de dibujo de un cuadro a otro; las columnas grandes fluyen. Pavesas sueltas que suben.
- **Traducción**: `Descenso/VFX/LlamaPlana` (los braseros). Una gota doblada por un flujo que sube, erosionada con un ruido facetado, lineal por triángulos: sus curvas de nivel son rectas, así los bordes salen de papel recortado y el movimiento es continuo. Lleva tres capas (jirones lejanos, capa de atrás rasgada, llama clara con rendijas), calor suave desde la base, núcleo, vetas, pavesas en rombo y resplandor. Prototipo: `Tools/LlamaCalco/proto_papel.py`.
