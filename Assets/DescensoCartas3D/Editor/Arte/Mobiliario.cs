// Mobiliario: las piezas pintadas que van sobre la losa. La casilla (hueco tallado con cantoneras de oro y un
// glifo cuya incrustación brilla con el color que le dé el juego) y el altar del Juez (alfombra carmesí con cenefa
// de oro y el emblema de la espada-balanza).
using System;

namespace DescensoCartas3D.Arte
{
    public static class Mobiliario
    {
        private static readonly V2 Luz = new V2(-0.62f, 0.78f);

        // ------------------------------------------------------------------ casilla
        /// <summary>RGB = piedra y oro pintados; A = máscara de la incrustación que brilla (marco fino y glifo).</summary>
        public static Lienzo Casilla(int size)
        {
            var lienzo = new Lienzo(size, size);
            float px = 1f / size;
            lienzo.Paint((u, v) =>
            {
                V2 p = new V2(u - 0.5f, v - 0.5f);          // [-0.5, 0.5]
                V2 w = Trazo.Pulso(p * 6f, 0.02f) / 6f;
                float outer = Sdf.RoundBox(w, new V2(0f, 0f), new V2(0.5f, 0.5f), 0.06f);
                float lip = Sdf.RoundBox(w, new V2(0f, 0f), new V2(0.42f, 0.42f), 0.05f);
                float panel = Sdf.RoundBox(w, new V2(0f, 0f), new V2(0.385f, 0.385f), 0.04f);

                // Labio de piedra alzado alrededor del hueco.
                float mottle = Ruido.Fbm(p * 5f, 3, 7);
                Col colour = Trazo.Tono(Paleta.PiedraBorde, mottle);
                float ink = 0f, glow = 0f, light = 0f, shade = 0f;

                if (lip > 0f)
                {
                    // Luz en los flancos que miran a la luz, sombra en los opuestos.
                    V2 n = Normal(w, 0.42f);
                    float facing = V2.Dot(n, Luz);
                    float band = M.Sat(1f - M.Abs(lip - 0.04f) / 0.03f);
                    if (facing > 0.1f) light = band * 0.8f; else if (facing < -0.1f) shade = band * 0.6f;
                }
                else
                {
                    // Fondo del hueco: piedra oscura con una retícula de rombos apenas marcada.
                    colour = Col.Lerp(Paleta.PiedraHueco, Paleta.PiedraBorde[2], 0.35f + 0.25f * Ruido.Fbm(p * 4f, 3, 19));
                    V2 q = new V2(p.x + p.y, p.x - p.y) * 5.5f;
                    float lattice = M.Min(M.Abs(M.Frac(q.x) - 0.5f), M.Abs(M.Frac(q.y) - 0.5f)) / 5.5f;
                    ink = M.Max(ink, Trazo.Linea(lattice, 0.006f, px, p * 4f) * 0.35f);
                    // Sombra proyectada por el labio en el lado de la luz (el hueco está hundido).
                    V2 n = Normal(w, 0.42f);
                    float cast = M.Sat(1f - (-lip) / 0.05f);
                    if (V2.Dot(n, Luz) > 0.1f) shade = M.Max(shade, cast * 0.75f);
                    else if (V2.Dot(n, Luz) < -0.1f) light = M.Max(light, cast * 0.25f);
                }

                ink = M.Max(ink, Trazo.Linea(lip, 0.016f, px, p * 4f));
                ink = M.Max(ink, Trazo.Linea(outer + 0.006f, 0.02f, px, p * 4f));

                // Marco fino incrustado dentro del hueco.
                float frame = M.Abs(panel + 0.035f);
                glow = M.Max(glow, Trazo.Linea(frame, 0.012f, px, p, 0f));
                ink = M.Max(ink, Trazo.Linea(frame, 0.024f, px, p * 4f) * 0.8f);

                // Cantoneras de oro: una L en cada esquina con un rombo en el vértice.
                V2 a = new V2(M.Abs(w.x), M.Abs(w.y));
                V2 corner = new V2(0.335f, 0.335f);
                float armX = Sdf.Box(a, new V2(corner.x - 0.06f, corner.y), new V2(0.075f, 0.014f));
                float armY = Sdf.Box(a, new V2(corner.x, corner.y - 0.06f), new V2(0.014f, 0.075f));
                float bracket = M.Min(armX, armY);
                float gem = M.Abs(a.x - corner.x) + M.Abs(a.y - corner.y) - 0.034f;
                float gold = M.Min(bracket, gem);
                float goldCover = Trazo.Relleno(gold, px);
                Col goldColour = V2.Dot(new V2(M.Sign(w.x), M.Sign(w.y)), Luz) > 0f ? Paleta.OroClaro : Paleta.Oro;
                if (gem < -0.012f) goldColour = Paleta.OroOscuro;

                // Glifo central: rombo con cuatro marcas, la señal de "aquí va un pecador".
                float diamond = M.Abs(w.x) + M.Abs(w.y) - 0.115f;
                float diamondInner = M.Abs(w.x) + M.Abs(w.y) - 0.06f;
                float ring = M.Abs(diamond);
                float tick = 1e9f;
                for (int i = 0; i < 4; i++)
                {
                    V2 dir = V2.Polar(i * M.Pi * 0.5f);
                    tick = M.Min(tick, Sdf.Segment(w, dir * 0.165f, dir * 0.225f));
                }
                float glyph = M.Min(ring, M.Min(tick, M.Abs(diamondInner)));
                glow = M.Max(glow, Trazo.Linea(glyph, 0.014f, px, p, 0f));
                glow = M.Max(glow, Trazo.Relleno(diamondInner + 0.03f, px) * 0.8f);
                ink = M.Max(ink, Trazo.Linea(glyph, 0.03f, px, p * 4f) * 0.9f);

                colour = Col.Lerp(colour, Paleta.PiedraLuz, light * 0.6f);
                colour = Col.Lerp(colour, Paleta.Tinta, shade * 0.6f);
                colour = Col.Lerp(colour, Paleta.Tinta, ink);
                // La incrustación apagada se ve como esmalte oscuro; el shader la enciende.
                colour = Col.Lerp(colour, Col.Lerp(Paleta.PiedraHueco, Paleta.Cian, 0.3f), glow * 0.8f);
                colour = Col.Lerp(colour, goldColour, goldCover);
                colour = Col.Lerp(colour, Paleta.Tinta, Trazo.Linea(gold, 0.012f, px, p * 4f));
                return colour.WithAlpha(glow);
            });
            return lienzo;
        }

        /// <summary>Normal aproximada de un cuadrado redondeado de semilado <paramref name="half"/> en el punto p.</summary>
        private static V2 Normal(V2 p, float half)
        {
            float dx = M.Abs(p.x) - half, dy = M.Abs(p.y) - half;
            return dx > dy ? new V2(M.Sign(p.x), 0f) : new V2(0f, M.Sign(p.y));
        }

        // -------------------------------------------------------------------- altar
        /// <summary>
        /// Tapa del altar del Juez (proporción 1.6 × 2.2). RGB = alfombra carmesí, cenefa y emblema; A = máscara de
        /// lo que arde cuando el Juez actúa (emblema y filetes).
        /// </summary>
        public static Lienzo Altar(int width, int height)
        {
            var lienzo = new Lienzo(width, height);
            const float aspect = 2.2f / 1.6f;
            float px = 1.6f / width;
            lienzo.Paint((u, v) =>
            {
                // Unidades de mundo: x en [-0.8, 0.8], y en [-1.1, 1.1] (y = lejos de la cámara).
                V2 p = new V2((u - 0.5f) * 1.6f, (v - 0.5f) * 1.6f * aspect);
                V2 w = Trazo.Pulso(p * 3f, 0.012f) / 3f;
                float ink = 0f, glow = 0f;

                float slab = Sdf.Box(w, new V2(0f, 0f), new V2(0.8f, 1.1f));
                float carpet = Sdf.Box(w, new V2(0f, 0f), new V2(0.70f, 1.0f));
                float field = Sdf.Box(w, new V2(0f, 0f), new V2(0.57f, 0.87f));

                // Piedra del canto.
                Col colour = Trazo.Tono(Paleta.PiedraBorde, Ruido.Fbm(p * 3f, 3, 5));
                if (carpet < 0f)
                {
                    // Alfombra: carmesí con damasco de rombos en dos tonos y pliegues largos.
                    V2 q = new V2(p.x + p.y, p.x - p.y) * 3.2f;
                    float cellX = M.Frac(q.x) - 0.5f, cellY = M.Frac(q.y) - 0.5f;
                    float damask = M.Abs(cellX) + M.Abs(cellY) - 0.33f;
                    colour = damask < 0f ? Col.Lerp(Paleta.Carmesi, Paleta.CarmesiOscuro, 0.35f) : Paleta.Carmesi;
                    float fold = Ruido.Fbm(new V2(p.x * 3.5f, p.y * 0.5f), 3, 17);
                    if (fold > 0.62f) colour = Col.Lerp(colour, Paleta.CarmesiOscuro, 0.5f);
                    else if (fold < 0.36f) colour = Col.Lerp(colour, Paleta.CarmesiClaro, 0.22f);
                    ink = M.Max(ink, Trazo.Linea(M.Abs(damask) , 0.006f, px, p * 3f) * 0.25f);
                }
                if (field > 0f && carpet < 0f)
                {
                    // Cenefa: banda de oro viejo con una greca de triángulos y dos filetes.
                    colour = Col.Lerp(Paleta.OroOscuro, Paleta.Oro, 0.35f);
                    float along = M.Abs(M.Abs(w.x) - 0.635f) < M.Abs(M.Abs(w.y) - 0.935f) ? w.y : w.x;
                    float across = M.Min(M.Abs(M.Abs(w.x) - 0.635f), M.Abs(M.Abs(w.y) - 0.935f));
                    float tooth = M.Abs(M.Frac(along * 9f) - 0.5f) * 2f;            // 0 en el centro del diente
                    if (across < 0.045f * (1f - tooth)) colour = Paleta.OroClaro;
                    ink = M.Max(ink, Trazo.Linea(across - 0.045f * (1f - tooth), 0.008f, px, p * 3f) * 0.8f);
                    glow = M.Max(glow, Trazo.Linea(field - 0.012f, 0.012f, px, p, 0f) * 0.6f);
                }
                ink = M.Max(ink, Trazo.Linea(carpet, 0.02f, px, p * 3f));
                ink = M.Max(ink, Trazo.Linea(field, 0.016f, px, p * 3f));
                ink = M.Max(ink, Trazo.Linea(slab + 0.012f, 0.03f, px, p * 3f));

                // Flecos en los dos extremos cortos de la alfombra.
                if (M.Abs(w.y) > 1.0f && M.Abs(w.y) < 1.075f && M.Abs(w.x) < 0.7f)
                {
                    float fringe = M.Abs(M.Frac(w.x * 16f) - 0.5f);
                    float tip = (M.Abs(w.y) - 1.0f) / 0.075f;
                    if (fringe < 0.32f * (1f - tip)) colour = Paleta.Oro;
                    ink = M.Max(ink, Trazo.Linea((fringe - 0.32f * (1f - tip)) / 16f, 0.008f, px, p * 3f) * 0.7f);
                }

                // Emblema: la espada-balanza dentro de un rombo.
                if (field < 0f)
                {
                    float emblem = Emblema(w, out float highlight);
                    float frame = M.Abs(M.Abs(w.x) * 1.25f + M.Abs(w.y) - 0.72f);
                    float frameCover = Trazo.Linea(frame, 0.026f, px, p * 3f, 0.2f);
                    colour = Col.Lerp(colour, Paleta.Oro, frameCover);
                    glow = M.Max(glow, frameCover * 0.7f);
                    ink = M.Max(ink, Trazo.Linea(frame - 0.02f, 0.008f, px, p * 3f) * 0.8f);

                    float cover = Trazo.Relleno(emblem, px);
                    Col metal = highlight > 0f ? Paleta.OroClaro : Paleta.Oro;
                    colour = Col.Lerp(colour, metal, cover);
                    glow = M.Max(glow, cover);
                    ink = M.Max(ink, Trazo.Linea(emblem, 0.014f, px, p * 3f));

                    // Tachones en las cuatro esquinas del campo.
                    V2 a = new V2(M.Abs(w.x), M.Abs(w.y));
                    float stud = M.Abs(a.x - 0.47f) + M.Abs(a.y - 0.77f) - 0.045f;
                    colour = Col.Lerp(colour, Paleta.OroClaro, Trazo.Relleno(stud, px));
                    ink = M.Max(ink, Trazo.Linea(stud, 0.01f, px, p * 3f));
                }

                colour = Col.Lerp(colour, Paleta.Tinta, ink);
                float alpha = Trazo.Relleno(slab, px);
                return new Col(colour.r, colour.g, colour.b, glow * alpha);
            });
            return lienzo;
        }

        /// <summary>
        /// La espada-balanza: una espada con la punta hacia abajo cuya cruz es el astil de una balanza con dos
        /// platillos colgando. Devuelve la distancia con signo; <paramref name="highlight"/> es positivo en el lado
        /// que recibe la luz.
        /// </summary>
        private static float Emblema(V2 p, out float highlight)
        {
            highlight = -p.x + p.y * 0.2f;
            // Hoja: rombo muy alargado desde la cruz hasta la punta.
            float blade = Sdf.Triangle(p, new V2(-0.045f, 0.26f), new V2(0.045f, 0.26f), new V2(0f, -0.50f));
            // Empuñadura y pomo.
            float grip = Sdf.Box(p, new V2(0f, 0.36f), new V2(0.022f, 0.09f));
            float pommel = M.Abs(p.x) + M.Abs(p.y - 0.48f) - 0.05f;
            // Cruz / astil de la balanza: barra con los extremos caídos.
            float beam = Sdf.Taper(p, new V2(-0.33f, 0.24f), new V2(0.33f, 0.24f), 0.022f, 0.022f);
            float d = M.Min(M.Min(blade, grip), M.Min(pommel, beam));
            for (int side = -1; side <= 1; side += 2)
            {
                V2 end = new V2(side * 0.33f, 0.24f);
                // Cadenas en V y platillo (media luna hacia arriba).
                float chainA = Sdf.Segment(p, end, new V2(side * 0.33f - 0.10f, -0.02f)) - 0.008f;
                float chainB = Sdf.Segment(p, end, new V2(side * 0.33f + 0.10f, -0.02f)) - 0.008f;
                V2 bowlCenter = new V2(side * 0.33f, -0.02f);
                float bowl = M.Max((p - bowlCenter).Length - 0.115f, p.y - bowlCenter.y);
                float hollow = (p - new V2(bowlCenter.x, bowlCenter.y + 0.035f)).Length - 0.10f;
                bowl = M.Max(bowl, -hollow);
                float knob = (p - end).Length - 0.03f;
                d = M.Min(d, M.Min(M.Min(chainA, chainB), M.Min(bowl, knob)));
            }
            return d;
        }
    }
}
