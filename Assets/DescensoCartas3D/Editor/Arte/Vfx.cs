// Vfx: el atlas de formas "cel" con el que se dibujan todos los efectos. Cada celda guarda un CAMPO, no un dibujo
// terminado: el shader Descenso/VFX/CelParticula lo corta en tinta + tres tonos planos y lo erosiona con la vida de
// la partícula, de modo que una misma forma sirve para cualquier paleta (fuego, sangre, luz, hierro, humo...).
//
//   R = tono    (0 = sombra ... 1 = núcleo caliente)
//   G = orden   (0 = lo primero que se come la erosión ... 1 = lo último que queda)
//   B = hebra   (líneas finas de detalle dentro de la forma)
//   A = distancia a la silueta (0.5 = borde; por encima, dentro)
using System;
using System.Collections.Generic;

namespace DescensoCartas3D.Arte
{
    public struct Campo
    {
        public float sd;      // distancia con signo en unidades de celda (la celda mide 2): negativa dentro
        public float tono;
        public float orden;
        public float linea;
        public Campo(float sd, float tono, float orden, float linea = 0f) { this.sd = sd; this.tono = tono; this.orden = orden; this.linea = linea; }
    }

    public static class Vfx
    {
        public const int Lado = 8;                 // celdas por lado
        public const float Dispersion = 0.16f;     // distancia (unidades de celda) que cubre medio rango del alfa

        // Índices de celda (fila * 8 + columna, fila 0 arriba): los usa el constructor de prefabs de Unity.
        public const int Lengua = 0;        // 4 variantes
        public const int Voluta = 4;        // 2
        public const int Cometa = 6;        // 2
        public const int Nube = 8;          // 4
        public const int Hebra = 12;        // 2
        public const int Brasa = 14;
        public const int Ceniza = 15;
        public const int Tajo = 16;         // 3
        public const int Garra = 19;
        public const int Estocada = 20;
        public const int Brochazo = 21;     // 3
        public const int Estrella = 24;     // 3
        public const int Chispa = 27;
        public const int Linea = 28;
        public const int Destello = 29;
        public const int Rombo = 30;
        public const int Rayo = 31;
        public const int Mancha = 32;       // 3
        public const int Gota = 35;
        public const int Rociado = 36;      // 2
        public const int Grieta = 38;       // 2
        public const int Esquirla = 40;     // 3
        public const int Cascote = 43;      // 2
        public const int Pluma = 45;        // 2
        public const int Cruz = 47;
        public const int Escudo = 48;
        public const int Candado = 49;
        public const int Espada = 50;
        public const int Esquina = 51;
        public const int Flecha = 52;
        public const int Runa = 53;         // 3
        public const int Ojo = 56;
        public const int Cristal = 57;      // 2
        public const int Eslabon = 59;
        public const int Disco = 60;
        public const int Anillo = 61;
        public const int Hoja = 62;
        public const int Punto = 63;

        // ----------------------------------------------------------------- atlas
        public static Lienzo Atlas(int size)
        {
            Func<V2, Campo>[] celdas = Celdas();
            var lienzo = new Lienzo(size, size);
            lienzo.Paint((u, v) =>
            {
                float gx = u * Lado, gy = (1f - v) * Lado;
                int col = Math.Min(Lado - 1, (int)gx), row = Math.Min(Lado - 1, (int)gy);
                V2 p = new V2((gx - col) * 2f - 1f, 1f - (gy - row) * 2f);
                Func<V2, Campo> celda = celdas[row * Lado + col];
                if (celda == null) return new Col(0f, 0f, 0f, 0f);
                Campo c = celda(p);
                // Margen de seguridad: nada toca el borde de la celda, para que el filtrado no mezcle vecinas.
                float margen = M.Max(M.Abs(p.x), M.Abs(p.y)) - 0.90f;
                float sd = M.Max(c.sd, margen);
                return new Col(M.Sat(c.tono), M.Clamp(c.orden, 0.02f, 1f), M.Sat(c.linea), M.Sat(0.5f - sd / (2f * Dispersion)));
            });
            return lienzo;
        }

        /// <summary>
        /// Vista previa: aplica al atlas el mismo corte que hace el shader (tinta + tres tonos, erosión por vida).
        /// <paramref name="ventana"/> > 0 dibuja además la entrada progresiva de los trazos.
        /// </summary>
        public static Lienzo Previa(Lienzo atlas, Col nucleo, Col cuerpo, Col sombra, Col tinta, Col fondo, float vida, int filaDesde, int filas)
        {
            int cell = atlas.W / Lado;
            var lienzo = new Lienzo(atlas.W, cell * filas);
            lienzo.Paint((u, v) =>
            {
                int x = Math.Min(atlas.W - 1, (int)(u * atlas.W));
                int y = Math.Min(atlas.H - 1, filaDesde * cell + (int)((1f - v) * cell * filas));
                Col t = atlas.Px[y * atlas.W + x];
                float sdN = (t.a - 0.5f) * 2f;
                float erosion = (t.g - (1f - vida) * 1.05f) * 6f;
                float f = M.Min(sdN, erosion);
                float cover = M.Sat(f * 8f + 0.5f);
                if (cover <= 0f) return fondo;
                Col tone = t.r > 0.66f ? nucleo : t.r > 0.33f ? cuerpo : sombra;
                if (t.b > 0.5f) tone = Col.Lerp(tone, nucleo, 0.85f);
                if (f < 0.22f) tone = tinta;
                return Col.Lerp(fondo, tone, cover);
            });
            return lienzo;
        }

        private static Func<V2, Campo>[] Celdas()
        {
            var c = new Func<V2, Campo>[Lado * Lado];
            for (int i = 0; i < 4; i++) c[Lengua + i] = LenguaDe(11 + i * 7);
            c[Voluta] = VolutaDe(3, 1f); c[Voluta + 1] = VolutaDe(8, -1f);
            c[Cometa] = CometaDe(5); c[Cometa + 1] = CometaDe(19);
            for (int i = 0; i < 4; i++) c[Nube + i] = NubeDe(31 + i * 5);
            c[Hebra] = HebraDe(4, 1f); c[Hebra + 1] = HebraDe(9, -1f);
            c[Brasa] = BrasaDe(2); c[Ceniza] = CenizaDe(6);
            for (int i = 0; i < 3; i++) c[Tajo + i] = TajoDe(41 + i * 3);
            c[Garra] = GarraDe(7);
            c[Estocada] = EstocadaDe();
            for (int i = 0; i < 3; i++) c[Brochazo + i] = BrochazoDe(51 + i * 9);
            for (int i = 0; i < 3; i++) c[Estrella + i] = EstrellaDe(61 + i * 4);
            c[Chispa] = ChispaDe(); c[Linea] = LineaDe(); c[Destello] = DestelloDe(); c[Rombo] = RomboDe(); c[Rayo] = RayoDe();
            for (int i = 0; i < 3; i++) c[Mancha + i] = ManchaDe(71 + i * 6);
            c[Gota] = GotaDe();
            c[Rociado] = RociadoDe(13); c[Rociado + 1] = RociadoDe(27);
            c[Grieta] = GrietaDe(17); c[Grieta + 1] = GrietaDe(29);
            for (int i = 0; i < 3; i++) c[Esquirla + i] = EsquirlaDe(81 + i * 5);
            c[Cascote] = CascoteDe(15); c[Cascote + 1] = CascoteDe(33);
            c[Pluma] = PlumaDe(1f); c[Pluma + 1] = PlumaDe(-1f);
            c[Cruz] = CruzDe();
            c[Escudo] = EscudoDe(); c[Candado] = CandadoDe(); c[Espada] = EspadaDe(); c[Esquina] = EsquinaDe(); c[Flecha] = FlechaDe();
            for (int i = 0; i < 3; i++) c[Runa + i] = RunaDe(i);
            c[Ojo] = OjoDe();
            c[Cristal] = CristalDe(5); c[Cristal + 1] = CristalDe(12);
            c[Eslabon] = EslabonDe();
            c[Disco] = DiscoDe(); c[Anillo] = AnilloDe(); c[Hoja] = HojaDe(); c[Punto] = PuntoDe();
            return c;
        }

        // --------------------------------------------------------------- utilidades
        private static float H(int seed, int k) => Ruido.Hash(seed * 31 + k, k * 17 + 5, 913);

        private static V2[] Bezier(V2 a, V2 c1, V2 c2, V2 b, int n)
        {
            var pts = new V2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, u = 1f - t;
                pts[i] = a * (u * u * u) + c1 * (3f * u * u * t) + c2 * (3f * u * t * t) + b * (t * t * t);
            }
            return pts;
        }

        private static float[] Perfil(int n, Func<float, float> radius)
        {
            var r = new float[n + 1];
            for (int i = 0; i <= n; i++) r[i] = radius(i / (float)n);
            return r;
        }

        /// <summary>Distancia a una espina con grosor variable; devuelve además el avance (0..1) y el lado (-1..1).</summary>
        private static float Espina(V2 p, V2[] pts, float[] radios, out float avance, out float lado)
        {
            float best = 1e9f;
            avance = 0f; lado = 0f;
            int n = pts.Length - 1;
            for (int i = 0; i < n; i++)
            {
                V2 a = pts[i], ba = pts[i + 1] - a, pa = p - a;
                float h = M.Sat(V2.Dot(pa, ba) / M.Max(1e-8f, V2.Dot(ba, ba)));
                float r = M.Lerp(radios[i], radios[i + 1], h);
                float d = (pa - ba * h).Length - r;
                if (d < best)
                {
                    best = d;
                    avance = (i + h) / n;
                    lado = M.Clamp(V2.Cross(ba.Normalized, pa) / M.Max(r, 0.02f), -1f, 1f);
                }
            }
            return best;
        }

        private static V2 Temblor(V2 p, float amount, float frequency, int seed)
            => p + new V2(Ruido.Fbm(p * frequency, 3, seed) - 0.5f, Ruido.Fbm(p * frequency + new V2(17.3f, 9.1f), 3, seed + 3) - 0.5f) * (amount * 2f);

        private static float Dentro(float sd, float depth) => M.Sat(-sd / depth);

        // ------------------------------------------------------------------ fuego
        /// <summary>Lengua de fuego: lágrima con curva en S, una lengua lateral y la punta rota en dos o tres trozos.</summary>
        private static Func<V2, Campo> LenguaDe(int seed)
        {
            float lean = (H(seed, 1) - 0.5f) * 0.46f;
            float sway = (H(seed, 2) - 0.5f) * 0.9f;
            float side = H(seed, 3) > 0.5f ? 1f : -1f;
            V2 a = new V2(-lean * 0.3f, -0.72f), b = new V2(lean, 0.60f);
            V2[] spine = Bezier(a, new V2(sway * 0.6f, -0.28f), new V2(-sway * 0.55f + lean, 0.22f), b, 14);
            float[] radii = Perfil(14, t => 0.37f * MathF.Pow(1f - t, 0.85f) * (0.6f + 0.4f * M.Smooth(0f, 0.24f, t)) + 0.004f);
            V2 root = spine[4];
            V2[] lick = Bezier(root, root + new V2(side * 0.22f, 0.08f), root + new V2(side * 0.36f, 0.26f), root + new V2(side * 0.30f, 0.52f), 8);
            float[] lickRadii = Perfil(8, t => 0.15f * MathF.Pow(1f - t, 0.9f) + 0.003f);
            V2 tipA = b + new V2(-0.05f - 0.06f * H(seed, 4), 0.07f), tipB = b + new V2(0.07f + 0.05f * H(seed, 5), 0.03f);
            return p =>
            {
                V2 q = Temblor(p, 0.022f, 2.6f, seed);
                float sd = Espina(q, spine, radii, out float t, out float lado);
                float sdLick = Espina(q, lick, lickRadii, out float tLick, out _);
                float body = Sdf.SmoothUnion(sd, sdLick, 0.05f);
                float bits = M.Min(Sdf.Taper(q, tipA, tipA + new V2(-0.03f, 0.15f), 0.034f, 0.004f), Sdf.Taper(q, tipB, tipB + new V2(0.05f, 0.11f), 0.028f, 0.004f));
                float all = M.Min(body, bits);
                bool inLick = sdLick < sd;
                float along = inLick ? 0.35f + tLick * 0.45f : t;
                float tono = Dentro(body, 0.25f) * (1f - 0.5f * along) + (Ruido.Value(q * 5f, seed) - 0.5f) * 0.10f;
                if (bits < body) tono = 0.4f;
                float orden = 0.10f + 0.50f * along + 0.30f * M.Sat(0.5f + 0.5f * lado * side) + 0.12f * Ruido.Value(q * 4f, seed + 9);
                float strand = !inLick && t > 0.14f && t < 0.72f && M.Abs(lado - 0.42f * side) < 0.07f && Ruido.Value(q * 6f, seed + 4) > 0.34f ? 1f : 0f;
                return new Campo(all, tono, orden, strand);
            };
        }

        /// <summary>Voluta: el cuerno curvo que queda de una llama cuando se apaga.</summary>
        private static Func<V2, Campo> VolutaDe(int seed, float mirror)
        {
            const int n = 14;
            var spine = new V2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float angle = M.Lerp(-2.2f, 1.25f, t);
                float radius = M.Lerp(0.62f, 0.40f, t);
                spine[i] = new V2(mirror * (MathF.Cos(angle) * radius + 0.08f), MathF.Sin(angle) * radius + 0.10f);
            }
            float[] radii = Perfil(n, t => 0.135f * MathF.Pow(MathF.Sin(M.Pi * M.Sat(0.06f + t * 0.94f)), 0.8f) * (1f - 0.55f * t) + 0.003f);
            return p =>
            {
                V2 q = Temblor(p, 0.018f, 3f, seed);
                float sd = Espina(q, spine, radii, out float t, out float lado);
                float tono = Dentro(sd, 0.11f) * (0.95f - 0.4f * t);
                float orden = 0.08f + 0.70f * t + 0.2f * Dentro(sd, 0.1f);
                return new Campo(sd, tono, orden, 0f);
            };
        }

        /// <summary>Cometa: cabeza redonda hacia +X con tres colas rotas. La cabeza de cualquier proyectil.</summary>
        private static Func<V2, Campo> CometaDe(int seed)
        {
            V2 head = new V2(0.40f, 0f);
            V2[] mid = Bezier(head, new V2(0f, 0.04f), new V2(-0.4f, -0.06f), new V2(-0.80f, 0.03f), 10);
            V2[] up = Bezier(head + new V2(-0.05f, 0.1f), new V2(0.05f, 0.34f), new V2(-0.3f, 0.36f), new V2(-0.60f, 0.44f + 0.1f * H(seed, 1)), 10);
            V2[] down = Bezier(head + new V2(-0.05f, -0.1f), new V2(0.02f, -0.32f), new V2(-0.34f, -0.3f), new V2(-0.68f, -0.40f - 0.1f * H(seed, 2)), 10);
            float[] rMid = Perfil(10, t => 0.30f * MathF.Pow(1f - t, 0.75f) + 0.004f);
            float[] rSide = Perfil(10, t => 0.17f * MathF.Pow(1f - t, 0.85f) + 0.003f);
            return p =>
            {
                V2 q = Temblor(p, 0.02f, 2.8f, seed);
                float sd = Sdf.Circle(q, head, 0.33f);
                sd = Sdf.SmoothUnion(sd, Espina(q, mid, rMid, out _, out _), 0.06f);
                sd = Sdf.SmoothUnion(sd, Espina(q, up, rSide, out _, out _), 0.05f);
                sd = Sdf.SmoothUnion(sd, Espina(q, down, rSide, out _, out _), 0.05f);
                float front = M.Sat((q.x + 0.80f) / 1.5f);
                float tono = M.Min(Dentro(sd, 0.2f), M.Sat(1.25f - (q - new V2(0.44f, 0f)).Length / 0.52f)) + 0.06f;
                float orden = 0.08f + 0.68f * front + 0.2f * Dentro(sd, 0.18f) + 0.08f * Ruido.Value(q * 4f, seed);
                float strand = M.Abs(q.y - 0.06f * MathF.Sin(q.x * 5f)) < 0.016f && q.x < 0.1f && q.x > -0.55f ? 1f : 0f;
                return new Campo(sd, tono, orden, strand);
            };
        }

        /// <summary>Brasa: rombo irregular pequeño.</summary>
        private static Func<V2, Campo> BrasaDe(int seed)
        {
            V2[] poly = { new V2(-0.52f, 0.04f), new V2(-0.06f, 0.46f), new V2(0.50f, 0.10f), new V2(0.12f, -0.50f) };
            return p =>
            {
                float sd = Sdf.Polygon(p, poly);
                return new Campo(sd, Dentro(sd, 0.26f), 0.1f + 0.85f * Dentro(sd, 0.3f), 0f);
            };
        }

        /// <summary>Ceniza: copo rizado y delgado.</summary>
        private static Func<V2, Campo> CenizaDe(int seed)
        {
            V2[] spine = Bezier(new V2(-0.6f, -0.3f), new V2(-0.2f, 0.5f), new V2(0.3f, -0.4f), new V2(0.62f, 0.34f), 10);
            float[] radii = Perfil(10, t => 0.13f * MathF.Sin(M.Pi * M.Sat(0.08f + 0.86f * t)) + 0.01f);
            return p =>
            {
                float sd = Espina(p, spine, radii, out float t, out float lado);
                return new Campo(sd, lado > 0f ? 0.8f : 0.3f, 0.15f + 0.6f * t + 0.2f * Dentro(sd, 0.1f), 0f);
            };
        }

        // ------------------------------------------------------------------- humo
        /// <summary>Nube: lóbulos de coliflor con luz arriba a la izquierda; al morir se rompe lóbulo a lóbulo.</summary>
        private static Func<V2, Campo> NubeDe(int seed)
        {
            const int n = 7;
            var centers = new V2[n];
            var radii = new float[n];
            var bias = new float[n];
            var life = new float[n];
            centers[0] = new V2(0f, -0.02f); radii[0] = 0.40f; bias[0] = 0.05f; life[0] = 1f;
            for (int i = 1; i < n; i++)
            {
                float angle = (i - 1) * M.Tau / (n - 1) + (H(seed, i) - 0.5f) * 0.7f;
                float ring = 0.30f + 0.10f * H(seed, i + 10);
                centers[i] = V2.Polar(angle, ring);
                radii[i] = 0.21f + 0.15f * H(seed, i + 20);
                // No se sale de la celda.
                float reach = centers[i].Length + radii[i];
                if (reach > 0.80f) radii[i] -= reach - 0.80f;
                bias[i] = (H(seed, i + 30) - 0.5f) * 0.10f;
                life[i] = H(seed, i + 40);
            }
            V2 light = new V2(-0.5f, 0.62f);
            return p =>
            {
                V2 q = Temblor(p, 0.015f, 3.2f, seed);
                float sd = 1e9f, top = -1e9f, tono = 0f, orden = 0f;
                for (int i = 0; i < n; i++)
                {
                    V2 d = q - centers[i];
                    float dist = d.Length;
                    sd = Sdf.SmoothUnion(sd, dist - radii[i], 0.035f);
                    float inside = radii[i] * radii[i] - dist * dist;
                    float height = (inside > 0f ? MathF.Sqrt(inside) : -(dist - radii[i])) + bias[i];
                    if (height <= top) continue;
                    top = height;
                    float z = inside > 0f ? MathF.Sqrt(inside) / radii[i] : 0f;
                    float lit = (d.x * light.x + d.y * light.y) / radii[i] + z * 0.60f;
                    tono = M.Sat(0.42f + 0.52f * lit);
                    orden = 0.10f + 0.50f * M.Sat(1f - dist / radii[i]) + 0.34f * life[i];
                }
                return new Campo(sd, tono, orden, 0f);
            };
        }

        /// <summary>Hebra de humo: cinta en S que sube y se riza arriba.</summary>
        private static Func<V2, Campo> HebraDe(int seed, float mirror)
        {
            V2[] spine = Bezier(new V2(mirror * -0.1f, -0.76f), new V2(mirror * 0.55f, -0.3f), new V2(mirror * -0.6f, 0.2f), new V2(mirror * 0.16f, 0.5f), 16);
            V2[] curl = Bezier(new V2(mirror * 0.16f, 0.5f), new V2(mirror * 0.42f, 0.62f), new V2(mirror * 0.5f, 0.3f), new V2(mirror * 0.3f, 0.3f), 8);
            float[] radii = Perfil(16, t => 0.115f * MathF.Pow(MathF.Sin(M.Pi * M.Sat(0.05f + 0.95f * t * 0.92f)), 0.7f) + 0.004f);
            float[] curlRadii = Perfil(8, t => 0.07f * (1f - t) + 0.004f);
            return p =>
            {
                V2 q = Temblor(p, 0.015f, 3f, seed);
                float sd = Espina(q, spine, radii, out float t, out float lado);
                float sdCurl = Espina(q, curl, curlRadii, out float tc, out _);
                float all = Sdf.SmoothUnion(sd, sdCurl, 0.03f);
                float along = sdCurl < sd ? 0.9f + 0.1f * tc : t * 0.9f;
                return new Campo(all, M.Sat(0.5f + 0.45f * lado * -mirror), 0.08f + 0.78f * along + 0.1f * Dentro(all, 0.08f), 0f);
            };
        }

        // ------------------------------------------------------------------ trazos
        private static void Arco(V2 center, float radius, float fromDeg, float toDeg, int n, out V2[] pts)
        {
            pts = new V2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float angle = M.Lerp(fromDeg, toDeg, i / (float)n) * M.Pi / 180f;
                pts[i] = center + V2.Polar(angle, radius);
            }
        }

        /// <summary>
        /// Tajo: media luna gruesa en el centro, afilada delante y rota en hebras por detrás. El orden avanza a lo
        /// largo del arco, así que el material de trazo la dibuja y la borra como una ventana que corre.
        /// </summary>
        private static Func<V2, Campo> TajoDe(int seed)
        {
            V2 center = new V2(0f, -0.52f);
            float radius = 0.90f + 0.06f * (H(seed, 1) - 0.5f);
            Arco(center, radius, 163f, 18f, 22, out V2[] spine);
            float thick = 0.15f + 0.04f * H(seed, 2);
            float[] radii = Perfil(22, t => thick * MathF.Pow(MathF.Sin(M.Pi * M.Sat(t)), 0.62f) * M.Lerp(0.55f, 1f, M.Smooth(0f, 0.7f, t)) + 0.002f);
            Arco(center, radius + 0.075f, 172f, 112f - 20f * H(seed, 3), 10, out V2[] strandA);
            Arco(center, radius - 0.10f, 168f, 120f - 24f * H(seed, 4), 10, out V2[] strandB);
            Arco(center, radius + 0.02f, 176f, 150f, 6, out V2[] strandC);
            float[] thin = Perfil(10, t => 0.024f * MathF.Sin(M.Pi * M.Sat(0.1f + 0.9f * t)) + 0.002f);
            float[] thin6 = Perfil(6, t => 0.02f * MathF.Sin(M.Pi * M.Sat(0.1f + 0.9f * t)) + 0.002f);
            return p =>
            {
                float sd = Espina(p, spine, radii, out float t, out float lado);
                // Filo exterior limpio, interior mordido: se recorta por dentro con un círculo desplazado.
                float bite = -Sdf.Circle(p, center + new V2(0.03f, -0.07f), radius - 0.035f);
                float crescent = M.Max(sd, bite - 0.02f * Ruido.Value(p * 7f, seed));
                float strands = M.Min(Espina(p, strandA, thin, out float ta, out _), M.Min(Espina(p, strandB, thin, out float tb, out _), Espina(p, strandC, thin6, out _, out _)));
                float all = M.Min(crescent, strands);
                bool inStrand = strands < crescent;
                float along = inStrand ? 0.02f + 0.16f * M.Max(ta, tb) : 0.14f + 0.86f * t;
                float tono = inStrand ? 0.45f : Dentro(crescent, 0.085f) * (0.6f + 0.4f * t) + 0.08f * M.Sat(-lado);
                float orden = 0.05f + 0.83f * along + 0.10f * Dentro(all, 0.08f);
                float strand = !inStrand && M.Abs(lado + 0.15f) < 0.09f && t > 0.25f && t < 0.9f ? 1f : 0f;
                return new Campo(all, tono, orden, strand);
            };
        }

        /// <summary>Garra: tres tajos paralelos, el zarpazo del Juez.</summary>
        private static Func<V2, Campo> GarraDe(int seed)
        {
            var spines = new V2[3][];
            var radii = new float[3][];
            float[] offsets = { 0.30f, 0f, -0.30f };
            for (int i = 0; i < 3; i++)
            {
                Arco(new V2(0.06f * (i - 1), -0.62f + offsets[i]), 0.92f, 158f - 6f * i, 24f + 5f * i, 18, out spines[i]);
                float thick = i == 1 ? 0.10f : 0.082f;
                radii[i] = Perfil(18, t => thick * MathF.Pow(MathF.Sin(M.Pi * M.Sat(t)), 0.6f) * M.Lerp(0.4f, 1f, M.Smooth(0f, 0.75f, t)) + 0.002f);
            }
            return p =>
            {
                float sd = 1e9f, along = 0f;
                for (int i = 0; i < 3; i++)
                {
                    float d = Espina(p, spines[i], radii[i], out float t, out _);
                    if (d < sd) { sd = d; along = t; }
                }
                return new Campo(sd, Dentro(sd, 0.06f) * (0.55f + 0.45f * along), 0.05f + 0.85f * along + 0.08f * Dentro(sd, 0.05f), 0f);
            };
        }

        /// <summary>Estocada: lanza de luz hacia +X con dos hebras paralelas.</summary>
        private static Func<V2, Campo> EstocadaDe()
        {
            return p =>
            {
                float shaft = Sdf.Taper(p, new V2(-0.84f, 0f), new V2(0.30f, 0f), 0.006f, 0.10f);
                float tip = Sdf.Taper(p, new V2(0.30f, 0f), new V2(0.86f, 0f), 0.10f, 0.004f);
                float lance = M.Min(shaft, tip);
                float strands = M.Min(Sdf.Taper(p, new V2(-0.70f, 0.17f), new V2(0.20f, 0.13f), 0.004f, 0.022f), Sdf.Taper(p, new V2(-0.55f, -0.16f), new V2(0.28f, -0.13f), 0.004f, 0.02f));
                float all = M.Min(lance, strands);
                float along = M.Sat((p.x + 0.84f) / 1.7f);
                return new Campo(all, strands < lance ? 0.45f : Dentro(lance, 0.07f), 0.05f + 0.85f * along + 0.08f * Dentro(all, 0.06f), 0f);
            };
        }

        /// <summary>Brochazo: trazo de pincel seco, romo al empezar y deshilachado al acabar.</summary>
        private static Func<V2, Campo> BrochazoDe(int seed)
        {
            float tilt = (H(seed, 1) - 0.5f) * 0.10f;
            return p =>
            {
                float y = p.y - tilt * p.x - 0.05f * MathF.Sin(p.x * 2.2f + seed);
                float half = 0.17f + 0.045f * (Ruido.Value(new V2(p.x * 3f, seed), seed) - 0.5f) * 2f;
                half *= M.Smooth(-0.86f, -0.62f, p.x) * 0.25f + 0.75f;
                float sd = M.Max(M.Abs(y) - half, M.Abs(p.x) - 0.84f);
                // Cabeza roma: un borrón más ancho al principio.
                sd = M.Min(sd, Sdf.Circle(new V2(p.x, y), new V2(-0.70f, 0.0f), 0.19f));
                // Cerdas: el trazo se abre en hilos según avanza.
                float bristle = Ruido.Value(new V2(p.x * 0.9f + seed, y * 26f), seed + 2);
                float fray = M.Smooth(0.0f, 0.86f, p.x) * 0.80f + M.Smooth(-0.5f, 0.2f, p.x) * 0.12f;
                float cut = (fray - bristle) * 0.16f;
                float all = M.Max(sd, cut);
                float along = M.Sat((p.x + 0.86f) / 1.72f);
                float tono = 0.5f + (bristle > 0.6f ? 0.3f : 0f) - (y < -half * 0.4f ? 0.3f : 0f);
                return new Campo(all, tono, 0.04f + 0.9f * along, 0f);
            };
        }

        // ---------------------------------------------------------------- destellos
        /// <summary>Estrella de impacto: puntas desiguales (dos largas, el resto cortas), nunca un círculo.</summary>
        private static Func<V2, Campo> EstrellaDe(int seed)
        {
            int n = 7 + seed % 3;
            var tips = new V2[n];
            var width = new float[n];
            var rand = new float[n];
            int longA = seed % n, longB = (longA + n / 2 + (seed % 2)) % n;
            for (int i = 0; i < n; i++)
            {
                float angle = (i + (H(seed, i) - 0.5f) * 0.6f) * M.Tau / n + seed;
                float length = i == longA ? 0.86f : i == longB ? 0.74f : M.Lerp(0.30f, 0.56f, H(seed, i + 10));
                tips[i] = V2.Polar(angle, length);
                width[i] = i == longA || i == longB ? 0.105f : M.Lerp(0.085f, 0.13f, H(seed, i + 20));
                rand[i] = H(seed, i + 30);
            }
            return p =>
            {
                float sd = Sdf.Circle(p, new V2(0f, 0f), 0.15f);
                float r = 0.5f;
                for (int i = 0; i < n; i++)
                {
                    float d = Sdf.Taper(p, new V2(0f, 0f), tips[i], width[i], 0.002f);
                    if (d < sd) { sd = d; r = rand[i]; }
                }
                float dist = p.Length;
                return new Campo(sd, M.Sat(1.05f - dist / 0.5f), 0.12f + 0.66f * M.Sat(1f - dist / 0.86f) + 0.2f * r, 0f);
            };
        }

        /// <summary>Chispa: guion afilado por los dos lados, más gordo hacia delante (+X).</summary>
        private static Func<V2, Campo> ChispaDe()
        {
            return p =>
            {
                float sd = M.Min(Sdf.Taper(p, new V2(-0.84f, 0f), new V2(0.34f, 0f), 0.004f, 0.085f), Sdf.Taper(p, new V2(0.34f, 0f), new V2(0.84f, 0f), 0.085f, 0.004f));
                return new Campo(sd, Dentro(sd, 0.06f) * M.Sat(0.5f + p.x), 0.05f + 0.9f * M.Sat((p.x + 0.84f) / 1.68f), 0f);
            };
        }

        /// <summary>Línea de velocidad: muy fina, partida en dos guiones.</summary>
        private static Func<V2, Campo> LineaDe()
        {
            return p =>
            {
                float a = Sdf.Taper(p, new V2(-0.84f, 0f), new V2(-0.18f, 0f), 0.004f, 0.03f);
                float b = Sdf.Taper(p, new V2(-0.06f, 0f), new V2(0.84f, 0f), 0.034f, 0.004f);
                float sd = M.Min(a, b);
                return new Campo(sd, 0.9f, 0.05f + 0.9f * M.Sat((p.x + 0.84f) / 1.68f), 0f);
            };
        }

        /// <summary>Destello de cuatro puntas, la vertical más larga.</summary>
        private static Func<V2, Campo> DestelloDe()
        {
            return p =>
            {
                V2 a = new V2(M.Abs(p.x), M.Abs(p.y));
                float vertical = Sdf.Taper(a, new V2(0f, 0f), new V2(0f, 0.86f), 0.085f, 0.002f);
                float horizontal = Sdf.Taper(a, new V2(0f, 0f), new V2(0.46f, 0f), 0.075f, 0.002f);
                float sd = Sdf.SmoothUnion(Sdf.SmoothUnion(vertical, horizontal, 0.07f), Sdf.Circle(p, new V2(0f, 0f), 0.11f), 0.05f);
                float dist = p.Length;
                return new Campo(sd, M.Sat(1.1f - dist / 0.34f), 0.1f + 0.88f * M.Sat(1f - dist / 0.86f), 0f);
            };
        }

        /// <summary>Rombo de dos facetas.</summary>
        private static Func<V2, Campo> RomboDe()
        {
            return p =>
            {
                float sd = (M.Abs(p.x) / 0.42f + M.Abs(p.y) / 0.66f - 1f) * 0.354f;
                float facet = p.x * -0.55f + p.y * 0.8f > 0f ? 0.85f : 0.45f;
                return new Campo(sd, facet, 0.1f + 0.85f * Dentro(sd, 0.3f), 0f);
            };
        }

        /// <summary>Rayo: haz vertical que se afila hacia arriba.</summary>
        private static Func<V2, Campo> RayoDe()
        {
            return p =>
            {
                float sd = Sdf.Taper(p, new V2(0f, -0.84f), new V2(0f, 0.84f), 0.115f, 0.012f);
                return new Campo(sd, Dentro(sd, 0.07f), 0.05f + 0.9f * M.Sat((p.y + 0.84f) / 1.68f), 0f);
            };
        }

        // ------------------------------------------------------------------ sangre
        /// <summary>Mancha: borrón con dedos que acaban en gota y salpicaduras sueltas.</summary>
        private static Func<V2, Campo> ManchaDe(int seed)
        {
            int n = 7 + seed % 3;
            var tips = new V2[n];
            var drops = new float[n];
            for (int i = 0; i < n; i++)
            {
                float angle = (i + (H(seed, i) - 0.5f) * 0.8f) * M.Tau / n;
                float length = M.Lerp(0.34f, 0.74f, H(seed, i + 10) * H(seed, i + 10));
                tips[i] = V2.Polar(angle, length);
                drops[i] = 0.04f + 0.045f * H(seed, i + 20);
            }
            const int m = 5;
            var dots = new V2[m];
            var dotRadius = new float[m];
            for (int i = 0; i < m; i++)
            {
                dots[i] = V2.Polar(H(seed, i + 50) * M.Tau, 0.58f + 0.22f * H(seed, i + 60));
                dotRadius[i] = 0.025f + 0.035f * H(seed, i + 70);
            }
            return p =>
            {
                V2 q = Temblor(p, 0.03f, 2.4f, seed);
                float sd = Sdf.Circle(q, new V2(0f, 0f), 0.27f);
                for (int i = 0; i < n; i++)
                {
                    float finger = M.Min(Sdf.Taper(q, tips[i] * 0.3f, tips[i], 0.075f, 0.022f), Sdf.Circle(q, tips[i], drops[i]));
                    sd = Sdf.SmoothUnion(sd, finger, 0.07f);
                }
                for (int i = 0; i < m; i++) sd = M.Min(sd, Sdf.Circle(p, dots[i], dotRadius[i]));
                float shine = Sdf.Circle(q, new V2(-0.09f, 0.10f), 0.075f) < 0f ? 0.95f : 0.5f;
                float dist = p.Length;
                return new Campo(sd, sd > -0.03f ? 0.25f : shine, 0.08f + 0.55f * Dentro(sd, 0.2f) + 0.35f * M.Sat(1f - dist / 0.84f), 0f);
            };
        }

        /// <summary>Gota en lágrima, la cabeza hacia +X.</summary>
        private static Func<V2, Campo> GotaDe()
        {
            return p =>
            {
                float sd = M.Min(Sdf.Circle(p, new V2(0.52f, 0f), 0.20f), Sdf.Taper(p, new V2(0.50f, 0f), new V2(-0.82f, 0f), 0.185f, 0.004f));
                float shine = Sdf.Circle(p, new V2(0.5f, 0.07f), 0.06f) < 0f ? 0.95f : 0.5f;
                return new Campo(sd, sd > -0.035f ? 0.25f : shine, 0.05f + 0.9f * M.Sat((p.x + 0.82f) / 1.55f), 0f);
            };
        }

        /// <summary>Rociado: abanico de chorros desde la izquierda, cada uno acabado en gota.</summary>
        private static Func<V2, Campo> RociadoDe(int seed)
        {
            const int n = 7;
            var from = new V2[n];
            var to = new V2[n];
            var drop = new float[n];
            V2 origin = new V2(-0.82f, 0f);
            for (int i = 0; i < n; i++)
            {
                float angle = ((i / (float)(n - 1)) - 0.5f) * 1.0f + (H(seed, i) - 0.5f) * 0.16f;
                float start = 0.08f + 0.36f * H(seed, i + 10);
                float end = M.Lerp(0.75f, 1.62f, H(seed, i + 20));
                V2 dir = V2.Polar(angle);
                float limit = 0.84f;
                // Recorta el chorro para que su gota no salga de la celda.
                float maxLen = M.Min((limit - origin.x) / M.Max(0.2f, dir.x), dir.y != 0f ? (limit) / M.Abs(dir.y) : 9f) - 0.1f;
                end = M.Min(end, maxLen);
                from[i] = origin + dir * start;
                to[i] = origin + dir * end;
                drop[i] = 0.045f + 0.04f * H(seed, i + 30);
            }
            return p =>
            {
                float sd = 1e9f;
                for (int i = 0; i < n; i++)
                    sd = M.Min(sd, M.Min(Sdf.Taper(p, from[i], to[i], 0.012f, 0.05f), Sdf.Circle(p, to[i], drop[i])));
                float dist = (p - origin).Length;
                return new Campo(sd, sd > -0.022f ? 0.25f : 0.55f, 0.06f + 0.9f * M.Sat(dist / 1.66f), 0f);
            };
        }

        /// <summary>Grieta: ramas quebradas que salen del centro. El orden crece hacia fuera (se dibuja abriéndose).</summary>
        private static Func<V2, Campo> GrietaDe(int seed)
        {
            var a = new List<V2>();
            var b = new List<V2>();
            var ra = new List<float>();
            var rb = new List<float>();
            int branches = 5;
            for (int i = 0; i < branches; i++)
            {
                float angle = (i + (H(seed, i) - 0.5f) * 0.7f) * M.Tau / branches + seed;
                float length = M.Lerp(0.5f, 0.84f, H(seed, i + 10));
                V2 at = new V2(0f, 0f);
                const int steps = 4;
                for (int s = 0; s < steps; s++)
                {
                    float turn = (H(seed, i * 7 + s + 20) - 0.5f) * 1.1f;
                    V2 next = at + V2.Polar(angle + turn, length / steps);
                    if (next.Length > 0.84f) next = next.Normalized * 0.84f;
                    float r0 = 0.062f * (1f - s / (float)steps) + 0.006f, r1 = 0.062f * (1f - (s + 1) / (float)steps) + 0.004f;
                    a.Add(at); b.Add(next); ra.Add(r0); rb.Add(r1);
                    if (s > 0 && H(seed, i * 11 + s + 40) > 0.4f)
                    {
                        V2 twig = at + V2.Polar(angle + turn + (H(seed, i + s + 60) > 0.5f ? 1f : -1f) * 0.9f, 0.16f + 0.14f * H(seed, i + s + 70));
                        if (twig.Length > 0.84f) twig = twig.Normalized * 0.84f;
                        a.Add(at); b.Add(twig); ra.Add(r0 * 0.6f); rb.Add(0.003f);
                    }
                    at = next;
                }
            }
            V2[] from = a.ToArray(), to = b.ToArray();
            float[] r0s = ra.ToArray(), r1s = rb.ToArray();
            return p =>
            {
                float sd = Sdf.Circle(p, new V2(0f, 0f), 0.085f);
                for (int i = 0; i < from.Length; i++) sd = M.Min(sd, Sdf.Taper(p, from[i], to[i], r0s[i], r1s[i]));
                float dist = p.Length;
                return new Campo(sd, Dentro(sd, 0.045f), 0.04f + 0.92f * M.Sat(dist / 0.86f), sd < -0.022f ? 1f : 0f);
            };
        }

        // ----------------------------------------------------------------- materia
        private static V2[] PoligonoIrregular(int seed, int n, float rx, float ry, float jitter)
        {
            var v = new V2[n];
            for (int i = 0; i < n; i++)
            {
                float angle = (i + (H(seed, i) - 0.5f) * 0.7f) * M.Tau / n + seed * 0.37f;
                float k = 1f - jitter * H(seed, i + 10);
                v[i] = new V2(MathF.Cos(angle) * rx * k, MathF.Sin(angle) * ry * k);
            }
            return v;
        }

        /// <summary>Esquirla: polígono alargado de dos facetas planas.</summary>
        private static Func<V2, Campo> EsquirlaDe(int seed)
        {
            V2[] poly = PoligonoIrregular(seed, 5, 0.84f, 0.30f, 0.35f);
            V2 a = poly[0], b = poly[2];
            return p =>
            {
                float sd = Sdf.Polygon(p, poly);
                float facet = V2.Cross(b - a, p - a) > 0f ? 0.85f : 0.42f;
                return new Campo(sd, facet, 0.1f + 0.85f * Dentro(sd, 0.2f), 0f);
            };
        }

        /// <summary>Cascote: trozo de piedra de tres facetas.</summary>
        private static Func<V2, Campo> CascoteDe(int seed)
        {
            V2[] poly = PoligonoIrregular(seed, 7, 0.74f, 0.66f, 0.3f);
            V2 hub = new V2(-0.06f, 0.08f);
            return p =>
            {
                float sd = Sdf.Polygon(p, poly);
                V2 d = p - hub;
                float angle = MathF.Atan2(d.y, d.x);
                float facet = angle > 0.5f && angle < 2.7f ? 0.9f : angle <= 0.5f && angle > -1.5f ? 0.2f : 0.55f;
                return new Campo(sd, facet, 0.1f + 0.85f * Dentro(sd, 0.35f), 0f);
            };
        }

        /// <summary>Pluma u hoja: lente con nervio y dos muescas.</summary>
        private static Func<V2, Campo> PlumaDe(float mirror)
        {
            return p =>
            {
                V2 q = new V2(p.x * mirror - 0.10f * p.y * p.y, p.y);
                float sd = M.Max(Sdf.Circle(q, new V2(0.66f, 0f), 0.96f), Sdf.Circle(q, new V2(-0.66f, 0f), 0.96f));
                float notch = M.Min(Sdf.Triangle(q, new V2(0.34f, 0.10f), new V2(0.08f, 0.02f), new V2(0.34f, -0.06f)), Sdf.Triangle(q, new V2(0.30f, -0.26f), new V2(0.06f, -0.30f), new V2(0.26f, -0.42f)));
                sd = M.Max(sd, -notch);
                float vein = M.Abs(q.x) < 0.02f && M.Abs(q.y) < 0.56f ? 1f : 0f;
                return new Campo(sd, q.x < 0f ? 0.85f : 0.45f, 0.1f + 0.5f * Dentro(sd, 0.2f) + 0.35f * M.Sat((q.y + 0.7f) / 1.4f), vein);
            };
        }

        /// <summary>Cruz de curación con los brazos ensanchados.</summary>
        private static Func<V2, Campo> CruzDe()
        {
            return p =>
            {
                V2 a = new V2(M.Abs(p.x), M.Abs(p.y));
                float vertical = Sdf.Taper(a, new V2(0f, 0f), new V2(0f, 0.58f), 0.13f, 0.19f);
                float horizontal = Sdf.Taper(a, new V2(0f, 0f), new V2(0.58f, 0f), 0.13f, 0.19f);
                float sd = M.Min(vertical, horizontal);
                return new Campo(sd, Dentro(sd, 0.12f), 0.1f + 0.85f * Dentro(sd, 0.2f), 0f);
            };
        }

        // ---------------------------------------------------------------- emblemas
        /// <summary>Escudo heráldico partido en dos tonos, con filete y cruz.</summary>
        private static Func<V2, Campo> EscudoDe()
        {
            return p =>
            {
                float sd = M.Max(M.Abs(p.x) - 0.52f, p.y - 0.66f);
                if (p.y < 0.12f)
                    sd = M.Max(sd, M.Max(Sdf.Circle(p, new V2(-0.52f, 0.12f), 1.04f), Sdf.Circle(p, new V2(0.52f, 0.12f), 1.04f)));
                float cross = M.Min(Sdf.Box(p, new V2(0f, -0.04f), new V2(0.07f, 0.40f)), Sdf.Box(p, new V2(0f, 0.14f), new V2(0.28f, 0.07f)));
                float tono = cross < 0f ? 0.95f : p.x < 0f ? 0.55f : 0.22f;
                float filete = sd < -0.085f && sd > -0.115f ? 1f : 0f;
                return new Campo(sd, tono, 0.1f + 0.6f * Dentro(sd, 0.3f) + 0.28f * M.Sat((p.y + 0.8f) / 1.5f), filete);
            };
        }

        /// <summary>Candado: cuerpo, arco y ojo de cerradura.</summary>
        private static Func<V2, Campo> CandadoDe()
        {
            return p =>
            {
                float body = Sdf.RoundBox(p, new V2(0f, -0.26f), new V2(0.46f, 0.38f), 0.09f);
                float arc = M.Abs(Sdf.Circle(p, new V2(0f, 0.18f), 0.31f)) - 0.085f;
                if (p.y < 0.12f) arc = M.Min(Sdf.Box(p, new V2(-0.31f, 0.06f), new V2(0.085f, 0.14f)), Sdf.Box(p, new V2(0.31f, 0.06f), new V2(0.085f, 0.14f)));
                float sd = M.Min(body, arc);
                float key = M.Min(Sdf.Circle(p, new V2(0f, -0.2f), 0.09f), Sdf.Taper(p, new V2(0f, -0.2f), new V2(0f, -0.44f), 0.04f, 0.07f));
                float tono = key < 0f ? 0.05f : body < 0f ? (p.y > -0.02f ? 0.9f : 0.5f) : 0.5f;
                return new Campo(sd, tono, 0.1f + 0.85f * Dentro(sd, 0.2f), 0f);
            };
        }

        /// <summary>Espada del Juez, la punta hacia abajo.</summary>
        private static Func<V2, Campo> EspadaDe()
        {
            V2[] blade = { new V2(-0.10f, 0.30f), new V2(0.10f, 0.30f), new V2(0.085f, -0.58f), new V2(0f, -0.86f), new V2(-0.085f, -0.58f) };
            return p =>
            {
                float sdBlade = Sdf.Polygon(p, blade);
                float guard = M.Min(Sdf.Taper(p, new V2(-0.36f, 0.36f), new V2(0.36f, 0.36f), 0.06f, 0.06f), M.Min(Sdf.Circle(p, new V2(-0.38f, 0.33f), 0.085f), Sdf.Circle(p, new V2(0.38f, 0.33f), 0.085f)));
                float grip = Sdf.Box(p, new V2(0f, 0.55f), new V2(0.05f, 0.17f));
                float pommel = Sdf.Circle(p, new V2(0f, 0.76f), 0.095f);
                float sd = M.Min(M.Min(sdBlade, guard), M.Min(grip, pommel));
                float tono = sdBlade < guard && sdBlade < grip ? (p.x < 0f ? 0.92f : 0.5f) : 0.55f;
                return new Campo(sd, tono, 0.08f + 0.88f * M.Sat((0.86f - p.y) / 1.72f), M.Abs(p.x) < 0.012f && p.y < 0.26f && p.y > -0.6f ? 1f : 0f);
            };
        }

        /// <summary>Esquina: cantonera en L con rombo, para enmarcar al objetivo de un ataque.</summary>
        private static Func<V2, Campo> EsquinaDe()
        {
            return p =>
            {
                V2 corner = new V2(-0.60f, 0.60f);
                float horizontal = Sdf.Taper(p, corner, new V2(0.42f, 0.60f), 0.10f, 0.055f);
                float vertical = Sdf.Taper(p, corner, new V2(-0.60f, -0.42f), 0.10f, 0.055f);
                float gem = (M.Abs(p.x - corner.x) + M.Abs(p.y - corner.y) - 0.20f) * 0.707f;
                float sd = M.Min(M.Min(horizontal, vertical), gem);
                return new Campo(sd, gem < 0f ? 0.9f : 0.5f, 0.1f + 0.85f * M.Sat(1f - (p - corner).Length / 1.1f), 0f);
            };
        }

        /// <summary>Flecha: cheurón hacia +X.</summary>
        private static Func<V2, Campo> FlechaDe()
        {
            return p =>
            {
                float sd = M.Min(Sdf.Taper(p, new V2(-0.36f, 0.62f), new V2(0.52f, 0f), 0.06f, 0.13f), Sdf.Taper(p, new V2(-0.36f, -0.62f), new V2(0.52f, 0f), 0.06f, 0.13f));
                return new Campo(sd, Dentro(sd, 0.09f), 0.1f + 0.85f * M.Sat((p.x + 0.5f) / 1.1f), 0f);
            };
        }

        /// <summary>Runas angulosas para sellos y casillas.</summary>
        private static Func<V2, Campo> RunaDe(int kind)
        {
            V2[][] strokes;
            switch (kind)
            {
                case 0: strokes = new[] { new[] { new V2(-0.1f, -0.7f), new V2(-0.1f, 0.7f) }, new[] { new V2(-0.1f, 0.3f), new V2(0.42f, 0.66f) }, new[] { new V2(-0.1f, -0.06f), new V2(0.42f, 0.3f) } }; break;
                case 1: strokes = new[] { new[] { new V2(0f, 0.7f), new V2(-0.42f, 0.2f) }, new[] { new V2(-0.42f, 0.2f), new V2(0.4f, -0.7f) }, new[] { new V2(0f, 0.7f), new V2(0.42f, 0.2f) }, new[] { new V2(0.42f, 0.2f), new V2(-0.4f, -0.7f) } }; break;
                default: strokes = new[] { new[] { new V2(0.3f, 0.7f), new V2(-0.3f, 0.2f) }, new[] { new V2(-0.3f, 0.2f), new V2(0.3f, -0.2f) }, new[] { new V2(0.3f, -0.2f), new V2(-0.3f, -0.7f) } }; break;
            }
            return p =>
            {
                float sd = 1e9f;
                foreach (V2[] s in strokes) sd = M.Min(sd, Sdf.Taper(p, s[0], s[1], 0.085f, 0.065f));
                return new Campo(sd, Dentro(sd, 0.06f), 0.1f + 0.85f * M.Sat((p.y + 0.8f) / 1.6f), 0f);
            };
        }

        /// <summary>Ojo rasgado con pupila vertical: los ojos rojos que miran desde la oscuridad.</summary>
        private static Func<V2, Campo> OjoDe()
        {
            return p =>
            {
                float sd = M.Max(Sdf.Circle(p, new V2(0f, 0.62f), 0.98f), Sdf.Circle(p, new V2(0f, -0.62f), 0.98f));
                float pupil = M.Max(Sdf.Circle(p, new V2(0.5f, 0f), 0.58f), Sdf.Circle(p, new V2(-0.5f, 0f), 0.58f));
                return new Campo(sd, pupil < 0f ? 0.05f : Dentro(sd, 0.16f), 0.1f + 0.85f * Dentro(sd, 0.3f), 0f);
            };
        }

        /// <summary>Cristal: aguja hexagonal de tres facetas con la punta hacia arriba.</summary>
        private static Func<V2, Campo> CristalDe(int seed)
        {
            float lean = (H(seed, 1) - 0.5f) * 0.3f;
            V2[] poly = { new V2(-0.22f, -0.8f), new V2(0.22f, -0.8f), new V2(0.30f + lean, 0.28f), new V2(lean * 1.4f, 0.84f), new V2(-0.30f + lean, 0.28f) };
            return p =>
            {
                float sd = Sdf.Polygon(p, poly);
                float mid = lean * (p.y + 0.8f) / 1.64f;
                float tono = p.x - mid < -0.08f ? 0.9f : p.x - mid < 0.10f ? 0.55f : 0.2f;
                return new Campo(sd, tono, 0.1f + 0.85f * M.Sat((p.y + 0.8f) / 1.64f), 0f);
            };
        }

        /// <summary>Eslabón de cadena visto de frente.</summary>
        private static Func<V2, Campo> EslabonDe()
        {
            return p =>
            {
                float sd = M.Abs(Sdf.RoundBox(p, new V2(0f, 0f), new V2(0.70f, 0.40f), 0.38f)) - 0.11f;
                return new Campo(sd, p.y > 0.08f ? 0.85f : 0.4f, 0.5f, 0f);
            };
        }

        /// <summary>Disco con un mordisco: el destello de dos cuadros de un golpe (nunca perfecto).</summary>
        private static Func<V2, Campo> DiscoDe()
        {
            return p =>
            {
                V2 q = Temblor(p, 0.03f, 1.8f, 5);
                float sd = Sdf.Circle(q, new V2(0f, 0f), 0.76f);
                float dist = p.Length;
                return new Campo(sd, M.Sat(1.2f - dist / 0.6f), 0.1f + 0.85f * M.Sat(dist / 0.8f), 0f);
            };
        }

        /// <summary>Aro fino y roto: sólo como acento puntual (onda en el suelo), nunca como efecto principal.</summary>
        private static Func<V2, Campo> AnilloDe()
        {
            return p =>
            {
                float angle = MathF.Atan2(p.y, p.x);
                float width = 0.03f + 0.025f * Ruido.Value(new V2(angle * 2.2f, 3f), 8);
                float sd = M.Abs(p.Length - 0.76f) - width;
                float gaps = Ruido.Value(new V2(angle * 3.1f + 10f, 1f), 21);
                if (gaps > 0.74f) sd = M.Max(sd, 0.02f);
                return new Campo(sd, 0.8f, 0.1f + 0.85f * Ruido.Value(new V2(angle * 1.7f, 2f), 4), 0f);
            };
        }

        /// <summary>Hoja de luz: gajo ancho para columnas y pétalos (base abajo).</summary>
        private static Func<V2, Campo> HojaDe()
        {
            V2[] spine = Bezier(new V2(0f, -0.8f), new V2(0.1f, -0.3f), new V2(-0.08f, 0.3f), new V2(0.04f, 0.84f), 12);
            float[] radii = Perfil(12, t => 0.26f * MathF.Pow(MathF.Sin(M.Pi * M.Sat(0.04f + 0.96f * t)), 0.9f) + 0.003f);
            return p =>
            {
                float sd = Espina(p, spine, radii, out float t, out float lado);
                return new Campo(sd, Dentro(sd, 0.16f) * (1f - 0.3f * t), 0.06f + 0.6f * t + 0.3f * M.Sat(0.5f + 0.5f * lado), M.Abs(lado) < 0.07f && t > 0.1f && t < 0.8f ? 1f : 0f);
            };
        }

        /// <summary>Punto redondo: mota, pavesa lejana, gota pequeña.</summary>
        private static Func<V2, Campo> PuntoDe()
        {
            return p =>
            {
                float sd = Sdf.Circle(p, new V2(0f, 0f), 0.6f);
                return new Campo(sd, Dentro(sd, 0.45f), 0.1f + 0.85f * Dentro(sd, 0.6f), 0f);
            };
        }
    }
}
