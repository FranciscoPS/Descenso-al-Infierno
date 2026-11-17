// Estilo: paleta del primer nivel (abismo teal con oro y carmesí) y los gestos de dibujo que dan el aspecto de
// lámina entintada: línea de tinta de grosor irregular, tonos planos en escalones y luz y sombra en filetes.
using System;

namespace DescensoCartas3D.Arte
{
    public static class Paleta
    {
        // Tinta y sombras: nunca negro puro, siempre el matiz de la escena muy oscuro.
        public static readonly Col Tinta = Col.Hex("0B1F1E");
        public static readonly Col TintaSuave = Col.Hex("14322F");

        // Piedra de la losa (de clara a oscura) y piedra del borde.
        public static readonly Col[] Piedra = { Col.Hex("7FA37A"), Col.Hex("6E946E"), Col.Hex("5E8462"), Col.Hex("4F7456") };
        public static readonly Col[] PiedraSello = { Col.Hex("8FB38A"), Col.Hex("7FA57E"), Col.Hex("6F9672") };
        public static readonly Col[] PiedraBorde = { Col.Hex("3B6351"), Col.Hex("315546"), Col.Hex("27473A") };
        public static readonly Col PiedraLuz = Col.Hex("A6D3AE");
        public static readonly Col PiedraHueco = Col.Hex("17362F");

        // Roca del abismo.
        public static readonly Col[] Roca = { Col.Hex("2E6A66"), Col.Hex("1F4D4C"), Col.Hex("123634"), Col.Hex("0A2424") };

        // Acentos.
        public static readonly Col Cian = Col.Hex("5BE8DA");
        public static readonly Col CianClaro = Col.Hex("C9FFF6");
        public static readonly Col Oro = Col.Hex("D9A441");
        public static readonly Col OroClaro = Col.Hex("F6D98A");
        public static readonly Col OroOscuro = Col.Hex("7A5A1E");
        public static readonly Col Carmesi = Col.Hex("B3122F");
        public static readonly Col CarmesiOscuro = Col.Hex("5E0A1F");
        public static readonly Col CarmesiClaro = Col.Hex("E8414F");
        public static readonly Col Marfil = Col.Hex("F3E7CF");
    }

    public static class Trazo
    {
        /// <summary>
        /// Cobertura de una línea de tinta: <paramref name="distance"/> y <paramref name="width"/> en unidades del
        /// dibujo, <paramref name="px"/> el tamaño de un píxel. El grosor respira con un ruido lento para que no
        /// parezca trazada con regla.
        /// </summary>
        public static float Linea(float distance, float width, float px, V2 at, float breathe = 0.35f, int seed = 3)
        {
            float w = width * (1f - breathe * 0.5f + breathe * Ruido.Value(at * 2.3f, seed));
            return M.Sat((w * 0.5f - M.Abs(distance)) / px + 0.5f);
        }

        /// <summary>Relleno con antialias de una forma dada por su distancia con signo en unidades del dibujo.</summary>
        public static float Relleno(float distance, float px) => M.Sat(0.5f - distance / px);

        /// <summary>Elige un tono plano de una rampa (0 = claro) a partir de un valor continuo en [0,1].</summary>
        public static Col Tono(Col[] ramp, float t) => ramp[M.Step(t, ramp.Length)];

        /// <summary>Tiembla un punto: el pulso de la mano. Amplitud en unidades del dibujo.</summary>
        public static V2 Pulso(V2 p, float amplitude, float frequency = 1.7f, int seed = 11)
        {
            return p + new V2(Ruido.Fbm(p * frequency, 3, seed) - 0.5f, Ruido.Fbm(p * frequency + new V2(31.7f, 17.3f), 3, seed + 5) - 0.5f) * (amplitude * 2f);
        }
    }
}
