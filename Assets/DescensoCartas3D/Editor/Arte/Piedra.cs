// Piedra: texturas en mosaico para todo lo que es roca o sillería en el abismo, la cadena y el ruido de apoyo.
// Sillares y Roca no guardan color final sino canales, para que el material decida la paleta y la niebla:
//   R = tono (qué tan claro es el bloque o la faceta)   G = tinta (juntas, grietas, contorno)   B = luz (filetes)
using System;

namespace DescensoCartas3D.Arte
{
    public static class Piedra
    {
        private static int Wrap(int v, int period) { int m = v % period; return m < 0 ? m + period : m; }

        // ------------------------------------------------------------------ sillares
        /// <summary>Sillería a soga: cuatro hiladas por mosaico, bloques de ancho desigual, desconchones y grietas.</summary>
        public static Lienzo Sillares(int size)
        {
            const int rows = 4, perRow = 3;
            var lienzo = new Lienzo(size, size);
            float px = 1f / size;
            lienzo.Paint((u, v) =>
            {
                // Pulso de la mano (en mosaico).
                float wobX = (Ruido.FbmTile(new V2(u * 6f, v * 6f), 6, 3, 5) - 0.5f) * 0.012f;
                float wobY = (Ruido.FbmTile(new V2(u * 6f + 3f, v * 6f + 7f), 6, 3, 9) - 0.5f) * 0.012f;
                float x = u + wobX, y = v + wobY;
                float fy = y * rows;
                int row = Wrap((int)MathF.Floor(fy), rows);
                float inRow = fy - MathF.Floor(fy);
                float fx = M.Frac(x + (row % 2) * 0.5f / perRow + row * 0.07f) * perRow;
                // Juntas verticales desplazadas por bloque: anchos desiguales.
                int col = (int)MathF.Floor(fx);
                float left = col + (Ruido.Hash(Wrap(col, perRow), row, 3) - 0.5f) * 0.36f;
                float right = col + 1 + (Ruido.Hash(Wrap(col + 1, perRow), row, 3) - 0.5f) * 0.36f;
                if (fx < left) { col -= 1; right = left; left = col + (Ruido.Hash(Wrap(col, perRow), row, 3) - 0.5f) * 0.36f; }
                else if (fx > right) { col += 1; left = right; right = col + 1 + (Ruido.Hash(Wrap(col + 1, perRow), row, 3) - 0.5f) * 0.36f; }
                int id = Wrap(col, perRow);
                float dx = M.Min(fx - left, right - fx) / perRow;      // distancia a la junta vertical (unidades uv)
                float dy = M.Min(inRow, 1f - inRow) / rows;             // a la junta horizontal
                float joint = M.Min(dx, dy);

                float tone = 0.62f + 0.36f * MathF.Floor(Ruido.Hash(id, row, 11) * 3f) / 2f * 0.5f + 0.19f * (Ruido.Hash(id, row, 12) > 0.6f ? 1f : 0f);
                float ink = Trazo.Linea(joint, 0.016f, px, new V2(u, v) * 9f, 0.5f);
                float light = 0f;
                // Filete de luz bajo la junta de arriba y a la izquierda; sombra junto a la de abajo.
                float topEdge = (1f - inRow) / rows, leftEdge = (fx - left) / perRow;
                if (topEdge > 0.012f && topEdge < 0.026f && dx > 0.02f) light = 1f;
                if (leftEdge > 0.012f && leftEdge < 0.022f && dy > 0.02f) light = M.Max(light, 0.7f);
                float bottomEdge = inRow / rows;
                if (bottomEdge < 0.03f && bottomEdge > 0.008f) tone -= 0.2f;

                // Desconchones en algunas esquinas y una grieta en algunos bloques.
                float chipChance = Ruido.Hash(id, row, 21);
                if (chipChance > 0.55f)
                {
                    V2 corner = new V2(chipChance > 0.78f ? left : right, 0f);
                    float cx = M.Abs(fx - corner.x) / perRow, cy = (chipChance > 0.66f ? inRow : 1f - inRow) / rows;
                    float chip = cx + cy - (0.030f + 0.03f * Ruido.Hash(id, row, 22));
                    if (chip < 0f) { tone = 0.34f; light = 0f; }
                    ink = M.Max(ink, Trazo.Linea(chip, 0.012f, px, new V2(u, v) * 9f));
                }
                if (Ruido.Hash(id, row, 31) > 0.62f)
                {
                    float mid = (left + right) * 0.5f + (Ruido.Hash(id, row, 32) - 0.5f) * 0.4f;
                    float zig = (fx - mid) / perRow - 0.035f * (M.Abs(M.Frac(inRow * 3f + Ruido.Hash(id, row, 33)) - 0.5f) - 0.25f);
                    float reach = inRow < 0.62f ? 1f : 0f;
                    ink = M.Max(ink, Trazo.Linea(zig, 0.008f, px, new V2(u, v) * 9f) * reach);
                }
                // Mancha de humedad amplia.
                if (Ruido.FbmTile(new V2(u * 3f, v * 3f), 3, 3, 41) > 0.62f) tone -= 0.1f;
                return new Col(M.Sat(tone), ink, light, 1f);
            });
            return lienzo;
        }

        // ---------------------------------------------------------------------- roca
        private static void VoronoiTile(V2 p, int period, int seed, out float edge, out int cellX, out int cellY)
        {
            int ix = (int)MathF.Floor(p.x), iy = (int)MathF.Floor(p.y);
            float best = 1e9f;
            V2 bestPoint = new V2(0f, 0f);
            cellX = ix; cellY = iy;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = ix + dx, cy = iy + dy;
                V2 point = new V2(cx + 0.5f + (Ruido.Hash(Wrap(cx, period), Wrap(cy, period), seed) - 0.5f) * 0.9f, cy + 0.5f + (Ruido.Hash(Wrap(cx, period), Wrap(cy, period), seed + 91) - 0.5f) * 0.9f);
                float d = (point - p).Length;
                if (d < best) { best = d; bestPoint = point; cellX = cx; cellY = cy; }
            }
            edge = 1e9f;
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                int cx = cellX + dx, cy = cellY + dy;
                V2 point = new V2(cx + 0.5f + (Ruido.Hash(Wrap(cx, period), Wrap(cy, period), seed) - 0.5f) * 0.9f, cy + 0.5f + (Ruido.Hash(Wrap(cx, period), Wrap(cy, period), seed + 91) - 0.5f) * 0.9f);
                float d = V2.Dot((point + bestPoint) * 0.5f - p, (point - bestPoint).Normalized);
                if (d < edge) edge = d;
            }
            cellX = Wrap(cellX, period); cellY = Wrap(cellY, period);
        }

        /// <summary>Roca de cómic: facetas planas de tres tonos, aristas entintadas a trozos y rayado en las caras oscuras.</summary>
        public static Lienzo Roca(int size)
        {
            const int period = 5;
            var lienzo = new Lienzo(size, size);
            float px = 1f / size;
            lienzo.Paint((u, v) =>
            {
                // Facetas alargadas en vertical: estratos rotos.
                V2 p = new V2(u * period, v * period);
                V2 w = p + new V2(Ruido.FbmTile(new V2(u * 4f, v * 4f), 4, 3, 3) - 0.5f, Ruido.FbmTile(new V2(u * 4f + 5f, v * 4f + 2f), 4, 3, 7) - 0.5f) * 0.5f;
                VoronoiTile(w, period, 17, out float edge, out int cx, out int cy);
                float pick = Ruido.Hash(cx, cy, 5);
                float tone = pick > 0.66f ? 0.96f : pick > 0.3f ? 0.70f : 0.44f;
                float edgeUv = edge / period;
                float broken = Ruido.FbmTile(new V2(u * 9f, v * 9f), 9, 2, 23);
                float ink = Trazo.Linea(edgeUv, 0.014f, px, new V2(u, v) * 8f, 0.6f) * (broken > 0.34f ? 1f : 0f);
                float light = 0f;
                // Arista iluminada: filete claro en el lado de la faceta que mira arriba-izquierda.
                if (edgeUv > 0.012f && edgeUv < 0.022f && pick > 0.3f && broken > 0.5f) light = 0.8f;
                // Rayado en las caras oscuras: tres o cuatro trazos paralelos cortos.
                if (pick <= 0.3f)
                {
                    float angle = 0.6f + Ruido.Hash(cx, cy, 9) * 0.5f;
                    float stripe = M.Abs(M.Frac((u * MathF.Cos(angle) + v * MathF.Sin(angle)) * 26f) - 0.5f) / 26f;
                    float mask = edgeUv > 0.03f && Ruido.FbmTile(new V2(u * 5f, v * 5f), 5, 2, 31) > 0.45f ? 1f : 0f;
                    ink = M.Max(ink, Trazo.Linea(stripe, 0.006f, px, new V2(u, v) * 8f) * mask * 0.8f);
                }
                return new Col(tone, ink, light, 1f);
            });
            return lienzo;
        }

        // -------------------------------------------------------------------- cadena
        /// <summary>Tira de cadena en mosaico horizontal: un eslabón de frente y uno de canto por repetición.</summary>
        public static Lienzo Cadena(int width, int height)
        {
            var lienzo = new Lienzo(width, height);
            float aspect = width / (float)height;     // la tira mide 'aspect' de ancho por 1 de alto
            float px = 1f / height;
            Col dark = Col.Hex("27474A"), mid = Col.Hex("4E7C7A"), light = Col.Hex("A9D6CC");
            lienzo.Paint((u, v) =>
            {
                V2 p = new V2(M.Frac(u) * aspect, v - 0.5f);
                float half = aspect * 0.5f;
                // Eslabón de frente centrado en el primer cuarto; eslabones de canto entre medias (se solapan).
                float best = 1e9f; int kind = 0;
                for (int k = -1; k <= 1; k++)
                {
                    V2 q = new V2(p.x - (0.25f + k) * aspect, p.y);
                    float front = M.Abs(Sdf.RoundBox(q, new V2(0f, 0f), new V2(half * 0.60f, 0.30f), 0.28f)) - 0.085f;
                    if (front < best) { best = front; kind = 0; }
                    V2 e = new V2(p.x - (0.75f + k) * aspect, p.y);
                    float side = Sdf.RoundBox(e, new V2(0f, 0f), new V2(half * 0.58f, 0.095f), 0.09f);
                    if (side < best) { best = side; kind = 1; }
                }
                float cover = Trazo.Relleno(best, px);
                if (cover <= 0f) return new Col(0f, 0f, 0f, 0f);
                Col colour = kind == 0 ? (p.y > 0.06f ? mid : dark) : mid;
                if (kind == 1 && p.y > 0.02f && p.y < 0.06f) colour = light;
                if (kind == 0 && p.y > 0.26f) colour = light;
                float ink = Trazo.Linea(best + 0.012f, 0.05f, px, p * 3f, 0.3f);
                colour = Col.Lerp(colour, Paleta.Tinta, ink);
                return colour.WithAlpha(cover);
            });
            return lienzo;
        }

        /// <summary>Guion en mosaico horizontal para líneas discontinuas (la línea de apuntado): blanco, lo tiñe el material.</summary>
        public static Lienzo Guion(int width, int height)
        {
            var lienzo = new Lienzo(width, height);
            float aspect = width / (float)height;
            float px = 1f / height;
            lienzo.Paint((u, v) =>
            {
                V2 p = new V2(u * aspect, v - 0.5f);
                float sd = M.Min(Sdf.Taper(p, new V2(aspect * 0.12f, 0f), new V2(aspect * 0.55f, 0f), 0.05f, 0.24f), Sdf.Taper(p, new V2(aspect * 0.55f, 0f), new V2(aspect * 0.80f, 0f), 0.24f, 0.03f));
                float cover = Trazo.Relleno(sd, px);
                if (cover <= 0f) return new Col(1f, 1f, 1f, 0f);
                float ink = Trazo.Relleno(-(sd + 0.07f), px);
                return Col.Lerp(new Col(1f, 1f, 1f, 1f), new Col(0.25f, 0.2f, 0.2f, 1f), ink).WithAlpha(cover);
            });
            return lienzo;
        }

        // --------------------------------------------------------------------- ruido
        /// <summary>Ruido de apoyo en mosaico: R y G fbm a dos escalas, B celdas, A grano fino.</summary>
        public static Lienzo RuidoBase(int size)
        {
            var lienzo = new Lienzo(size, size);
            lienzo.Paint((u, v) =>
            {
                float a = Ruido.FbmTile(new V2(u * 4f, v * 4f), 4, 5, 3);
                float b = Ruido.FbmTile(new V2(u * 8f, v * 8f), 8, 4, 11);
                VoronoiTile(new V2(u * 6f, v * 6f), 6, 29, out float edge, out _, out _);
                float c = M.Sat(edge * 2.2f);
                float d = Ruido.ValueTile(new V2(u * 32f, v * 32f), 32, 41);
                return new Col(M.Sat((a - 0.5f) * 1.9f + 0.5f), M.Sat((b - 0.5f) * 1.9f + 0.5f), c, d);
            });
            return lienzo;
        }

        /// <summary>Vista previa de Sillares o Roca con una paleta, para revisar fuera de Unity.</summary>
        public static Lienzo Previa(Lienzo canales, Col luz, Col sombra, Col tinta, Col filete)
        {
            var lienzo = new Lienzo(canales.W * 2, canales.H * 2);
            lienzo.Paint((u, v) =>
            {
                int x = (int)(M.Frac(u * 2f) * canales.W) % canales.W, y = (int)(M.Frac((1f - v) * 2f) * canales.H) % canales.H;
                Col t = canales.Px[y * canales.W + x];
                Col colour = Col.Lerp(sombra, luz, t.r);
                colour = Col.Lerp(colour, filete, t.b * 0.7f);
                return Col.Lerp(colour, tinta, t.g);
            });
            return lienzo;
        }
    }
}
