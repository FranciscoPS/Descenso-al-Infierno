# Medición del azar de los dados (DAI-39)

> Estado: medido el 1 de diciembre de 2026 con Unity 6000.3.5f2 en un Apple M4 Pro (editor, Play Mode en batch). Semilla base del informe: 20261201.
> Código: `Editor/DiceFairnessReport.cs` (la medición), `Scripts/Combat/FairDiceDeck.cs` (el mazo) y `Scripts/Combat/PhysicalDiceArena.cs` (el dado físico).

Los dados no estaban cargados. Ni la física ni los generadores muestran sesgo en 600 lanzamientos por tipo de dado. Lo que se sentía raro son las rachas normales del azar: un d6 repite la cara anterior una de cada seis veces y hace rachas de cuatro y cinco iguales. Los «dados justos» (un mazo de caras con freno a las repeticiones) bajan esa repetición a menos de la mitad, y el dado físico cae en la cara del mazo en todas las pruebas.

## La pregunta

Francisco, 30 de noviembre de 2026: «el randomness se siente muy raro a veces y sale puro uno o valores muy similares todo el tiempo». Antes de cambiar nada se decidió medir.

## Cómo se midió

La herramienta lanza dados en la misma bandeja física que usa el juego, fuera de la partida, y cuenta las caras. Tres cifras por fila:

- **χ² de uniformidad.** Resume cuánto se alejan las frecuencias de un reparto parejo. Por debajo del límite (11,07 para d6, 14,07 para d8, 16,92 para d10; p = 0,05) no hay indicio de sesgo.
- **% de «misma cara que la anterior».** En un dado sin memoria vale 100 ÷ lados: 16,7 % en d6, 12,5 % en d8, 10 % en d10.
- **Racha más larga** de la misma cara seguida.

Cada fila son 600 lanzamientos de un dado.

## Medición inicial: el juego como estaba

### Dados físicos

«TickCount» es la semilla que usaba cada lanzamiento (el reloj del sistema); «un generador» saca todas las semillas de un único generador por partida.

| Dado | Semilla | Veces que salió cada cara (1 → N) | χ² (límite) | % repite (esperado) | Racha más larga |
|---|---|---|---|---|---|
| d6 | TickCount | 99 · 96 · 106 · 93 · 108 · 98 | 1,70 (11,07) | 15,2 (16,7) | 5 |
| d6 | Un generador | 99 · 100 · 104 · 107 · 99 · 91 | 1,48 (11,07) | 17,2 (16,7) | 4 |
| d8 | TickCount | 79 · 68 · 83 · 70 · 71 · 80 · 71 · 78 | 2,93 (14,07) | 14,4 (12,5) | 5 |
| d8 | Un generador | 73 · 63 · 80 · 70 · 87 · 80 · 73 · 74 | 4,96 (14,07) | 11,7 (12,5) | 5 |
| d10 | TickCount | 52 · 76 · 52 · 61 · 55 · 72 · 46 · 53 · 69 · 64 | 14,93 (16,92) | 10,7 (10,0) | 3 |
| d10 | Un generador | 60 · 75 · 63 · 60 · 51 · 63 · 54 · 61 · 61 · 52 | 7,10 (16,92) | 9,0 (10,0) | 3 |

Las seis filas pasan. La más ajustada es el d10 con la semilla del reloj; con un generador queda holgada. Ningún lanzamiento se quedó sin resolver.

### Generadores (`SystemRandomSource`)

Los cuatro flujos del combate, pidiéndoles caras directamente:

| Flujo | d6: χ² · % repite · racha | d8: χ² · % repite · racha | d10: χ² · % repite · racha |
|---|---|---|---|
| Objetivos | 5,10 · 18,7 · 4 | 8,83 · 14,0 · 4 | 9,10 · 10,7 · 4 |
| Casillas | 3,56 · 17,5 · 4 | 3,60 · 13,7 · 4 | 2,10 · 11,0 · 4 |
| Dados automáticos | 2,84 · 17,0 · 4 | 7,33 · 13,2 · 5 | 4,40 · 9,7 · 3 |
| Recompensas | 6,26 · 17,4 · 5 | 8,56 · 12,5 · 3 | 12,40 · 9,8 · 4 |

Las doce filas pasan.

### Lectura

No hay sesgo que corregir, así que el lanzamiento (fuerza, giro, altura) no se toca. La repetición medida es la que le corresponde a un dado sin memoria, y eso es justo lo que se percibe como «sale lo mismo todo el tiempo»: en 20 tiradas de d6 lo esperable son tres repeticiones inmediatas.

## Qué se hizo

1. **Semillas.** Con `randomSeed = 0`, la partida toma una sola semilla de la entropía del sistema (`RandomNumberGenerator`) y de ella salen todos los flujos, incluido uno nuevo para los lanzamientos físicos. Ya nada se siembra con el reloj.
2. **Dados justos**, encendidos por defecto (`CombatController` → *Fair Dice* en el Inspector):
   - Un mazo por tipo de dado y por bando (héroes y Juez), con cada cara dos veces. Se saca sin reponer y se rellena al vaciarse.
   - Una cara igual a la última que salió de ese mazo pesa la mitad.
   - El Rebobinador y «volver a lanzar» sacan caras nuevas.
3. **El dado físico cae en la cara del mazo sin trucos.** Antes de mostrar la tirada se simula el mismo lanzamiento en una bandeja aparte y se mira en qué cara cae cada dado. Después se lanza de verdad con la misma semilla, con los **números** del dado girados por una simetría del sólido para que la cara del mazo quede donde cayó la otra. El cuerpo, la posición y el impulso son los mismos, así que la trayectoria es idéntica; nada se mueve ni se corrige después. Si alguna vez la segunda simulación no repite la primera, vale lo que diga la física y queda un aviso `[DadosJustos]` en el registro.

Apagado el interruptor, el juego decide con la física libre, como antes.

## ¿Repite la física una tirada?

De eso depende el punto 3. Misma semilla, dos bandejas seguidas, comparando todas las caras:

| Tirada | Repitió |
|---|---|
| 1d6 | 30 de 30 |
| 2d8 | 30 de 30 |
| 1d10 | 30 de 30 |
| 10d10 | 30 de 30 |

Simular antes cuesta, de media, 5,6 ms con un dado (118 pasos de física), 5,8 ms con 2d8 y 12,2 ms con 10d10 (máximo 16,4 ms). Ocurre una vez por tirada, justo antes de que aparezcan los dados.

## Medición final: dados justos encendidos

| Dado | Veces que salió cada cara (1 → N) | χ² (límite) | % repite (esperado sin mazo) | Racha más larga | Cayó en la cara del mazo |
|---|---|---|---|---|---|
| d6 | 100 · 100 · 100 · 100 · 100 · 100 | 0,00 (11,07) | 6,8 (16,7) | 3 | 600 de 600 |
| d8 | 75 · 75 · 75 · 74 · 76 · 75 · 75 · 75 | 0,03 (14,07) | 3,5 (12,5) | 3 | 600 de 600 |
| d10 | 60 · 60 · 60 · 60 · 60 · 60 · 60 · 60 · 60 · 60 | 0,00 (16,92) | 2,3 (10,0) | 3 | 600 de 600 |

Antes y después:

| Dado | % repite antes | % repite después | Racha más larga antes | Racha más larga después |
|---|---|---|---|---|
| d6 | 15,2 – 17,2 | 6,8 | 4 – 5 | 3 |
| d8 | 11,7 – 14,4 | 3,5 | 5 | 3 |
| d10 | 9,0 – 10,7 | 2,3 | 3 | 3 |

Sigue siendo posible una racha de tres: la última cara de un mazo y las dos copias del siguiente. Con el freno es rara.

## Efecto en las tiradas de varios dados

El mazo no solo quita rachas: sacar sin reponer hace que los dados de una misma tirada se parezcan menos entre sí, y eso recorta los extremos. Medido sin física, 20 000 tiradas por fila:

| Tirada | Origen | Suma media | Mínima | Máxima | % con todos los dados iguales |
|---|---|---|---|---|---|
| 2d8 (ataque del Juez) | Azar libre | 8,98 | 2 | 16 | 12,47 |
| 2d8 | Mazo | 9,00 | 2 | 16 | 3,70 |
| 3d8 (el Juez en «Veredicto final») | Azar libre | 13,48 | 3 | 24 | 1,56 |
| 3d8 | Mazo | 13,50 | 4 | 24 | 0,03 |
| 10d10 (Cañón de cristal) | Azar libre | 54,90 | 20 | 86 | — |
| 10d10 | Mazo | 55,00 | 34 | 76 | — |

La media no cambia. Cambia el reparto, y el caso que más lo nota es el Cañón de cristal:

| 10d10 | Falla (≤ 50) | 51–60 | 61–70 | 71–80 | 81–90 | > 90 |
|---|---|---|---|---|---|---|
| Azar libre | 31,61 % | 41,02 % | 23,25 % | 4,00 % | 0,14 % | 0,00 % |
| Mazo | 24,93 % | 54,56 % | 19,87 % | 0,64 % | 0,00 % | 0,00 % |

Con el mazo el cañón falla menos (de 32 % a 25 %) y casi nunca llega a los tramos altos: por encima de 70 pasa de 4,1 % a 0,6 %, y los dos tramos de más daño (más de 80 y más de 90), que ya eran rarísimos, dejan de verse. Con un mazo recién barajado la suma de diez dados no puede pasar de 80.

**Decisión pendiente de diseño:** si el cañón debe conservar sus golpes extremos, hay dos salidas sencillas: dejar el 10d10 fuera del mazo, o subir las copias por cara (más copias acercan el mazo al azar libre). Ambas son un cambio de datos o de una regla, no de la física.

## Límites de esta medición

- Seiscientos lanzamientos por fila detectan un sesgo grande, no uno fino.
- Son 18 filas con p = 0,05: por puro azar cabía esperar alrededor de una falsa alarma, y no hubo ninguna.
- La repetición exacta de una tirada se midió en una sola máquina y en el editor. PhysX solo la garantiza en la misma máquina con las mismas entradas, que es el caso del juego (las dos simulaciones corren seguidas en el mismo equipo). No se ha medido en Windows ni en un build de jugador.

## Cómo repetirla

En Unity, entrar en Play Mode y ejecutar **Tools → Descenso al Infierno → Medir azar de los dados**. Tarda alrededor de un minuto y deja las tablas completas en `Logs/DiceFairness/medicion.md` (no se versiona). Con Unity cerrado:

```bash
bash Tools/unity-editor.sh -batchmode -projectPath . \
  -executeMethod DescensoCartas3D.EditorTools.DiceFairnessReport.RunBatch -logFile -
```

Sin `-quit`: la herramienta entra en Play Mode y cierra el editor al terminar.
