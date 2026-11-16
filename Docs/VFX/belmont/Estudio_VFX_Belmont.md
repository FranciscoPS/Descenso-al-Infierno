# Estudio del lenguaje visual y de VFX de *Castlevania: Belmont's Curse*

Documento de trabajo de *Descenso al Infierno*. Resume qué hace que los efectos y las escenas del juego de referencia se vean como se ven, con medidas y reglas concretas, y cómo se tradujo cada regla a nuestro sistema (`CombatFeedbackVfx`, `CombatVfxLibrary`, `Resources/Vfx/UIVfxCel.shader`, `BelmontStyleBuilder`).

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

**Traducción a Descenso:** los sellos de campo (`Blob`, `Tongue`, `Cloud`, `Spike`, `Crescent`, `Chunk`, `Drop`, `Streak`, `Splat`) guardan una distancia normalizada en el alfa y el shader `Descenso/UI/VfxCel` la corta en tres bandas (0.10 / 0.36 / 0.64, que caen al 95 / 80 / 60 % de la forma). El color del vértice es el **cuerpo**; el núcleo se deriva hacia blanco (82 %) y el borde es el cuerpo al cuadrado y oscurecido (72 %), de modo que una sola llamada dibuja la forma completa en tres tonos coherentes.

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

**Traducción:** `DrawBurst` dibuja las capas 4 y 5 (destello, estrella doble crema/color, anillo, rayos) con paso de 12 cuadros por segundo; `ImpactActor` añade el humo (`Cloud`), la materia según el **sabor** del ataque (`Tongue` + brasas para fuego, `Chunk` + chispas + `Streak` para hierro, motas `Blob` + `Spike` para luz, `Drop` para sangre) y la sangre del que recibe (`Splat` + `Drop`, icor oscuro si es el Juez). El orden de capas está fijado en `EnsureView`: humo y sangre debajo, sellos cel encima, destellos blancos encima de todo, resplandores aditivos al final.

## 5. El timing: anticipación, golpe, sostén, erosión

Las capturas delatan animación por cuadros, no interpolación continua:

- **Anticipación (2–3 cuadros)**: antes del proyectil hay un *smear* (la forma estirada en la dirección del disparo) y un destello en la mano.
- **Golpe (1–2 cuadros)**: el destello blanco aparece ya a su tamaño máximo o lo supera (*overshoot*) y encoge: nunca crece desde cero.
- **Sostén (4–8 cuadros)**: la estrella y las líneas se mantienen casi quietas mientras las partículas salen.
- **Erosión (6–15 cuadros)**: las formas no se desvanecen con alfa: **se comen desde fuera**. El borde desaparece primero, luego el cuerpo, al final el núcleo; el humo se rompe en lóbulos. Por eso los efectos se ven "dibujados" hasta su último cuadro.
- **Cadencia**: los estallidos se leen a 12 dibujos por segundo; las estelas largas (látigo, tajo) sí son continuas.

**Traducción:** `Step(t)` cuantiza el tiempo del estallido a 12 fps; el *smear* y el destello de lanzamiento viven 0.16 s; el alfa del vértice en el shader cel **no** es opacidad sino vida: al bajar sube el corte y la forma se erosiona (`_ErodeRange`). Las partículas de campo reservan la primera parte de su vida enteras (`Erode(particle, life, reserva)`) y se erosionan al final.

## 6. El movimiento: flujo y arrastre

- **Estelas con retraso**: las lenguas del proyectil se dibujan en posiciones anteriores de la trayectoria (muestreadas a 24 pasos por segundo), cada una más pequeña y más erosionada que la anterior. El arrastre dibuja la velocidad.
- **Líneas de velocidad**: una o dos `Streak` finas detrás de cualquier cosa rápida (astilla de hierro, estrella de luz).
- **Arcos, no rectas**: todo proyectil vuela en parábola y las gotas de sangre caen detrás del cometa.
- **Gravedad y giro**: trozos y gotas caen; el humo sube y se frena (arrastre alto).
- **Lo quieto no está muerto**: los halos de vela respiran (parpadeo de las lenguas), las cadenas se mecen, el fuego del borde ondula.

## 7. Catálogo de efectos observados

| Efecto | Qué se ve en Belmont | Cómo está hecho en Descenso |
| --- | --- | --- |
| Golpe físico | Estrella crema de puntas desiguales + anillo fino + 6–8 rayos rectos + guiones de chispa; el enemigo parpadea blanco | `DrawBurst` + flash de la carta a media fuerza en el Juez |
| Tajo | Media luna gruesa en el centro y rota en las puntas; núcleo blanco, cuerpo salmón, borde violeta; tres hebras rojas largas detrás | `Crescent` (sello de campo) y `Streak`; se usa en el hierro |
| Bola de fuego | Cabeza naranja con corazón amarillo-crema, cola de 3–5 lenguas, brasas detrás | `ProjectileActor` sabor fuego: `Blob` + 7 `Tongue` de la estela + brasas `Blob` + resplandor |
| Columna de fuego | 3 tonos planos, lenguas laterales, hebras claras, chispas que suben, ceniza negra | `FuegoPlano` (3D) para el entorno; `Tongue` en UI |
| Humo | Nubes blancas de 4–6 lóbulos, cara inferior gris, crecen y se rompen | `Cloud` con erosión y crecimiento |
| Sangre | Surtidores y salpicaduras rojas planas con borde granate; gotas en lágrima; charco | `Splat` + `Drop` + charco `Splat` creciente en la muerte |
| Magia violeta | Rombo luminoso con halo; estelas violetas con borde púrpura | Sabor fuego arcano (violeta) con núcleo casi blanco |
| Látigo | Línea dorada con núcleo blanco y halo; anillo en el punto de anclaje | Anillos finos `Circle`, `Streak` dorado |
| Halo de vela | Disco translúcido dorado + anillo fino + llamas de 3 tonos | `AuraActor` |
| Orbe de fuego | Anillos concéntricos crema/rojo con núcleo oscuro | `ChargeActor` (anillos que colapsan + núcleo) |

## 8. El entorno del primer nivel: el abismo teal

Composición medida en la *Spatula Arena*:

- **Paleta**: niebla #1F6467 → #3FA8A3 en las zonas iluminadas, resplandor cian #5BE8DA, rocas #0C2628, piedra de la plataforma #4E6B46 / #2E4633, acento rojo #E63946 (ojos), oro pequeño.
- **Capas de profundidad**: plataforma (nítida, iluminada) → rocas negras que la enmarcan (abajo y a los lados) → ruinas y rocas flotantes a media distancia (más pálidas) → siluetas de ciudad al fondo casi del color de la niebla → niebla luminosa arriba.
- **Elementos**: cadenas de hierro que salen de la plataforma, trozos de roca flotando debajo y alrededor, luz cian que se filtra bajo los bordes rotos, pozo de niebla debajo, puntos de luz pequeños.

**Traducción (`BuildAbyss`)**: suelo oscuro con grietas cian que se ahoga en la niebla (`Abismo.shader`), mar de niebla en tres sábanas planas del estudio de niebla verde, anillos de siluetas (rocas cerca, ruinas lejos) con tinte por anillo para la perspectiva atmosférica, doce rocas flotantes generadas (icosfera deformada, sombreado plano, canto cian), tres cadenas de eslabones toroidales, resplandores cian bajo la plataforma y bruma lejana, fuegos fatuos cian en el borde cercano, motas y cuatro pares de ojos rojos. Mesa en piedra verde oliva con sombras teal; el Juez sigue siendo lo único rojo de la mesa, como los ojos de la referencia.

## 9. Reglas para cualquier efecto nuevo

1. Una sola llamada por forma, en tres tonos: cuerpo saturado, núcleo casi blanco, borde oscuro saturado. Sin degradados salvo un resplandor aditivo tenue debajo.
2. Mínimo cinco capas de naturaleza distinta para un golpe (humo, forma, destello, líneas, materia); dos para un acento (forma + chispas).
3. Nace grande o con *smear*, nunca creciendo desde cero; muere por erosión, nunca por fundido.
4. Cadencia de 12 dibujos por segundo en estallidos; estelas continuas muestreadas con retraso.
5. Cada forma significa algo del mundo: fuego quema, hierro astilla y chispea, luz destella, sangre salpica y gotea.
6. Colores y fuentes siempre desde `CombatUITheme` y las paletas de `VfxFlavor`; el matiz de la escena manda, los efectos son lo más claro.
