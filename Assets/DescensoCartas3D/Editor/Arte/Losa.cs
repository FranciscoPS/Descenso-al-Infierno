// Losa: la tapa pintada de la plataforma del combate, vista desde arriba. Un sello del juicio tallado en el centro
// (anillos, pétalos ojivales y una banda de runas con incrustación que brilla), dos coronas de losas radiales y un
// borde almenado. Colores finales planos con tinta, filetes de luz y sombra, grietas y manchas en escalones.
using System;
using System.Collections.Generic;

namespace DescensoCartas3D.Arte
{
    public static class Losa
    {
        /// <summary>Lado, en unidades de mundo, del cuadrado que cubre la textura (centrado en la plataforma).</summary>
        public const float Lado = 12f;
        /// <summary>Radio de la losa hasta el canto (apotema del polígono de 16 lados).</summary>
        public const float Radio = 5.6f;

        private const float RSello = 3.38f;
        private const float RCorona = 4.14f;
        private const float RBorde = 4.92f;
        private const int LosasA = 14;
        private const int LosasB = 20;
        private const int Petalos = 12;
        private const int Runas = 28;
        private const int Dientes = 64;
        private static readonly V2 Luz = new V2(-0.62f, 0.78f);

        private struct Grieta { public V2 A, B; public float Ra, Rb; }
        private static Grieta[] _grietas;

        public static Lienzo Color(int size)
        {
            var lienzo = new Lienzo(size, size);
            float px = Lado / size;
            Preparar();
            lienzo.Paint((u, v) => Pixel(u, v, px, false));
            return lienzo;
        }

        /// <summary>Máscara de emisión: R = incrustación cian del sello, G = incrustación dorada del borde.</summary>
        public static Lienzo Emision(int size)
        {
            var lienzo = new Lienzo(size, size);
            float px = Lado / size;
            Preparar();
            lienzo.Paint((u, v) => Pixel(u, v, px, true));
            return lienzo;
        }

        private static void Preparar()
        {
            if (_grietas != null) return;
            var list = new List<Grieta>();
            for (int i = 0; i < 26; i++)
            {
                // Las grietas nacen en una junta o en el canto y caminan a tirones hacia dentro.
                float angle = Ruido.Hash1(i, 71) * M.Tau;
                float radius = M.Lerp(1.2f, 5.3f, Ruido.Hash1(i, 72));
                V2 at = V2.Polar(angle, radius);
                float heading = Ruido.Hash1(i, 73) * M.Tau;
                int steps = 3 + (int)(Ruido.Hash1(i, 74) * 5f);
                float width = M.Lerp(0.012f, 0.03f, Ruido.Hash1(i, 75));
                for (int s = 0; s < steps; s++)
                {
                    heading += (Ruido.Hash(i, s, 76) - 0.5f) * 1.5f;
                    float length = M.Lerp(0.10f, 0.34f, Ruido.Hash(i, s, 77));
                    V2 next = at + V2.Polar(heading, length);
                    float ra = width * (1f - s / (float)steps);
                    float rb = width * (1f - (s + 1) / (float)steps);
                    list.Add(new Grieta { A = at, B = next, Ra = ra, Rb = rb });
                    // De vez en cuando se bifurca en una rama corta.
                    if (Ruido.Hash(i, s, 78) > 0.72f)
                    {
                        V2 branch = at + V2.Polar(heading + (Ruido.Hash(i, s, 79) > 0.5f ? 0.9f : -0.9f), length * 0.7f);
                        list.Add(new Grieta { A = at, B = branch, Ra = ra * 0.7f, Rb = 0f });
                    }
                    at = next;
                }
            }
            _grietas = list.ToArray();
        }

        /// <summary>Distancia con signo al canto de la losa: polígono de 16 lados con mordiscos y desportillado.</summary>
        public static float Canto(V2 p)
        {
            float r = p.Length;
            float theta = MathF.Atan2(p.y, p.x);
            float sector = M.Tau / 16f;
            float local = M.Mod(theta + sector * 0.5f, sector) - sector * 0.5f;
            float d = r * MathF.Cos(local) - Radio;
            // Mordiscos: trozos que faltan en el canto.
            float[] bites = { 0.35f, 1.9f, 2.75f, 4.05f, 5.5f };
            float[] sizes = { 0.42f, 0.30f, 0.55f, 0.36f, 0.48f };
            for (int i = 0; i < bites.Length; i++)
            {
                V2 c = V2.Polar(bites[i], Radio + sizes[i] * 0.35f);
                float bite = (p - c).Length - sizes[i];
                // El mordisco es anguloso: distancia de Manhattan suavizada con la euclídea.
                V2 q = (p - c).Rotated(-bites[i]);
                float angular = (M.Abs(q.x) + M.Abs(q.y)) * 0.78f - sizes[i];
                d = M.Max(d, -M.Min(bite, angular));
            }
            d += (Ruido.Fbm(p * 2.6f, 3, 41) - 0.5f) * 0.09f;
            return d;
        }

        private static Col Pixel(float u, float v, float px, bool emission)
        {
            V2 p = new V2((u - 0.5f) * Lado, (v - 0.5f) * Lado);
            float edge = Canto(p);
            float coverage = Trazo.Relleno(edge, px);
            if (coverage <= 0f) return emission ? new Col(0f, 0f, 0f, 1f) : Col.Clear;

            V2 w = Trazo.Pulso(p, 0.018f);
            float r = w.Length;
            float theta = MathF.Atan2(w.y, w.x);
            V2 radial = r > 1e-5f ? w / r : new V2(1f, 0f);
            V2 tangent = radial.Perp;

            float ink = 0f;          // cobertura de tinta acumulada
            float glowCyan = 0f;     // incrustación que brilla (sello)
            float glowGold = 0f;     // incrustación dorada (borde)
            float light = 0f, shade = 0f;
            Col colour;

            if (r < RSello)
            {
                // ------------------------------------------------------------ sello
                float mottle = Ruido.Fbm(p * 0.9f, 4, 5);
                colour = Trazo.Tono(Paleta.PiedraSello, M.Smooth(0.35f, 0.7f, mottle));

                // Anillos tallados (doble línea con incrustación entre ambas).
                float ringOuterA = r - 3.28f, ringOuterB = r - 3.18f;
                ink = M.Max(ink, Trazo.Linea(ringOuterA, 0.035f, px, p));
                ink = M.Max(ink, Trazo.Linea(ringOuterB, 0.025f, px, p));
                glowCyan = M.Max(glowCyan, Trazo.Linea(r - 3.23f, 0.035f, px, p, 0f));
                ink = M.Max(ink, Trazo.Linea(r - 2.72f, 0.03f, px, p));
                ink = M.Max(ink, Trazo.Linea(r - 1.5f, 0.035f, px, p));
                ink = M.Max(ink, Trazo.Linea(r - 1.4f, 0.02f, px, p));
                glowCyan = M.Max(glowCyan, Trazo.Linea(r - 1.45f, 0.03f, px, p, 0f));

                // Banda de runas entre 2.78 y 3.12.
                if (r > 2.76f && r < 3.14f)
                {
                    float cell = theta / M.Tau * Runas;
                    int index = (int)MathF.Floor(cell);
                    float fx = (M.Frac(cell) - 0.5f) * (M.Tau / Runas) * r;   // tangencial, en unidades
                    float fy = r - 2.95f;                                        // radial, centrado
                    float rune = Runa(new V2(fx, fy), index);
                    float runeInk = Trazo.Linea(rune, 0.05f, px, p, 0.2f);
                    ink = M.Max(ink, runeInk);
                    glowCyan = M.Max(glowCyan, Trazo.Linea(rune, 0.022f, px, p, 0f));
                    // Separadores finos entre runas.
                    float sep = M.Min(M.Frac(cell), 1f - M.Frac(cell)) * (M.Tau / Runas) * r;
                    if (M.Abs(fy) > 0.13f) ink = M.Max(ink, Trazo.Linea(sep, 0.012f, px, p) * 0.6f);
                }

                // Pétalos ojivales entre 1.5 y 2.72.
                if (r > 1.46f && r < 2.74f)
                {
                    float cell = theta / M.Tau * Petalos;
                    float local = (M.Frac(cell) - 0.5f) * (M.Tau / Petalos);
                    V2 q = new V2(local * r, r - 1.5f);
                    float arch = Sdf.PointedArch(q, new V2(0f, 0f), 0.30f, 0.34f);
                    float inner = Sdf.PointedArch(q, new V2(0f, 0.07f), 0.21f, 0.27f);
                    if (arch < 0f) colour = Col.Lerp(colour, Paleta.PiedraSello[2], 0.75f);
                    if (inner < 0f)
                    {
                        colour = Col.Lerp(Paleta.PiedraHueco, Paleta.PiedraBorde[1], 0.55f);
                        // Nervio central del pétalo.
                        float rib = M.Abs(q.x);
                        ink = M.Max(ink, Trazo.Linea(rib, 0.014f, px, p) * 0.7f);
                    }
                    ink = M.Max(ink, Trazo.Linea(arch, 0.035f, px, p));
                    ink = M.Max(ink, Trazo.Linea(inner, 0.022f, px, p));
                    glowCyan = M.Max(glowCyan, Trazo.Linea(inner + 0.035f, 0.02f, px, p, 0f) * (inner < 0f ? 1f : 0f));
                    // Luz en el flanco del arco que mira a la luz.
                    if (arch < 0f && arch > -0.05f && inner > 0f)
                        light = M.Max(light, 0.6f * M.Sat(V2.Dot((radial * 0.4f + tangent * M.Sign(local)).Normalized, Luz)));
                    // Rombo entre pétalo y pétalo.
                    V2 between = new V2((M.Frac(cell + 0.5f) - 0.5f) * (M.Tau / Petalos) * r, r - 2.42f);
                    float diamond = M.Abs(between.x) * 1.5f + M.Abs(between.y) - 0.10f;
                    if (diamond < 0f) colour = Paleta.PiedraHueco;
                    ink = M.Max(ink, Trazo.Linea(diamond, 0.02f, px, p));
                    glowCyan = M.Max(glowCyan, Trazo.Relleno(diamond + 0.05f, px));
                }

                // Corazón del sello: estrella de ocho rayos (queda bajo el altar del Juez).
                if (r < 1.4f)
                {
                    float cell = theta / M.Tau * 8f;
                    float local = (M.Frac(cell) - 0.5f) * (M.Tau / 8f);
                    float ray = M.Abs(local * r) - M.Lerp(0.16f, 0f, M.Sat(r / 1.32f));
                    if (ray < 0f) colour = Paleta.PiedraSello[2];
                    ink = M.Max(ink, Trazo.Linea(ray, 0.025f, px, p));
                    ink = M.Max(ink, Trazo.Linea(r - 0.32f, 0.03f, px, p));
                }
            }
            else if (r < RBorde)
            {
                // ----------------------------------------------------- losas radiales
                bool ringA = r < RCorona;
                int count = ringA ? LosasA : LosasB;
                float r0 = ringA ? RSello : RCorona;
                float r1 = ringA ? RCorona : RBorde;
                float phase = ringA ? 0.21f : 0.63f;
                float cell = theta / M.Tau * count + phase;
                int index = (int)MathF.Floor(cell);
                float f = M.Frac(cell);
                float arc = M.Tau / count * r;
                float dLeft = f * arc, dRight = (1f - f) * arc;
                float dIn = r - r0, dOut = r1 - r;
                float joint = M.Min(M.Min(dLeft, dRight), M.Min(dIn, dOut));

                // Cada losa tiene su tono; solo de vez en cuando una mancha amplia la baja medio escalón.
                float tone = Ruido.Hash(index, ringA ? 1 : 2, 13);
                float mottle = Ruido.Fbm(p * 0.7f, 3, 9);
                colour = Trazo.Tono(Paleta.Piedra, M.Sat(tone * 0.86f + M.Smooth(0.56f, 0.74f, mottle) * 0.3f));

                // Conductos tallados que llevan la luz del sello a las tres secciones de los pecadores (y uno tras el Juez).
                float quarter = M.Mod(theta + M.Tau / 8f, M.Tau / 4f) - M.Tau / 8f;
                float across = M.Abs(quarter * r);
                float conduit = across - 0.075f;
                if (conduit < 0.03f)
                {
                    if (conduit < 0f) colour = Paleta.PiedraHueco;
                    ink = M.Max(ink, Trazo.Linea(conduit, 0.03f, px, p));
                    glowCyan = M.Max(glowCyan, Trazo.Linea(across, 0.045f, px, p, 0f));
                }

                // Filete de luz y de sombra por dentro de cada losa.
                V2 normal;
                if (joint == dIn) normal = -radial;
                else if (joint == dOut) normal = radial;
                else if (joint == dLeft) normal = -tangent;
                else normal = tangent;
                float facing = V2.Dot(normal, Luz);
                float bevel = M.Sat(1f - (joint - 0.03f) / 0.045f) * M.Sat((joint - 0.02f) / 0.02f);
                if (facing > 0.1f) light = M.Max(light, bevel * 0.85f);
                else if (facing < -0.1f) shade = M.Max(shade, bevel * 0.8f);

                ink = M.Max(ink, Trazo.Linea(joint, 0.05f, px, p, 0.5f));
                // Esquinas desportilladas.
                float chip = Ruido.Hash(index, 7, 21);
                if (chip > 0.55f)
                {
                    float corner = M.Min(dLeft, dRight) + M.Min(dIn, dOut) - 0.16f * (chip - 0.3f);
                    if (corner < 0f) colour = Paleta.PiedraHueco;
                    ink = M.Max(ink, Trazo.Linea(corner, 0.022f, px, p));
                }
            }
            else
            {
                // ---------------------------------------------------------------- borde
                float mottle = Ruido.Fbm(p * 1.6f, 3, 23);
                colour = Trazo.Tono(Paleta.PiedraBorde, mottle);
                // Filete dorado doble junto a las losas.
                ink = M.Max(ink, Trazo.Linea(r - RBorde, 0.05f, px, p));
                ink = M.Max(ink, Trazo.Linea(r - 5.06f, 0.02f, px, p));
                glowGold = M.Max(glowGold, Trazo.Linea(r - 4.995f, 0.04f, px, p, 0f));
                // Almenado: bloques alzados alternos.
                if (r > 5.14f)
                {
                    float cell = theta / M.Tau * Dientes;
                    float f = M.Frac(cell);
                    float arc = M.Tau / Dientes * r;
                    bool block = f < 0.56f;
                    float side = M.Min(f, M.Abs(0.56f - f)) * arc;
                    float inner = r - 5.14f;
                    if (block)
                    {
                        colour = Paleta.PiedraBorde[0];
                        float joint = M.Min(side, inner);
                        ink = M.Max(ink, Trazo.Linea(joint, 0.03f, px, p));
                        if (inner > 0.03f && inner < 0.075f) light = M.Max(light, 0.55f * M.Sat(V2.Dot(-radial, Luz) + 0.4f));
                    }
                    else
                    {
                        colour = Paleta.PiedraHueco;
                        // Tachón dorado en el fondo de cada hueco.
                        V2 stud = new V2((f - 0.78f) * arc, r - 5.3f);
                        float studDistance = stud.Length - 0.045f;
                        glowGold = M.Max(glowGold, Trazo.Relleno(studDistance, px));
                        ink = M.Max(ink, Trazo.Linea(studDistance, 0.016f, px, p));
                    }
                }
            }

            if (emission) return new Col(glowCyan * coverage, glowGold * coverage, 0f, 1f);

            // Manchas en escalones: humedad y musgo que oscurecen medio tono.
            float stain = Ruido.Fbm(p * 0.55f + new V2(4.1f, 9.7f), 4, 31);
            if (stain > 0.60f) colour = colour.Mul(0.90f);
            if (stain > 0.70f) colour = Col.Lerp(colour, Paleta.PiedraBorde[1], 0.35f);
            // Picaduras: puntos irregulares y escasos, no una trama.
            Ruido.Voronoi(p * 7f, 1f, 51, out float pit, out _, out int pitX, out int pitY);
            float pitChance = Ruido.Hash(pitX, pitY, 52);
            if (pitChance > 0.90f)
            {
                float pitSize = M.Lerp(0.05f, 0.14f, Ruido.Hash(pitX, pitY, 53));
                float pitCover = Trazo.Relleno((pit - pitSize) / 7f, px);
                colour = Col.Lerp(colour, pitChance > 0.96f ? Paleta.PiedraLuz : Paleta.TintaSuave, pitCover * 0.45f);
            }

            colour = Col.Lerp(colour, Paleta.PiedraLuz, light * 0.7f);
            colour = Col.Lerp(colour, Paleta.TintaSuave, shade * 0.55f);

            // Grietas.
            float crack = 1e9f;
            for (int i = 0; i < _grietas.Length; i++)
            {
                Grieta g = _grietas[i];
                float d = Sdf.Taper(p, g.A, g.B, g.Ra, g.Rb);
                if (d < crack) crack = d;
            }
            ink = M.Max(ink, Trazo.Relleno(crack, px));

            // Incrustaciones visibles también sin emisión (metal apagado y esmalte).
            colour = Col.Lerp(colour, Col.Lerp(Paleta.PiedraHueco, Paleta.Cian, 0.45f), glowCyan * 0.85f);
            colour = Col.Lerp(colour, Paleta.Oro, glowGold * 0.9f);

            // Canto: tinta gruesa por fuera y filete de luz por dentro en el lado iluminado.
            V2 edgeNormal = p.Normalized;
            float rim = M.Sat(1f - (-edge - 0.03f) / 0.05f) * M.Sat((-edge - 0.015f) / 0.02f);
            if (V2.Dot(edgeNormal, Luz) > 0.1f) colour = Col.Lerp(colour, Paleta.PiedraLuz, rim * 0.5f);
            ink = M.Max(ink, Trazo.Linea(edge + 0.012f, 0.07f, px, p, 0.4f));

            colour = Col.Lerp(colour, Paleta.Tinta, ink);
            return colour.WithAlpha(coverage);
        }

        /// <summary>Una runa: de dos a cuatro trazos rectos sobre una retícula de 2 × 3 puntos, distinta por índice.</summary>
        private static float Runa(V2 q, int index)
        {
            const float w = 0.075f, h = 0.115f;
            V2[] grid =
            {
                new V2(-w, -h), new V2(w, -h),
                new V2(-w, 0f), new V2(w, 0f),
                new V2(-w, h), new V2(w, h)
            };
            float d = 1e9f;
            int strokes = 2 + (int)(Ruido.Hash1(index, 61) * 3f);
            int from = (int)(Ruido.Hash1(index, 62) * 6f) % 6;
            for (int s = 0; s < strokes; s++)
            {
                int to = (from + 1 + (int)(Ruido.Hash(index, s, 63) * 5f)) % 6;
                d = M.Min(d, Sdf.Segment(q, grid[from], grid[to]));
                from = to;
            }
            return d;
        }
    }
}
