using System;
using System.Collections.Generic;
using DescensoCartas3D.Vfx;
using UnityEditor;
using UnityEngine;
using Celda = DescensoCartas3D.Arte.Vfx;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Cada efecto con volumen, uno por momento del combate y por quién lo hace, y su sitio en el catálogo. La
    /// infraestructura (mallas, materiales, capas) está en VfxVolumenBuilder.cs. Cada efecto cuenta lo que pasa:
    /// <list type="bullet">
    /// <item>El Mago (arcano): reúne energía en un orbe que lanza envuelto en dos hebras; estalla en humo violeta con
    /// núcleo ardiente y esquirlas de cristal. Pacto Arcano: un sello se dibuja bajo él, su sangre sube a un orbe (el
    /// precio) y el poder vuelve a él.</item>
    /// <item>El Ahorcado (luz): la luz baja sobre él y lanza una lanza de luz; el impacto es un haz que cae del cielo.
    /// Ofrenda: una columna de luz, almas de luz verde que vuelan a cada aliado y una espiral de curación en cada uno.</item>
    /// <item>El Golem (piedra): arranca una roca de la mesa y la lanza en parábola; revienta en cascotes que rebotan y
    /// polvo. Muralla de Piedra: pisotón con runas, una onda de tierra hacia el aliado y losas que brotan alrededor.</item>
    /// <item>El Juez (sangre): una espada carmesí que vuela de punta y se clava; carga un vórtice oscuro y estalla. Su mazo
    /// rompe casillas.</item>
    /// <item>Lo que le pasa a quien recibe: sangre o icor en la dirección del golpe, una cúpula que se agrieta al bloquear,
    /// la cúpula del escudo, la espiral de la curación, la muerte (humo, ceniza, el alma que sube y la carta tachada).</item>
    /// </list>
    /// </summary>
    public static partial class VfxVolumenBuilder
    {
        // Paleta de lectura de los efectos.
        private static readonly Color Crema = Hex("FFF4DE");
        private static readonly Color Polvo = Hex("E4DCC8"), PolvoOscuro = Hex("A49C88");
        private static readonly Color Lila = Hex("F0D8FF"), Magenta = Hex("FF6CE8"), Violeta = Hex("B46CFF");
        private static readonly Color Oro = Hex("FFD86A"), OroClaro = Hex("FFF4D6");
        private static readonly Color Verde = Hex("6CF2A8"), VerdeClaro = Hex("D8FFE8");
        private static readonly Color Hielo = Hex("A8DCFF"), HieloClaro = Hex("E6F6FF");
        private static readonly Color Rojo = Hex("E0182A"), RojoClaro = Hex("FF6A5C"), CremaRoja = Hex("FFE0C8");
        private static readonly Color Cian = Hex("5BE8DA");

        private static Mesh[] Guijarros => new[] { Malla("Vfx_Roca_A"), Malla("Vfx_Roca_B"), Malla("Vfx_Roca_C") };
        private static Mesh[] Losas => new[] { Malla("Vfx_Losa_A"), Malla("Vfx_Losa_B"), Malla("Vfx_Losa_C") };

        private static void CrearEfectos()
        {
            CrearGolem();
            CrearMago();
            CrearAhorcado();
            CrearJuez();
            CrearReacciones();
            CrearCadenas();
            CrearDesprendimiento();
            CrearMartillo();
        }

        // ================================================================ ayudas
        /// <summary>El cuadro del golpe: una estrella blanca de dos cuadros sobre un resplandor.</summary>
        private static void Fogonazo(Transform r, Vector3 en, Color color, float tam, float retardo = 0f)
        {
            Destello(r, "Fogonazo_Luz", color, tam * 1.6f, 0.16f, en, retardo);
            new CapaV(r, "Fogonazo_Estrella", M("MV_Cel_Chispas"), 45, Flujo.Cel).Tiempo(0.2f, false, retardo).Rafaga(1).Vida(0.1f, 0.1f).Tam(tam, tam)
                .Celdas(Celda.Estrella, 3).Giro(0f, 360f).Tinte(Color.white).Erosion(0.6f).Crece(0f, 1f, 1f, 0.7f).En(en);
        }

        /// <summary>Trazos de velocidad que corren por la mesa desde el golpe (el cuadro de impacto, en 3D).</summary>
        private static void Rafagas(Transform r, Color a, Color b, int cantidad, float rapidez, float y = 0.08f, float tam = 0.32f)
        {
            new CapaV(r, "Rafagas", M("MV_Cel_Chispas"), 42, Flujo.Cel).Rafaga(cantidad).Vida(0.12f, 0.22f).Tam(tam * 0.7f, tam).Circulo(0.14f, 0f)
                .Rapidez(rapidez * 0.7f, rapidez).En(0f, y, 0f).Celdas(Celda.Linea).Estirado(4f).Tinte(a, b).Freno(4f).Erosion(0.3f);
        }

        /// <summary>Guijarros que saltan de la mesa alrededor de la carta y rebotan.</summary>
        private static void GuijarrosQueSaltan(Transform r, Transform suelo, int cantidad, float radio, float retardo = 0f, int ciclos = 1)
        {
            new CapaV(r, "Guijarros", M("MV_Roca"), 18, Flujo.Malla).Malla(Guijarros).Tiempo(0.5f, false, retardo).Rafaga(Mathf.Max(1, cantidad / ciclos), 0f, ciclos, 0.13f)
                .Vida(0.6f, 0.9f).Tam(0.035f, 0.08f).Circulo(radio, 0.6f).Rapidez(0.2f, 0.8f).En(0f, 0.03f, 0f)
                .Velocidad(new Vector3(0f, 1.3f, 0f), new Vector3(0f, 2.4f, 0f)).Gravedad(0.95f).Rebote(suelo, 0.3f, 0.25f).Giro3D()
                .RotaEjes(-420f, 420f).Mundo().EncogeAlFinal(0.75f);
        }

        /// <summary>Polvo a ras de mesa que corre hacia fuera.</summary>
        private static void PolvoRasante(Transform r, int cantidad, float radio, float rapidez, float retardo = 0f, float tam = 0.4f)
        {
            new CapaV(r, "Rasante", M("MV_Humo_Polvo"), 11, Flujo.Volumen).Tiempo(0.3f, false, retardo).Rafaga(cantidad).Vida(0.65f, 1.05f).Tam(tam * 0.6f, tam)
                .Circulo(radio, 0.2f).Rapidez(rapidez * 0.7f, rapidez).En(0f, 0.06f, 0f).Velocidad(new Vector3(0f, 0.05f, 0f), new Vector3(0f, 0.25f, 0f))
                .Freno(4f).Giro(0f, 360f).Crece(0f, 0.5f, 0.4f, 1f, 1f, 1.3f).Erosion(0.3f);
        }

        /// <summary>Una grieta tumbada en la mesa que se abre trazándose y se borra despacio.</summary>
        private static void Grieta(Transform r, float tam, float vida, float retardo = 0f)
        {
            Transform plano = Tumbado(r, "Grieta", 0.006f);
            new CapaV(plano, "Grieta", M("MV_Cel_Grieta"), -15, Flujo.Cel).Tiempo(0.2f, false, retardo).Rafaga(1).Vida(vida, vida).Tam(tam, tam)
                .Celdas(Celda.Grieta, 2).Giro(0f, 360f).Erosion(0.75f).Alineacion(ParticleSystemRenderSpace.Local);
        }

        // ================================================================== Golem
        private static void CrearGolem()
        {
            Efecto("Vol_Golem_Anticipacion", r =>
            {
                // Arranca de la mesa la roca que va a lanzar: la mesa se raja, la roca sale girando despacio entre
                // guijarros que saltan y polvo.
                Transform suelo = Suelo(r);
                Grieta(r, 1f, 1.3f);
                new CapaV(r, "Roca", M("MV_Roca"), 20, Flujo.Malla).Malla(Malla("Vfx_Roca_Grande")).Tiempo(0.3f).Rafaga(1).Vida(0.72f, 0.72f).Tam(0.5f, 0.5f)
                    .Giro3D().RotaEjes(-80f, 80f).En(0f, -0.25f, 0f).Sube(0.85f, 0.85f).Crece(0f, 0.3f, 0.3f, 1f, 1f, 1f);
                GuijarrosQueSaltan(r, suelo, 12, 0.5f, 0f, 3);
                new CapaV(r, "Polvo", M("MV_Humo_Polvo"), 10, Flujo.Volumen).Tiempo(0.5f).Rafaga(4, 0f, 3, 0.13f).Vida(0.6f, 0.9f).Tam(0.24f, 0.42f)
                    .Circulo(0.42f, 0.3f).Rapidez(0.25f, 0.6f).Velocidad(new Vector3(0f, 0.15f, 0f), new Vector3(0f, 0.45f, 0f)).Freno(2.5f).Giro(0f, 360f)
                    .Crece(0f, 0.55f, 0.4f, 1f, 1f, 1.25f).Erosion(0.3f).En(0f, 0.04f, 0f);
            }, false, 1.4f);

            Efecto("Vol_Golem_Disparo", r =>
            {
                // Al soltarla: el golpe de polvo del lanzamiento y los guijarros que caen de la roca.
                Transform suelo = Suelo(r);
                PolvoRasante(r, 9, 0.3f, 2.2f, 0f, 0.42f);
                new CapaV(r, "Guijarros", M("MV_Roca"), 18, Flujo.Malla).Malla(Guijarros).Rafaga(7).Vida(0.6f, 0.9f).Tam(0.03f, 0.07f).Esfera(0.2f)
                    .Rapidez(0.3f, 1f).Gravedad(1f).Rebote(suelo, 0.3f, 0.25f).Giro3D().RotaEjes(-400f, 400f).Mundo().EncogeAlFinal(0.75f).En(0f, 0.55f, 0f);
            }, true);

            Proyectil("Vol_Golem_Roca", (cabeza, raiz) =>
            {
                // La roca en vuelo: piedra de verdad que rueda en el aire y suelta polvo y guijarros.
                Pieza(cabeza, "Roca", Malla("Vfx_Roca_Grande"), M("MV_Roca_Cabeza"), 0.5f);
                new CapaV(raiz, "Polvo", M("MV_Humo_Polvo"), 10, Flujo.Volumen).Bucle().PorDistancia(7f).Vida(0.35f, 0.6f).Tam(0.14f, 0.26f).Giro(0f, 360f)
                    .Crece(0f, 0.6f, 1f, 1.4f).Erosion(0.25f).Ruido(0.25f).Mundo().Max(80);
                new CapaV(raiz, "Guijarros", M("MV_Roca"), 18, Flujo.Malla).Malla(Guijarros).Bucle().PorDistancia(3.5f).Vida(0.5f, 0.8f).Tam(0.025f, 0.055f)
                    .Gravedad(1f).Giro3D().RotaEjes(-400f, 400f).Mundo().EncogeAlFinal(0.7f).Max(40);
            }, false, new Vector3(380f, 230f, 120f), 1.35f, 0.55f, 0.8f);

            Efecto("Vol_Golem_Impacto", r =>
            {
                // La roca revienta contra el objetivo: el cuadro del golpe, trazos de polvo por la mesa, cascotes que
                // saltan y rebotan, una nube de polvo, polvo a ras de mesa y la mesa rajada. Ni fuego ni chispas.
                Transform suelo = Suelo(r);
                var golpe = new Vector3(0f, 0.32f, 0f);
                Fogonazo(r, golpe, Crema, 1.1f);
                Rafagas(r, Polvo, PolvoOscuro, 12, 9f);
                new CapaV(r, "Rocas", M("MV_Roca"), 22, Flujo.Malla).Malla(Guijarros).Rafaga(16).Vida(1.2f, 1.7f).Tam(0.1f, 0.24f).Rapidez(2.2f, 4.6f)
                    .Cono(60f, 0.14f, new Vector3(-55f, 90f, 0f)).En(golpe).Gravedad(1.5f).Rebote(suelo, 0.32f, 0.25f).Giro3D().RotaEjes(-520f, 520f)
                    .Mundo().EncogeAlFinal(0.82f);
                new CapaV(r, "Grava", M("MV_Roca"), 21, Flujo.Malla).Malla(Guijarros).Rafaga(18).Vida(0.8f, 1.2f).Tam(0.03f, 0.07f).Rapidez(3.5f, 7f)
                    .Esfera(0.1f).En(golpe).Gravedad(1.4f).Rebote(suelo, 0.3f, 0.2f).Giro3D().RotaEjes(-700f, 700f).Mundo().EncogeAlFinal(0.75f);
                new CapaV(r, "Nube", M("MV_Humo_Polvo"), 12, Flujo.Volumen).Rafaga(8).Vida(1f, 1.45f).Tam(0.4f, 0.7f).Rapidez(0.5f, 1.3f).Esfera(0.22f)
                    .En(golpe).Velocidad(new Vector3(0f, 0.15f, 0f), new Vector3(0f, 0.4f, 0f)).Freno(3.2f).Giro(0f, 360f)
                    .Crece(0f, 0.5f, 0.3f, 1f, 1f, 1.35f).Erosion(0.35f);
                PolvoRasante(r, 18, 0.3f, 3.6f, 0f, 0.45f);
                Grieta(r, 1.5f, 1.9f);
            }, true);

            Efecto("Vol_Golem_Pisoton", r =>
            {
                // Muralla de Piedra, el lanzamiento: el Golem pisa fuerte, la mesa se raja, se encienden runas cian en el
                // suelo alrededor y el polvo corre a ras de mesa.
                Transform suelo = Suelo(r);
                Grieta(r, 1.7f, 1.6f);
                PolvoRasante(r, 20, 0.32f, 3.2f, 0f, 0.42f);
                GuijarrosQueSaltan(r, suelo, 14, 0.55f);
                Transform plano = Tumbado(r, "Runas", 0.015f);
                new CapaV(plano, "Runas", M("MV_Cel_Runa"), 24, Flujo.Cel).Tiempo(0.35f, false, 0.05f).PorSegundo(20f).Vida(1.1f, 1.3f).Tam(0.2f, 0.28f)
                    .CirculoPlano(0.82f, 0f).Celdas(Celda.Runa, 3).Erosion(0.6f, 0.15f).Alineacion(ParticleSystemRenderSpace.Local).Max(12);
                LuzSuelo(r, new Color(Cian.r, Cian.g, Cian.b, 0.7f), 2.6f, 1.3f, 0.05f, 0.2f);
            }, false, 1.8f);

            Proyectil("Vol_Golem_Onda", (cabeza, raiz) =>
            {
                // La muralla viaja hasta el aliado: puntas de piedra que brotan de la mesa a su paso, polvo y guijarros.
                new CapaV(raiz, "Puas", M("MV_Losa"), 20, Flujo.Malla).Malla(Losas).Bucle().PorDistancia(8f).Vida(0.5f, 0.65f)
                    .Tam3(new Vector3(0.22f, 0.22f, 0.22f), new Vector3(0.34f, 0.42f, 0.34f)).GiroEjes(new Vector3(-12f, 0f, -12f), new Vector3(12f, 360f, 12f))
                    .CreceEjes(new[] { 0f, 1f, 1f, 1f }, new[] { 0f, 0f, 0.2f, 1.1f, 0.35f, 1f, 0.7f, 1f, 1f, 0f }, new[] { 0f, 1f, 1f, 1f }).Mundo().Max(40)
                    .Alineacion(ParticleSystemRenderSpace.World);
                new CapaV(raiz, "Polvo", M("MV_Humo_Polvo"), 10, Flujo.Volumen).Bucle().PorDistancia(9f).Vida(0.45f, 0.75f).Tam(0.16f, 0.3f).Giro(0f, 360f)
                    .Velocidad(new Vector3(0f, 0.1f, 0f), new Vector3(0f, 0.35f, 0f)).Crece(0f, 0.6f, 1f, 1.3f).Erosion(0.3f).Mundo().Max(60);
            }, false, Vector3.zero, 0f, 0.02f, 0.8f, new AnimationCurve(new Keyframe(0f, 0f, 1f, 1f), new Keyframe(1f, 1f, 1f, 1f)));

            Efecto("Vol_Golem_Muralla", r =>
            {
                // El escudo de la muralla en cada carta: losas de piedra brotan de la mesa a su alrededor, polvo en su pie,
                // y una cúpula azul (el escudo) queda un momento antes de que las losas se hundan.
                Transform suelo = Suelo(r);
                new CapaV(r, "Losas", M("MV_Losa"), 20, Flujo.Malla).Malla(Losas).Rafaga(7).Vida(1.5f, 1.6f)
                    .Tam3(new Vector3(0.85f, 0.5f, 0.85f), new Vector3(1.15f, 0.8f, 1.15f)).Circulo(0.62f, 0f).Rapidez(0f, 0f)
                    .GiroEjes(new Vector3(-10f, 0f, -10f), new Vector3(10f, 360f, 10f))
                    .CreceEjes(new[] { 0f, 1f, 1f, 1f }, new[] { 0f, 0f, 0.07f, 1.12f, 0.14f, 1f, 0.8f, 1f, 1f, 0f }, new[] { 0f, 1f, 1f, 1f })
                    .Alineacion(ParticleSystemRenderSpace.Local);
                PolvoRasante(r, 16, 0.6f, 1.1f, 0f, 0.36f);
                GuijarrosQueSaltan(r, suelo, 12, 0.62f);
                // La piedra queda encantada: destellos cian que recorren las losas mientras protegen.
                new CapaV(r, "Destellos", M("MV_Cel_Runa"), 30, Flujo.Cel).Tiempo(0.9f, false, 0.2f).PorSegundo(14f).Vida(0.3f, 0.5f).Tam(0.12f, 0.2f)
                    .Circulo(0.62f, 0f).Rapidez(0f, 0f).En(0f, 0.35f, 0f).Celdas(Celda.Destello).Erosion(0.3f).Crece(0f, 0.3f, 0.2f, 1.1f, 1f, 0.5f).Max(16);
                LuzSuelo(r, new Color(0.45f, 0.95f, 0.95f, 0.6f), 2.2f, 1.2f, 0.1f, 0.2f);
            }, true, 1.8f);
        }

        // =================================================================== Mago
        private static void CrearMago()
        {
            var centro = new Vector3(0f, 0.62f, 0f);

            Efecto("Vol_Mago_Anticipacion", r =>
            {
                // Reúne el poder: motas arcanas caen en espiral hacia su mano y forman un orbe que hierve.
                new CapaV(r, "Nucleo", M("MV_Energia_Nucleo"), 23, Flujo.Malla).Malla(Malla("Vfx_Orbe")).Rafaga(1).Vida(0.74f, 0.74f).Tam(0.2f, 0.2f).En(centro)
                    .Crece(0f, 0.1f, 0.8f, 1f, 1f, 1f).Erosion(0.97f);
                new CapaV(r, "Remolino", M("MV_Humo_ArcanoBrillo"), 18, Flujo.Volumen).Tiempo(0.62f).PorSegundo(34f).Vida(0.28f, 0.38f).Tam(0.14f, 0.24f)
                    .Esfera(0.12f, 0.5f).En(centro).Orbital(new Vector3(0f, 6f, 0f), new Vector3(0f, 8f, 0f)).Giro(0f, 360f).Crece(0f, 0.4f, 1f, 1f).Erosion(0.4f).Max(40);
                Destello(r, "Halo", new Color(0.75f, 0.45f, 1f, 0.75f), 1.2f, 0.76f, centro).Fundido(0.85f).Crece(0f, 0.2f, 1f, 1f);
                new CapaV(r, "Motas", M("MV_Humo_ArcanoBrillo"), 17, Flujo.Volumen).Tiempo(0.5f).PorSegundo(48f).Vida(0.4f, 0.5f).Tam(0.05f, 0.1f)
                    .Esfera(0.9f, 0.05f).En(centro).Radial(-2.1f, -1.8f).Orbital(new Vector3(0f, 2.8f, 0f), new Vector3(0f, 3.6f, 0f)).Erosion(0.5f).Giro(0f, 360f);
                new CapaV(r, "Chispas", M("MV_Cel_Chispas"), 40, Flujo.Cel).Tiempo(0.6f).Rafaga(3, 0.15f, 4, 0.12f).Vida(0.12f, 0.2f).Tam(0.12f, 0.2f)
                    .Esfera(0.25f, 0.3f).En(centro).Rapidez(1.5f, 3f).Celdas(Celda.Chispa).Estirado(2.6f).Tinte(Lila, Magenta).Erosion(0.3f);
                LuzSuelo(r, new Color(0.65f, 0.35f, 1f, 0.55f), 1.7f, 0.8f, 0f, 0.7f);
            }, false, 1.1f);

            Efecto("Vol_Mago_Disparo", r =>
            {
                // Suelta el orbe: el cuadro del disparo, humo arcano empujado hacia el objetivo y chispas.
                Fogonazo(r, centro, new Color(0.85f, 0.6f, 1f, 1f), 0.8f);
                new CapaV(r, "Humo", M("MV_Humo_Arcano"), 10, Flujo.Volumen).Rafaga(8).Vida(0.4f, 0.65f).Tam(0.18f, 0.32f).Cono(30f, 0.08f, new Vector3(0f, 90f, 0f))
                    .Rapidez(1.4f, 3f).En(centro).Freno(4f).Giro(0f, 360f).Crece(0f, 0.6f, 0.4f, 1f, 1f, 1.25f).Erosion(0.3f);
                new CapaV(r, "Chispas", M("MV_Cel_Chispas"), 40, Flujo.Cel).Rafaga(10).Vida(0.15f, 0.3f).Tam(0.12f, 0.2f).Cono(35f, 0.05f, new Vector3(0f, 90f, 0f))
                    .Rapidez(3f, 6f).En(centro).Celdas(Celda.Chispa).Estirado(3f).Tinte(Lila, Magenta).Freno(3f).Erosion(0.3f);
            }, true);

            Proyectil("Vol_Mago_Orbe", (cabeza, raiz) =>
            {
                // Un orbe de energía arcana que hierve (núcleo blanco y humo brillante que gira sobre el eje del vuelo), con
                // dos hebras que se le enroscan; deja humo violeta y motas.
                Pieza(cabeza, "Nucleo", Malla("Vfx_Orbe"), M("MV_Energia_Nucleo"), 0.18f);
                new CapaV(cabeza, "Cuerpo", M("MV_Humo_ArcanoBrillo"), 18, Flujo.Volumen).Bucle().PorSegundo(46f).Vida(0.22f, 0.3f).Tam(0.16f, 0.27f)
                    .Esfera(0.08f).Orbital(new Vector3(8f, 0f, 0f), new Vector3(10f, 0f, 0f)).Giro(0f, 360f).Crece(0f, 0.6f, 1f, 1f).Erosion(0.3f).Precalentar().Max(40);
                new CapaV(cabeza, "Halo", M("MV_Resplandor"), 0, Flujo.Cel).Bucle().PorSegundo(12f).Vida(0.2f, 0.2f).Tam(1f, 1f)
                    .Tinte(new Color(0.75f, 0.4f, 1f, 0.75f)).Fundido(0.3f);
                Transform espiral = Hijo(cabeza, "Espiral", Vector3.zero);
                espiral.gameObject.AddComponent<VfxGiro>().gradosPorSegundo = new Vector3(1080f, 0f, 0f);
                for (int lado = -1; lado <= 1; lado += 2)
                {
                    Transform hebra = Hijo(espiral, lado < 0 ? "Hebra_A" : "Hebra_B", new Vector3(0f, 0.2f * lado, 0f));
                    new CapaV(hebra, "Estela", M("MV_Resplandor"), 24, Flujo.Cel).Bucle().PorDistancia(45f).Vida(0.22f, 0.22f).Tam(0.09f, 0.09f)
                        .Mundo().Estela(M("MV_Estela_Arcano")).Max(120);
                }
                new CapaV(raiz, "Humo", M("MV_Humo_ArcanoOscuro"), 10, Flujo.Volumen).Bucle().PorDistancia(9f).Vida(0.35f, 0.6f).Tam(0.14f, 0.26f).Giro(0f, 360f)
                    .Crece(0f, 0.7f, 1f, 1.35f).Erosion(0.25f).Ruido(0.2f).Mundo().Max(100);
                new CapaV(raiz, "Motas", M("MV_Cel_Chispas"), 30, Flujo.Cel).Bucle().PorDistancia(14f).Vida(0.3f, 0.5f).Tam(0.04f, 0.08f).Celdas(Celda.Punto)
                    .Tinte(Lila, Magenta).Ruido(0.4f, 1.2f).Erosion(0.4f).Mundo().Max(100);
            }, true, Vector3.zero, 0.45f, 0.62f, 0.6f, new AnimationCurve(new Keyframe(0f, 0f, 0f, 1.3f), new Keyframe(1f, 1f, 1f, 0f)));

            Efecto("Vol_Mago_Impacto", r =>
            {
                // El orbe estalla como una bola de fuego arcana: un núcleo brillante que se consume enseguida dentro de
                // humo violeta que crece, esquirlas de cristal que saltan y rebotan, chispas, trazos por la mesa y motas
                // que suben; la mesa se tiñe de violeta un instante.
                Transform suelo = Suelo(r);
                var golpe = new Vector3(0f, 0.36f, 0f);
                Fogonazo(r, golpe, new Color(0.85f, 0.6f, 1f, 1f), 0.95f);
                Rafagas(r, Lila, Magenta, 12, 10f);
                new CapaV(r, "Nucleo", M("MV_Humo_ArcanoBrillo"), 13, Flujo.Volumen).Rafaga(7).Vida(0.28f, 0.42f).Tam(0.4f, 0.6f).Esfera(0.15f).En(golpe)
                    .Rapidez(0.6f, 1.4f).Freno(4f).Giro(0f, 360f).Crece(0f, 0.6f, 0.4f, 1f, 1f, 1.1f).Erosion(0.15f);
                new CapaV(r, "Humo", M("MV_Humo_ArcanoOscuro"), 12, Flujo.Volumen).Tiempo(0.2f, false, 0.03f).Rafaga(12).Vida(0.9f, 1.3f).Tam(0.35f, 0.6f)
                    .Esfera(0.18f).En(golpe).Rapidez(1.2f, 2.4f).Velocidad(new Vector3(0f, 0.1f, 0f), new Vector3(0f, 0.35f, 0f)).Freno(3.2f).Giro(0f, 360f)
                    .Crece(0f, 0.5f, 0.3f, 1f, 1f, 1.4f).Erosion(0.35f);
                new CapaV(r, "Cristales", M("MV_Cristal_Arcano"), 21, Flujo.Malla).Malla(Malla("Vfx_Esquirla")).Rafaga(10).Vida(1f, 1.4f).Tam(0.12f, 0.22f)
                    .Esfera(0.12f).En(golpe).Rapidez(2.5f, 5.5f).Gravedad(1f).Rebote(suelo, 0.35f, 0.2f).Giro3D().RotaEjes(-600f, 600f).Mundo().EncogeAlFinal(0.78f);
                new CapaV(r, "Chispas", M("MV_Cel_Chispas"), 40, Flujo.Cel).Rafaga(18).Vida(0.18f, 0.35f).Tam(0.14f, 0.24f).Esfera(0.1f).En(golpe)
                    .Rapidez(4f, 8f).Celdas(Celda.Chispa).Estirado(3f).Tinte(Color.white, Magenta).Freno(3f).Gravedad(0.3f).Erosion(0.3f);
                new CapaV(r, "Motas", M("MV_Humo_ArcanoBrillo"), 30, Flujo.Volumen).Tiempo(0.3f, false, 0.2f).Rafaga(12).Vida(0.8f, 1.4f).Tam(0.05f, 0.1f)
                    .Esfera(0.5f).En(golpe).Velocidad(new Vector3(0f, 0.35f, 0f), new Vector3(0f, 0.9f, 0f)).Ruido(0.35f, 1f).Erosion(0.5f).Giro(0f, 360f);
                LuzSuelo(r, new Color(0.7f, 0.4f, 1f, 0.8f), 2.4f, 0.6f);
            }, true);

            Efecto("Vol_Mago_Pacto", r =>
            {
                // Pacto Arcano, el lanzamiento: el sello del pacto se dibuja en la mesa bajo el Mago, una columna arcana se
                // levanta, runas suben a su alrededor y la energía gira hacia arriba.
                Transform plano = Tumbado(r, "Sello", 0.014f);
                new CapaV(plano, "Sello", M("MV_Sello_Arcano"), -12, Flujo.Cel).Rafaga(1).Vida(1.55f, 1.55f).Tam(1.95f, 1.95f).Rota(28f, 28f)
                    .Erosion(0.85f).Alineacion(ParticleSystemRenderSpace.Local);
                new CapaV(r, "Columna", M("MV_Energia_ArcanoColumna"), 22, Flujo.Malla).Malla(Malla("Vfx_Pilar")).Tiempo(0.3f, false, 0.3f).Rafaga(1).Vida(1.2f, 1.2f)
                    .Tam3(new Vector3(0.95f, 1.7f, 0.95f), new Vector3(0.95f, 1.7f, 0.95f)).Alineacion(ParticleSystemRenderSpace.Local)
                    .CreceEjes(new[] { 0f, 1f, 1f, 1f }, new[] { 0f, 0f, 0.15f, 1f, 1f, 1f }, new[] { 0f, 1f, 1f, 1f }).Erosion(0.75f);
                new CapaV(r, "Runas", M("MV_Cel_Arcano"), 26, Flujo.Cel).Tiempo(0.5f, false, 0.35f).PorSegundo(16f).Vida(1f, 1.3f).Tam(0.18f, 0.26f).Circulo(0.78f, 0f)
                    .Rapidez(0f, 0f).Velocidad(new Vector3(0f, 0.35f, 0f), new Vector3(0f, 0.6f, 0f)).En(0f, 0.12f, 0f).Celdas(Celda.Runa, 3).Erosion(0.6f, 0.15f).Max(10);
                new CapaV(r, "Motas", M("MV_Humo_ArcanoBrillo"), 18, Flujo.Volumen).Tiempo(1.2f, false, 0.2f).PorSegundo(30f).Vida(0.8f, 1.1f).Tam(0.05f, 0.1f)
                    .Circulo(0.55f, 0.3f).Rapidez(0f, 0.1f).Velocidad(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1f, 0f)).Orbital(new Vector3(0f, 2f, 0f), new Vector3(0f, 3f, 0f))
                    .Erosion(0.5f).Giro(0f, 360f).En(0f, 0.08f, 0f).Max(60);
                LuzSuelo(r, new Color(0.65f, 0.35f, 1f, 0.7f), 2.6f, 1.5f, 0f, 0.15f);
            }, false, 1.8f);

            var arriba = new Vector3(0f, 1.05f, 0f);
            Efecto("Vol_Mago_Precio", r =>
            {
                // El precio del pacto: la sangre del Mago sube en espiral hasta un orbe rojo violáceo sobre él, que crece
                // y se cierra. No es un golpe: es su vida entregada al hechizo.
                new CapaV(r, "Sangre", M("MV_Humo_Sangre"), 14, Flujo.Volumen).Tiempo(0.55f).PorSegundo(60f).Vida(0.6f, 0.75f).Tam(0.08f, 0.15f)
                    .Circulo(0.36f, 0.5f).Rapidez(0f, 0.05f).Velocidad(new Vector3(0f, 1.3f, 0f), new Vector3(0f, 1.7f, 0f)).Orbital(new Vector3(0f, 3f, 0f), new Vector3(0f, 3.6f, 0f))
                    .Radial(-0.45f, -0.3f).En(0f, 0.05f, 0f).Giro(0f, 360f).Erosion(0.6f).Max(40);
                new CapaV(r, "Gotas", M("MV_Cel_Sangre"), 36, Flujo.Cel).Tiempo(0.45f).PorSegundo(26f).Vida(0.5f, 0.65f).Tam(0.07f, 0.12f).Circulo(0.32f, 0.6f)
                    .Rapidez(0f, 0f).Velocidad(new Vector3(0f, 1.5f, 0f), new Vector3(0f, 1.9f, 0f)).Radial(-0.5f, -0.35f).En(0f, 0.05f, 0f).Celdas(Celda.Gota)
                    .Estirado(2f).Tinte(Rojo, Hex("8C0A1C")).Erosion(0.6f).Max(20);
                new CapaV(r, "Orbe", M("MV_Energia_Pacto"), 23, Flujo.Malla).Malla(Malla("Vfx_Orbe")).Rafaga(1).Vida(1f, 1f).Tam(0.5f, 0.5f).En(arriba)
                    .Crece(0f, 0f, 0.55f, 1f, 0.75f, 1.15f, 0.9f, 0f, 1f, 0f).Erosion(0.97f);
                new CapaV(r, "Hervor", M("MV_Humo_Sangre"), 15, Flujo.Volumen).Tiempo(0.7f, false, 0.15f).PorSegundo(30f).Vida(0.25f, 0.35f).Tam(0.16f, 0.26f)
                    .Esfera(0.12f, 0.5f).En(arriba).Orbital(new Vector3(0f, 6f, 0f), new Vector3(0f, 8f, 0f)).Giro(0f, 360f).Crece(0f, 0.5f, 1f, 1f).Erosion(0.35f).Max(30);
                Destello(r, "Halo", new Color(1f, 0.25f, 0.55f, 0.7f), 1.5f, 0.9f, arriba).Fundido(0.7f).Crece(0f, 0.2f, 0.8f, 1f, 1f, 0.3f);
                Fogonazo(r, arriba, new Color(1f, 0.6f, 0.9f, 1f), 0.9f, 0.82f);
                LuzSuelo(r, new Color(0.9f, 0.2f, 0.45f, 0.6f), 1.8f, 1.1f, 0f, 0.4f);
            }, false, 1.6f);

            Efecto("Vol_Mago_Poder", r =>
            {
                // El poder del pacto vuelve al Mago (+N a su próximo ataque): la energía cae sobre él desde arriba, un sello
                // pequeño se marca bajo su carta y un remolino arcano lo envuelve un momento.
                new CapaV(r, "Caida", M("MV_Humo_ArcanoBrillo"), 18, Flujo.Volumen).Tiempo(0.4f).PorSegundo(55f).Vida(0.35f, 0.45f).Tam(0.06f, 0.12f)
                    .Esfera(0.9f, 0.05f).En(0f, 0.9f, 0f).Radial(-2.6f, -2.2f).Erosion(0.5f).Giro(0f, 360f).Max(40);
                Transform plano = Tumbado(r, "Sello", 0.014f);
                new CapaV(plano, "Sello", M("MV_Sello_Poder"), -12, Flujo.Cel).Tiempo(0.2f, false, 0.3f).Rafaga(1).Vida(1f, 1f).Tam(1.15f, 1.15f).Rota(-60f, -60f)
                    .Erosion(0.7f).Alineacion(ParticleSystemRenderSpace.Local);
                new CapaV(r, "Remolino", M("MV_Humo_Arcano"), 16, Flujo.Volumen).Tiempo(0.9f, false, 0.35f).PorSegundo(26f).Vida(0.5f, 0.7f).Tam(0.12f, 0.2f)
                    .Circulo(0.45f, 0.1f).Rapidez(0f, 0f).Velocidad(new Vector3(0f, 0.3f, 0f), new Vector3(0f, 0.6f, 0f)).Orbital(new Vector3(0f, 4f, 0f), new Vector3(0f, 5f, 0f))
                    .Giro(0f, 360f).Erosion(0.4f).En(0f, 0.1f, 0f).Max(40);
                Fogonazo(r, new Vector3(0f, 0.35f, 0f), new Color(0.9f, 0.7f, 1f, 1f), 0.9f, 0.32f);
                LuzSuelo(r, new Color(0.65f, 0.35f, 1f, 0.6f), 1.8f, 1.1f, 0.3f, 0.2f);
            }, false, 1.6f);
        }

        // =============================================================== Ahorcado
        private static void CrearAhorcado()
        {
            var mano = new Vector3(0f, 0.6f, 0f);

            Efecto("Vol_Ahorcado_Anticipacion", r =>
            {
                // La luz baja sobre el Ahorcado: motas doradas caen hacia él y un haz fino lo une al cielo.
                new CapaV(r, "Luz_Cae", M("MV_Humo_Luz"), 18, Flujo.Volumen).Tiempo(0.55f).PorSegundo(40f).Vida(0.55f, 0.7f).Tam(0.05f, 0.1f)
                    .Circulo(0.5f, 0.5f).Rapidez(0f, 0f).En(0f, 1.5f, 0f).Velocidad(new Vector3(0f, -2.2f, 0f), new Vector3(0f, -1.6f, 0f)).Radial(-0.5f, -0.3f)
                    .Erosion(0.5f).Giro(0f, 360f).Max(40);
                new CapaV(r, "Haz", M("MV_Energia_Luz"), 22, Flujo.Malla).Malla(Malla("Vfx_Pilar")).Rafaga(1).Vida(0.76f, 0.76f)
                    .Tam3(new Vector3(0.24f, 1.8f, 0.24f), new Vector3(0.24f, 1.8f, 0.24f)).Alineacion(ParticleSystemRenderSpace.Local)
                    .CreceEjes(new[] { 0f, 1f, 1f, 1f }, new[] { 0f, 0f, 0.5f, 1f, 1f, 1f }, new[] { 0f, 1f, 1f, 1f }).Erosion(0.92f);
                Destello(r, "Halo", new Color(1f, 0.85f, 0.45f, 0.7f), 1.1f, 0.76f, mano).Fundido(0.85f).Crece(0f, 0.2f, 1f, 1f);
                LuzSuelo(r, new Color(1f, 0.85f, 0.4f, 0.55f), 1.6f, 0.8f, 0f, 0.7f);
            }, false, 1.1f);

            Efecto("Vol_Ahorcado_Disparo", r =>
            {
                // Suelta la lanza: el cuadro del disparo, rayos de luz hacia el objetivo y motas.
                Fogonazo(r, mano, new Color(1f, 0.92f, 0.6f, 1f), 0.8f);
                new CapaV(r, "Rayos", M("MV_Cel_Luz"), 30, Flujo.Cel).Rafaga(8).Vida(0.15f, 0.28f).Tam(0.2f, 0.32f).Cono(25f, 0.05f, new Vector3(0f, 90f, 0f))
                    .Rapidez(4f, 8f).En(mano).Celdas(Celda.Linea).Estirado(4f).Freno(4f).Erosion(0.3f);
                new CapaV(r, "Motas", M("MV_Humo_Luz"), 18, Flujo.Volumen).Rafaga(8).Vida(0.3f, 0.5f).Tam(0.08f, 0.14f).Cono(40f, 0.06f, new Vector3(0f, 90f, 0f))
                    .Rapidez(1.5f, 3f).En(mano).Freno(4f).Giro(0f, 360f).Erosion(0.4f);
            }, true);

            Proyectil("Vol_Ahorcado_Lanza", (cabeza, raiz) =>
            {
                // Una lanza de luz que vuela recta y rápida, con núcleo blanco, estela dorada y destellos.
                Pieza(cabeza, "Lanza", Malla("Vfx_Lanza"), M("MV_Energia_LuzLanza"), 1.6f);
                Pieza(cabeza, "Nucleo", Malla("Vfx_Lanza"), M("MV_Energia_LuzNucleo"), 1f, new Vector3(-0.1f, 0f, 0f));
                new CapaV(cabeza, "Halo", M("MV_Resplandor"), 0, Flujo.Cel).Bucle().PorSegundo(12f).Vida(0.2f, 0.2f).Tam(1.1f, 1.1f)
                    .Tinte(new Color(1f, 0.85f, 0.45f, 0.7f)).Fundido(0.3f).En(-0.3f, 0f, 0f);
                Transform cola = Hijo(cabeza, "Cola", new Vector3(-0.75f, 0f, 0f));
                new CapaV(cola, "Estela", M("MV_Resplandor"), 24, Flujo.Cel).Bucle().PorDistancia(40f).Vida(0.22f, 0.22f).Tam(0.24f, 0.24f).Mundo()
                    .Estela(M("MV_Estela_Luz")).Max(120);
                new CapaV(raiz, "Destellos", M("MV_Cel_Luz"), 30, Flujo.Cel).Bucle().PorDistancia(12f).Vida(0.3f, 0.5f).Tam(0.1f, 0.18f).Celdas(Celda.Destello)
                    .Erosion(0.3f).Crece(0f, 0.4f, 0.25f, 1.1f, 1f, 0.5f).Mundo().Max(80);
            }, true, Vector3.zero, 0.15f, 0.55f, 0.6f, new AnimationCurve(new Keyframe(0f, 0f, 0.6f, 0.6f), new Keyframe(1f, 1f, 1.6f, 0f)));

            Efecto("Vol_Ahorcado_Impacto", r =>
            {
                // El castigo de la luz: un haz cae del cielo sobre el objetivo, el cuadro del golpe, esquirlas de luz que
                // saltan, destellos, trazos dorados por la mesa y plumas de luz que bajan despacio.
                Fogonazo(r, new Vector3(0f, 0.34f, 0f), new Color(1f, 0.95f, 0.7f, 1f), 1.3f);
                new CapaV(r, "Haz", M("MV_Energia_Luz"), 22, Flujo.Malla).Malla(Malla("Vfx_Pilar")).Rafaga(1).Vida(0.36f, 0.36f)
                    .Tam3(new Vector3(0.42f, 3.4f, 0.42f), new Vector3(0.42f, 3.4f, 0.42f)).Alineacion(ParticleSystemRenderSpace.Local)
                    .CreceEjes(new[] { 0f, 1.3f, 0.15f, 1f, 1f, 0.15f }, new[] { 0f, 1f, 1f, 1f }, new[] { 0f, 1.3f, 0.15f, 1f, 1f, 0.15f }).Erosion(0.5f);
                Rafagas(r, OroClaro, Oro, 12, 10f);
                new CapaV(r, "Esquirlas", M("MV_Energia_LuzLanza"), 23, Flujo.Malla).Malla(Malla("Vfx_Lanza")).Rafaga(8).Vida(0.35f, 0.5f).Tam(0.25f, 0.42f).Esfera(0.12f)
                    .En(0f, 0.34f, 0f).Rapidez(2.5f, 4.5f).Giro3D().Erosion(0.4f).Mundo();
                new CapaV(r, "Destellos", M("MV_Cel_Luz"), 30, Flujo.Cel).Tiempo(0.4f).Rafaga(4, 0f, 3, 0.1f).Vida(0.4f, 0.6f).Tam(0.16f, 0.3f).Esfera(0.6f)
                    .En(0f, 0.35f, 0f).Celdas(Celda.Destello).Erosion(0.3f).Crece(0f, 0.3f, 0.2f, 1.15f, 1f, 0.5f);
                new CapaV(r, "Plumas", M("MV_Cel_Luz"), 32, Flujo.Cel).Tiempo(0.3f, false, 0.08f).Rafaga(6).Vida(1.2f, 1.6f).Tam(0.12f, 0.2f).Esfera(0.5f)
                    .En(0f, 0.7f, 0f).Rapidez(0.3f, 0.9f).Celdas(Celda.Pluma, 2).Giro(0f, 360f).Rota(-90f, 90f).Gravedad(0.06f).Freno(2.5f).Ruido(0.3f, 0.8f)
                    .Erosion(0.6f).Mundo();
                LuzSuelo(r, new Color(1f, 0.85f, 0.45f, 0.85f), 2.4f, 0.6f);
            }, true);

            Efecto("Vol_Ahorcado_Ofrenda", r =>
            {
                // Ofrenda, el lanzamiento: una columna de luz cae sobre el Ahorcado, la luz baja en motas y la mesa se
                // ilumina a su alrededor.
                new CapaV(r, "Columna", M("MV_Energia_Luz"), 22, Flujo.Malla).Malla(Malla("Vfx_Pilar")).Rafaga(1).Vida(1.4f, 1.4f)
                    .Tam3(new Vector3(0.95f, 2.8f, 0.95f), new Vector3(0.95f, 2.8f, 0.95f)).Alineacion(ParticleSystemRenderSpace.Local)
                    .CreceEjes(new[] { 0f, 1f, 1f, 1f }, new[] { 0f, 0f, 0.1f, 1f, 1f, 1f }, new[] { 0f, 1f, 1f, 1f }).Erosion(0.8f);
                new CapaV(r, "Interior", M("MV_Energia_Luz"), 23, Flujo.Malla).Malla(Malla("Vfx_Pilar")).Tiempo(0.2f, false, 0.05f).Rafaga(1).Vida(1.2f, 1.2f)
                    .Tam3(new Vector3(0.4f, 2.6f, 0.4f), new Vector3(0.4f, 2.6f, 0.4f)).Alineacion(ParticleSystemRenderSpace.Local)
                    .CreceEjes(new[] { 0f, 1f, 1f, 1f }, new[] { 0f, 0f, 0.1f, 1f, 1f, 1f }, new[] { 0f, 1f, 1f, 1f }).Erosion(0.75f);
                new CapaV(r, "Luz_Cae", M("MV_Humo_Luz"), 18, Flujo.Volumen).Tiempo(1f).PorSegundo(36f).Vida(0.7f, 0.9f).Tam(0.05f, 0.1f).Circulo(0.5f, 0.6f)
                    .Rapidez(0f, 0f).En(0f, 2.2f, 0f).Velocidad(new Vector3(0f, -2.6f, 0f), new Vector3(0f, -2f, 0f)).Erosion(0.5f).Giro(0f, 360f).Max(60);
                new CapaV(r, "Destellos", M("MV_Cel_Luz"), 30, Flujo.Cel).Tiempo(1f, false, 0.2f).PorSegundo(10f).Vida(0.5f, 0.7f).Tam(0.12f, 0.22f).Circulo(0.55f)
                    .Rapidez(0f, 0f).Velocidad(new Vector3(0f, 0.4f, 0f), new Vector3(0f, 0.8f, 0f)).En(0f, 0.2f, 0f).Celdas(Celda.Destello).Erosion(0.3f)
                    .Crece(0f, 0.3f, 0.2f, 1.1f, 1f, 0.5f).Max(20);
                LuzSuelo(r, new Color(1f, 0.9f, 0.55f, 0.75f), 2.8f, 1.5f, 0f, 0.12f);
            }, false, 1.8f);

            Proyectil("Vol_Ahorcado_Alma", (cabeza, raiz) =>
            {
                // La ofrenda viaja a cada aliado: un alma de luz verde dorada que flota en arco y deja estela.
                Pieza(cabeza, "Alma", Malla("Vfx_Orbe"), M("MV_Energia_CuracionOrbe"), 0.2f);
                new CapaV(cabeza, "Cuerpo", M("MV_Humo_Curacion"), 18, Flujo.Volumen).Bucle().PorSegundo(30f).Vida(0.22f, 0.3f).Tam(0.12f, 0.2f).Esfera(0.06f)
                    .Orbital(new Vector3(7f, 0f, 0f), new Vector3(9f, 0f, 0f)).Giro(0f, 360f).Crece(0f, 0.6f, 1f, 1f).Erosion(0.3f).Precalentar().Max(30);
                new CapaV(cabeza, "Halo", M("MV_Resplandor"), 0, Flujo.Cel).Bucle().PorSegundo(12f).Vida(0.2f, 0.2f).Tam(0.8f, 0.8f)
                    .Tinte(new Color(0.5f, 1f, 0.7f, 0.7f)).Fundido(0.3f);
                Transform cola = Hijo(cabeza, "Cola", Vector3.zero);
                new CapaV(cola, "Estela", M("MV_Resplandor"), 24, Flujo.Cel).Bucle().PorDistancia(40f).Vida(0.3f, 0.3f).Tam(0.12f, 0.12f).Mundo()
                    .Estela(M("MV_Estela_Curacion")).Max(120);
                new CapaV(raiz, "Motas", M("MV_Humo_Curacion"), 18, Flujo.Volumen).Bucle().PorDistancia(12f).Vida(0.4f, 0.6f).Tam(0.04f, 0.08f)
                    .Velocidad(new Vector3(0f, 0.2f, 0f), new Vector3(0f, 0.5f, 0f)).Erosion(0.4f).Giro(0f, 360f).Mundo().Max(60);
            }, true, Vector3.zero, 0.7f, 0.45f, 0.7f);

            Efecto("Vol_Ahorcado_Sanacion", r =>
            {
                // La ofrenda llega: luz dorada que baja desde arriba y la curación de siempre (espiral, motas, cruces).
                CuracionEnCarta(r);
                new CapaV(r, "Luz_Cae", M("MV_Humo_Luz"), 19, Flujo.Volumen).Tiempo(0.5f).PorSegundo(30f).Vida(0.45f, 0.6f).Tam(0.05f, 0.09f).Circulo(0.4f, 0.6f)
                    .Rapidez(0f, 0f).En(0f, 1.5f, 0f).Velocidad(new Vector3(0f, -2.6f, 0f), new Vector3(0f, -2f, 0f)).Erosion(0.5f).Giro(0f, 360f).Max(30);
                Destello(r, "Halo", new Color(1f, 0.88f, 0.5f, 0.6f), 1.3f, 0.9f, new Vector3(0f, 0.45f, 0f)).Fundido(0.3f);
            }, false, 1.9f);
        }

        /// <summary>
        /// Una curación sobre una carta: hebras de luz verde que suben girando a su alrededor (cada una deja su estela),
        /// motas que ascienden, cruces que brotan y la mesa iluminada en verde.
        /// </summary>
        private static void CuracionEnCarta(Transform r)
        {
            new CapaV(r, "Hebras", M("MV_Resplandor"), 22, Flujo.Cel).Tiempo(0.6f).Rafaga(3, 0f, 2, 0.22f).Vida(0.95f, 1.15f).Tam(0.13f, 0.13f)
                .Circulo(0.46f, 0f).Rapidez(0f, 0f).Velocidad(new Vector3(0f, 0.9f, 0f), new Vector3(0f, 1.3f, 0f))
                .Orbital(new Vector3(0f, 3.6f, 0f), new Vector3(0f, 4.6f, 0f)).En(0f, 0.04f, 0f).Erosion(0.6f)
                .EstelaPorParticula(M("MV_Estela_Curacion"), 0.4f).Max(12);
            new CapaV(r, "Motas", M("MV_Humo_Curacion"), 18, Flujo.Volumen).Tiempo(0.8f).PorSegundo(30f).Vida(0.8f, 1.2f).Tam(0.05f, 0.1f).Circulo(0.42f, 0.6f)
                .Rapidez(0f, 0.05f).Velocidad(new Vector3(0f, 0.6f, 0f), new Vector3(0f, 1.2f, 0f)).En(0f, 0.05f, 0f).Erosion(0.5f).Giro(0f, 360f).Max(40);
            new CapaV(r, "Cruces", M("MV_Cel_Curacion"), 26, Flujo.Cel).Tiempo(0.5f, false, 0.1f).Rafaga(2, 0f, 3, 0.15f).Vida(0.9f, 1.2f).Tam(0.16f, 0.26f)
                .Circulo(0.32f, 0.6f).Rapidez(0f, 0f).Velocidad(new Vector3(0f, 0.6f, 0f), new Vector3(0f, 1f, 0f)).En(0f, 0.2f, 0f).Celdas(Celda.Cruz)
                .Erosion(0.5f, 0.1f).Crece(0f, 0.3f, 0.15f, 1.15f, 0.3f, 1f, 1f, 1f);
            LuzSuelo(r, new Color(0.4f, 1f, 0.7f, 0.7f), 2f, 1.3f, 0f, 0.15f);
        }

        // =================================================================== Juez
        private static void CrearJuez()
        {
            Efecto("Vol_Juez_Disparo", r =>
            {
                // El Juez desenvaina su veredicto: humo oscuro que se levanta, un destello carmesí y brasas.
                var alto = new Vector3(0f, 0.6f, 0f);
                Destello(r, "Fogonazo", new Color(1f, 0.35f, 0.35f, 1f), 2.2f, 0.2f, alto);
                new CapaV(r, "Humo", M("MV_Humo_Oscuro"), 10, Flujo.Volumen).Rafaga(10).Vida(0.6f, 1f).Tam(0.32f, 0.6f).Esfera(0.45f).En(0f, 0.25f, 0f)
                    .Rapidez(0.6f, 1.4f).Velocidad(new Vector3(0f, 0.4f, 0f), new Vector3(0f, 0.9f, 0f)).Freno(2.5f).Giro(0f, 360f)
                    .Crece(0f, 0.6f, 0.3f, 1f, 1f, 1.3f).Erosion(0.3f);
                new CapaV(r, "Brasas", M("MV_Cel_Chispas"), 40, Flujo.Cel).Rafaga(14).Vida(0.3f, 0.6f).Tam(0.1f, 0.18f).Cono(40f, 0.2f, new Vector3(-20f, 90f, 0f))
                    .Rapidez(2.5f, 5f).En(alto).Celdas(Celda.Chispa).Estirado(2.8f).Tinte(RojoClaro, CremaRoja).Freno(2.5f).Erosion(0.35f);
                LuzSuelo(r, new Color(1f, 0.15f, 0.2f, 0.7f), 3f, 0.6f);
            }, true);

            Proyectil("Vol_Juez_Espada", (cabeza, raiz) =>
            {
                // Una espada carmesí de verdad vuela de punta: hoja de hierro rojo con el filo encendido, humo oscuro y una
                // estela roja detrás.
                Pieza(cabeza, "Hoja", Malla("Vfx_Espada"), M("MV_Espada"), 0.85f);
                Pieza(cabeza, "Filo", Malla("Vfx_Espada"), M("MV_Energia_Sangre"), 0.92f);
                new CapaV(cabeza, "Halo", M("MV_Resplandor"), 0, Flujo.Cel).Bucle().PorSegundo(12f).Vida(0.2f, 0.2f).Tam(1.1f, 1.1f)
                    .Tinte(new Color(1f, 0.15f, 0.2f, 0.6f)).Fundido(0.3f).En(-0.35f, 0f, 0f);
                Transform corte = Hijo(cabeza, "Corte", new Vector3(-0.45f, 0f, 0f));
                new CapaV(corte, "Estela", M("MV_Resplandor"), 24, Flujo.Cel).Bucle().PorDistancia(40f).Vida(0.2f, 0.2f).Tam(0.22f, 0.22f).Mundo()
                    .Estela(M("MV_Estela_Sangre")).Max(120);
                new CapaV(raiz, "Humo", M("MV_Humo_Oscuro"), 10, Flujo.Volumen).Bucle().PorDistancia(9f).Vida(0.35f, 0.6f).Tam(0.16f, 0.32f).Giro(0f, 360f)
                    .Crece(0f, 0.6f, 1f, 1.35f).Erosion(0.25f).Ruido(0.2f).Mundo().Max(100);
                new CapaV(raiz, "Brasas", M("MV_Cel_Chispas"), 30, Flujo.Cel).Bucle().PorDistancia(8f).Vida(0.3f, 0.55f).Tam(0.05f, 0.1f).Celdas(Celda.Brasa)
                    .Giro(0f, 360f).Tinte(RojoClaro, CremaRoja).Ruido(0.4f, 1.2f).Erosion(0.45f).Mundo().Max(80);
            }, true, Vector3.zero, 0.9f, 0.6f, 0.7f);

            Efecto("Vol_Juez_Impacto", r =>
            {
                // La espada se clava: el cuadro del golpe, estallido carmesí, humo oscuro que sube despacio, brasas en la
                // dirección del golpe, trazos rojos por la mesa y la mesa rajada.
                var golpe = new Vector3(0f, 0.3f, 0f);
                Fogonazo(r, golpe, new Color(1f, 0.55f, 0.5f, 1f), 1.2f);
                Rafagas(r, RojoClaro, CremaRoja, 10, 9f);
                new CapaV(r, "Estallido", M("MV_Humo_Carmesi"), 12, Flujo.Volumen).Rafaga(8).Vida(0.45f, 0.75f).Tam(0.3f, 0.52f).Esfera(0.12f).En(golpe)
                    .Rapidez(1.6f, 3.2f).Freno(4f).Giro(0f, 360f).Crece(0f, 0.5f, 0.3f, 1f, 1f, 1.2f).Erosion(0.3f);
                new CapaV(r, "Humo", M("MV_Humo_Oscuro"), 10, Flujo.Volumen).Tiempo(0.3f, false, 0.08f).Rafaga(6).Vida(0.8f, 1.2f).Tam(0.26f, 0.46f).Esfera(0.25f)
                    .En(golpe).Rapidez(0.4f, 1f).Velocidad(new Vector3(0f, 0.3f, 0f), new Vector3(0f, 0.7f, 0f)).Freno(2f).Giro(0f, 360f)
                    .Crece(0f, 0.6f, 0.3f, 1f, 1f, 1.35f).Erosion(0.35f);
                new CapaV(r, "Brasas", M("MV_Cel_Chispas"), 40, Flujo.Cel).Rafaga(18).Vida(0.25f, 0.5f).Tam(0.12f, 0.22f).Cono(45f, 0.1f, new Vector3(-15f, 90f, 0f))
                    .Rapidez(3.5f, 7f).En(golpe).Celdas(Celda.Chispa).Estirado(3f).Tinte(RojoClaro, CremaRoja).Freno(3f).Gravedad(0.4f).Erosion(0.3f);
                LuzSuelo(r, new Color(1f, 0.15f, 0.2f, 0.85f), 2.2f, 0.6f);
                Grieta(r, 1.1f, 1.6f);
            }, true);

            Efecto("Vol_Juez_Carga", r =>
            {
                // El Juez carga su juicio (en bucle): un vórtice de humo oscuro que se le enrosca hacia dentro, motas
                // carmesí absorbidas, rayos rojos que se le clavan, un núcleo que late y la mesa que palpita en rojo.
                new CapaV(r, "Vortice", M("MV_Humo_Oscuro"), 10, Flujo.Volumen).Bucle().PorSegundo(24f).Vida(0.9f, 1.1f).Tam(0.35f, 0.6f).Circulo(1.7f, 0f)
                    .Rapidez(0f, 0f).En(0f, 0.3f, 0f).Radial(-1.8f, -1.4f).Orbital(new Vector3(0f, 1.2f, 0f), new Vector3(0f, 1.6f, 0f)).Giro(0f, 360f)
                    .Crece(0f, 0.6f, 0.5f, 1f, 1f, 0.6f).Erosion(0.5f, 0.15f).Precalentar().Max(60);
                new CapaV(r, "Motas", M("MV_Cel_Chispas"), 30, Flujo.Cel).Bucle().PorSegundo(30f).Vida(0.45f, 0.6f).Tam(0.07f, 0.14f).Circulo(1.9f, 0f)
                    .Rapidez(0f, 0f).En(0f, 0.5f, 0f).Radial(-4f, -3f).Orbital(new Vector3(0f, 2f, 0f), new Vector3(0f, 2.5f, 0f)).Celdas(Celda.Brasa)
                    .Giro(0f, 360f).Tinte(RojoClaro, CremaRoja).Erosion(0.6f, 0.2f).Precalentar().Max(60);
                new CapaV(r, "Rayos", M("MV_Cel_Chispas"), 34, Flujo.Cel).Bucle().PorSegundo(10f).Vida(0.12f, 0.18f).Tam(0.3f, 0.5f).Circulo(1.3f, 0f)
                    .Rapidez(0f, 0f).En(0f, 0.6f, 0f).Radial(-9f, -7f).Celdas(Celda.Linea).Estirado(5f).Tinte(RojoClaro, Color.white).Erosion(0.4f).Max(20);
                new CapaV(r, "Nucleo", M("MV_Humo_Carmesi"), 13, Flujo.Volumen).Bucle().PorSegundo(24f).Vida(0.35f, 0.5f).Tam(0.3f, 0.5f).Esfera(0.15f, 0.5f)
                    .En(0f, 0.7f, 0f).Orbital(new Vector3(0f, 5f, 0f), new Vector3(0f, 6.5f, 0f)).Giro(0f, 360f).Crece(0f, 0.5f, 0.5f, 1f, 1f, 0.8f).Erosion(0.4f)
                    .Precalentar().Max(30);
                new CapaV(r, "Latido", M("MV_Resplandor"), 0, Flujo.Cel).Bucle().PorSegundo(2.5f).Vida(0.6f, 0.6f).Tam(2.2f, 2.2f).En(0f, 0.7f, 0f)
                    .Tinte(new Color(1f, 0.2f, 0.25f, 0.7f)).Fundido(0.3f).Precalentar();
                Transform plano = Tumbado(r, "Luz_Suelo", 0.012f);
                new CapaV(plano, "Luz", M("MV_Resplandor"), -20, Flujo.Cel).Bucle().PorSegundo(2.5f).Vida(0.7f, 0.7f).Tam(3.4f, 3.4f)
                    .Tinte(new Color(1f, 0.15f, 0.2f, 0.6f)).Fundido(0.3f).Alineacion(ParticleSystemRenderSpace.Local).Precalentar();
            }, false, -1f);

            Efecto("Vol_Juez_Estallido", r =>
            {
                // El juicio estalla: el cuadro del golpe, un núcleo carmesí que se consume dentro de humo oscuro que crece,
                // esquirlas oscuras que saltan y rebotan, brasas y trazos rojos por la mesa.
                Transform suelo = Suelo(r);
                var golpe = new Vector3(0f, 0.6f, 0f);
                Fogonazo(r, golpe, new Color(1f, 0.6f, 0.55f, 1f), 2.2f);
                Rafagas(r, RojoClaro, CremaRoja, 18, 12f, 0.1f, 0.45f);
                new CapaV(r, "Nucleo", M("MV_Humo_Carmesi"), 13, Flujo.Volumen).Rafaga(10).Vida(0.4f, 0.55f).Tam(0.6f, 1f).Esfera(0.25f).En(golpe)
                    .Rapidez(1f, 2.2f).Freno(4f).Giro(0f, 360f).Crece(0f, 0.6f, 0.4f, 1f, 1f, 1.1f).Erosion(0.2f);
                new CapaV(r, "Humo", M("MV_Humo_Oscuro"), 12, Flujo.Volumen).Tiempo(0.2f, false, 0.04f).Rafaga(16).Vida(1.2f, 1.7f).Tam(0.6f, 1f).Esfera(0.3f)
                    .En(golpe).Rapidez(1.8f, 3.2f).Velocidad(new Vector3(0f, 0.2f, 0f), new Vector3(0f, 0.5f, 0f)).Freno(3f).Giro(0f, 360f)
                    .Crece(0f, 0.5f, 0.3f, 1f, 1f, 1.5f).Erosion(0.35f);
                new CapaV(r, "Esquirlas", M("MV_Esquirla_Oscura"), 21, Flujo.Malla).Malla(Malla("Vfx_Esquirla")).Rafaga(14).Vida(1f, 1.5f).Tam(0.14f, 0.28f)
                    .Esfera(0.2f).En(golpe).Rapidez(4f, 8f).Gravedad(1.2f).Rebote(suelo, 0.3f, 0.2f).Giro3D().RotaEjes(-600f, 600f).Mundo().EncogeAlFinal(0.8f);
                new CapaV(r, "Brasas", M("MV_Cel_Chispas"), 40, Flujo.Cel).Rafaga(24).Vida(0.3f, 0.6f).Tam(0.14f, 0.24f).Esfera(0.2f).En(golpe)
                    .Rapidez(5f, 10f).Celdas(Celda.Chispa).Estirado(3f).Tinte(RojoClaro, CremaRoja).Freno(3f).Gravedad(0.4f).Erosion(0.3f);
                LuzSuelo(r, new Color(1f, 0.15f, 0.2f, 0.9f), 4f, 0.8f);
            });
        }

        // ============================================================= reacciones
        private static void CrearReacciones()
        {
            Efecto("Vol_Sangre", r =>
            {
                // Un pecador herido: la sangre sale en la dirección del golpe en una bruma con volumen y gotas con peso, y
                // deja manchas en la mesa.
                Sangrar(r, M("MV_Humo_Sangre"), M("MV_Cel_Sangre"), Rojo, Hex("8C0A1C"));
            }, true);

            Efecto("Vol_Icor", r =>
            {
                // El Juez herido: icor oscuro en la dirección del golpe y humo negro que se le escapa.
                Sangrar(r, M("MV_Humo_Icor"), M("MV_Cel_Icor"), Hex("8E0E3A"), Hex("3E0518"));
                new CapaV(r, "Humo", M("MV_Humo_Oscuro"), 9, Flujo.Volumen).Tiempo(0.3f, false, 0.05f).Rafaga(4).Vida(0.8f, 1.1f).Tam(0.2f, 0.35f).Esfera(0.2f)
                    .En(0f, 0.3f, 0f).Rapidez(0.2f, 0.5f).Velocidad(new Vector3(0f, 0.4f, 0f), new Vector3(0f, 0.8f, 0f)).Giro(0f, 360f)
                    .Crece(0f, 0.6f, 1f, 1.3f).Erosion(0.35f);
            }, true);

            Efecto("Vol_Bloqueo", r =>
            {
                // El escudo para el golpe: el emblema del escudo aparece de golpe delante de la carta, aguanta y se rompe en
                // esquirlas de hielo que saltan.
                Transform suelo = Suelo(r);
                new CapaV(r, "Emblema", M("MV_Escudo_Cristal"), 24, Flujo.Malla).Malla(Malla("Vfx_Escudo")).Rafaga(1).Vida(0.4f, 0.4f).Tam(0.68f, 0.68f)
                    .En(0f, 0.45f, 0f).Alineacion(ParticleSystemRenderSpace.View).Crece(0f, 1.2f, 0.12f, 1f, 0.6f, 1f, 1f, 0f);
                Destello(r, "Halo", new Color(0.55f, 0.82f, 1f, 0.8f), 1.5f, 0.4f, new Vector3(0f, 0.45f, 0f), 0f, -5);
                Fogonazo(r, new Vector3(0f, 0.36f, 0f), HieloClaro, 1.1f);
                Rafagas(r, HieloClaro, Hielo, 8, 8f);
                new CapaV(r, "Esquirlas", M("MV_Cristal_Hielo"), 21, Flujo.Malla).Malla(Malla("Vfx_Esquirla")).Tiempo(0.2f, false, 0.08f).Rafaga(12).Vida(0.8f, 1.1f)
                    .Tam(0.08f, 0.16f).Esfera(0.55f, 0.1f).En(0f, 0.35f, 0f).Rapidez(2f, 4f).Gravedad(1f).Rebote(suelo, 0.35f, 0.2f).Giro3D().RotaEjes(-600f, 600f)
                    .Mundo().EncogeAlFinal(0.75f);
                new CapaV(r, "Chispas", M("MV_Cel_Chispas"), 40, Flujo.Cel).Rafaga(14).Vida(0.15f, 0.3f).Tam(0.12f, 0.2f).Esfera(0.4f).En(0f, 0.35f, 0f)
                    .Rapidez(3f, 6f).Celdas(Celda.Chispa).Estirado(2.6f).Tinte(Color.white, Hielo).Freno(3f).Erosion(0.3f);
            }, true);

            Efecto("Vol_Escudo", r =>
            {
                // Ganar escudo: el emblema de un escudo, de cristal azul, sube de la carta, se asienta delante de ella,
                // centellea y se queda un momento.
                new CapaV(r, "Emblema", M("MV_Escudo_Cristal"), 24, Flujo.Malla).Malla(Malla("Vfx_Escudo")).Rafaga(1).Vida(1.4f, 1.4f).Tam(0.6f, 0.6f)
                    .En(0f, 0.32f, 0f).Velocidad(new Vector3(0f, 0.9f, 0f), new Vector3(0f, 0.9f, 0f)).Freno(5f).Alineacion(ParticleSystemRenderSpace.View)
                    .Crece(0f, 0.3f, 0.18f, 1.12f, 0.3f, 1f, 0.82f, 1f, 1f, 0f);
                new CapaV(r, "Halo", M("MV_Resplandor"), -5, Flujo.Cel).Rafaga(1).Vida(1.4f, 1.4f).Tam(1.5f, 1.5f).En(0f, 0.2f, 0f)
                    .Velocidad(new Vector3(0f, 0.9f, 0f), new Vector3(0f, 0.9f, 0f)).Freno(5f).Tinte(new Color(0.55f, 0.82f, 1f, 0.7f)).Fundido(0.15f);
                new CapaV(r, "Destellos", M("MV_Cel_Hielo"), 30, Flujo.Cel).Tiempo(0.7f, false, 0.2f).PorSegundo(16f).Vida(0.3f, 0.5f).Tam(0.12f, 0.2f)
                    .Esfera(0.4f, 0f).En(0f, 0.5f, 0f).Celdas(Celda.Destello).Erosion(0.3f).Crece(0f, 0.3f, 0.2f, 1.1f, 1f, 0.5f).Max(16);
                new CapaV(r, "Motas", M("MV_Humo_Escudo"), 18, Flujo.Volumen).Tiempo(0.6f).PorSegundo(24f).Vida(0.7f, 1f).Tam(0.05f, 0.09f).Circulo(0.6f, 0.2f)
                    .Rapidez(0f, 0f).Velocidad(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.9f, 0f)).En(0f, 0.05f, 0f).Erosion(0.5f).Giro(0f, 360f).Max(30);
                LuzSuelo(r, new Color(0.55f, 0.82f, 1f, 0.6f), 2.1f, 1.3f, 0f, 0.15f);
            }, false, 1.8f);

            Efecto("Vol_Curacion", r => CuracionEnCarta(r), false, 1.8f);

            Efecto("Vol_Muerte", r =>
            {
                // Un combatiente cae: una columna de humo oscuro sube, la ceniza vuela, un alma pálida se eleva y dos
                // trazos de tinta tachan la carta.
                new CapaV(r, "Humo", M("MV_Humo_Ceniza"), 10, Flujo.Volumen).Tiempo(0.6f).PorSegundo(26f).Vida(1.4f, 2f).Tam(0.3f, 0.55f).Circulo(0.35f, 0.6f)
                    .Rapidez(0.05f, 0.2f).Velocidad(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1f, 0f)).En(0f, 0.05f, 0f).Ruido(0.3f, 0.6f).Giro(0f, 360f)
                    .Crece(0f, 0.5f, 0.3f, 1f, 1f, 1.5f).Erosion(0.4f).Max(30);
                new CapaV(r, "Ceniza", M("MV_Cel_Chispas"), 40, Flujo.Cel).Tiempo(0.8f, false, 0.1f).Rafaga(7, 0f, 3, 0.15f).Vida(1.1f, 1.8f).Tam(0.08f, 0.16f)
                    .Esfera(0.45f).En(0f, 0.15f, 0f).Rapidez(0.2f, 0.8f).Celdas(Celda.Ceniza).Giro(0f, 360f).Rota(-140f, 140f).Tinte(Hex("2A1A22"), Hex("6A3A4A"))
                    .Velocidad(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1.1f, 0f)).Ruido(0.6f, 0.8f).Erosion(0.5f);
                new CapaV(r, "Alma", M("MV_Energia_Alma"), 23, Flujo.Malla).Malla(Malla("Vfx_Orbe")).Tiempo(0.3f, false, 0.25f).Rafaga(1).Vida(1.7f, 1.7f).Tam(0.2f, 0.2f)
                    .En(0f, 0.25f, 0f).Velocidad(new Vector3(0f, 0.9f, 0f), new Vector3(0f, 0.9f, 0f)).Crece(0f, 0.4f, 0.2f, 1f, 1f, 0.6f).Erosion(0.7f);
                new CapaV(r, "Alma_Halo", M("MV_Resplandor"), 0, Flujo.Cel).Tiempo(0.3f, false, 0.25f).Rafaga(1).Vida(1.7f, 1.7f).Tam(0.9f, 0.9f).En(0f, 0.25f, 0f)
                    .Velocidad(new Vector3(0f, 0.9f, 0f), new Vector3(0f, 0.9f, 0f)).Tinte(new Color(0.7f, 0.9f, 1f, 0.7f)).Fundido(0.2f);
                Transform plano = Tumbado(r, "Tachas", 0.02f);
                new CapaV(plano, "Tacha_A", M("MV_Cel_Tinta"), -10, Flujo.Cel).Rafaga(1).Vida(2.1f, 2.1f).Tam3(new Vector3(1.15f, 0.5f, 1f), new Vector3(1.15f, 0.5f, 1f))
                    .Celdas(Celda.Brochazo, 3).Giro(-38f, -32f).Erosion(0.8f).Alineacion(ParticleSystemRenderSpace.Local);
                new CapaV(plano, "Tacha_B", M("MV_Cel_Tinta"), -9, Flujo.Cel).Tiempo(0.3f, false, 0.15f).Rafaga(1).Vida(1.95f, 1.95f)
                    .Tam3(new Vector3(1.15f, 0.5f, 1f), new Vector3(1.15f, 0.5f, 1f)).Celdas(Celda.Brochazo, 3).Giro(32f, 38f).Erosion(0.8f)
                    .Alineacion(ParticleSystemRenderSpace.Local);
                LuzSuelo(r, new Color(0.6f, 0.05f, 0.12f, 0.6f), 2f, 1.6f, 0f, 0.15f);
            }, false, 2.6f);

            Efecto("Vol_Polvo", r =>
            {
                // Algo pesado cae en la mesa: polvo que corre a ras de suelo hacia fuera y guijarros que saltan.
                Transform suelo = Suelo(r);
                PolvoRasante(r, 16, 0.35f, 3.5f, 0f, 0.5f);
                GuijarrosQueSaltan(r, suelo, 8, 0.4f);
            });

            Efecto("Vol_Grieta", r => Grieta(r, 1.4f, 1.9f));
        }

        /// <summary>Sangre o icor que salta en la dirección del golpe: bruma con volumen, gotas con peso y manchas en la mesa.</summary>
        private static void Sangrar(Transform r, Material bruma, Material gotas, Color a, Color b)
        {
            var golpe = new Vector3(0f, 0.27f, 0f);
            new CapaV(r, "Bruma", bruma, 12, Flujo.Volumen).Rafaga(8).Vida(0.35f, 0.6f).Tam(0.16f, 0.32f).Cono(35f, 0.06f, new Vector3(-20f, 90f, 0f))
                .Rapidez(1.6f, 3.4f).En(golpe).Freno(4f).Giro(0f, 360f).Crece(0f, 0.6f, 0.3f, 1f, 1f, 1.2f).Erosion(0.3f);
            new CapaV(r, "Gotas", gotas, 36, Flujo.Cel).Rafaga(18).Vida(0.45f, 0.8f).Tam(0.09f, 0.17f).Cono(40f, 0.05f, new Vector3(-30f, 90f, 0f))
                .Rapidez(2.4f, 4.8f).En(golpe).Celdas(Celda.Gota).Estirado(2.2f).Tinte(a, b).Gravedad(1f).Erosion(0.7f).Mundo();
            Transform plano = Tumbado(r, "Manchas", 0.008f);
            new CapaV(plano, "Manchas", gotas, -14, Flujo.Cel).Tiempo(0.4f, false, 0.12f).Rafaga(1, 0f, 3, 0.06f).Vida(1.4f, 1.9f).Tam(0.16f, 0.32f)
                .Celdas(Celda.Mancha, 3).Caja(0.5f, 0.3f, 0.01f).En(0.5f, 0f, 0f).Giro(0f, 360f).Erosion(0.7f).Crece(0f, 0.3f, 0.08f, 1.05f, 0.15f, 1f, 1f, 1f)
                .Alineacion(ParticleSystemRenderSpace.Local);
        }

        // ================================================================ catálogo
        /// <summary>Lo que el catálogo tiene vacío o con un efecto plano de antes se sustituye; lo demás se respeta.</summary>
        private static bool Sustituible(Object actual)
        {
            if (actual == null) return true;
            string ruta = AssetDatabase.GetAssetPath(actual);
            return ruta.StartsWith(CarpetaPrefabsPlanos, StringComparison.OrdinalIgnoreCase) && !ruta.StartsWith(CarpetaPrefabs, StringComparison.OrdinalIgnoreCase);
        }

        private static T Cargar<T>(string nombre) where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CarpetaPrefabs}/{nombre}.prefab");
            return prefab != null ? prefab.GetComponent<T>() : null;
        }

        private static T Poner<T>(T actual, string nombre) where T : Component
        {
            T nuevo = Cargar<T>(nombre);
            if (nuevo == null) return actual;
            return _forzar || Sustituible(actual) ? nuevo : actual;
        }

        private static VfxCatalogo.PerfilHeroe Perfil(VfxCatalogo catalogo, string id, string nombre, string rol)
        {
            var lista = new List<VfxCatalogo.PerfilHeroe>(catalogo.heroes ?? new VfxCatalogo.PerfilHeroe[0]);
            VfxCatalogo.PerfilHeroe perfil = lista.Find(p => p != null && string.Equals(p.idHeroe, id, StringComparison.OrdinalIgnoreCase));
            if (perfil == null)
            {
                perfil = new VfxCatalogo.PerfilHeroe { nombre = nombre, idHeroe = id, rolContiene = rol };
                lista.Add(perfil);
                catalogo.heroes = lista.ToArray();
            }
            if (perfil.ataque == null) perfil.ataque = new VfxCatalogo.Ataque();
            if (perfil.habilidad == null) perfil.habilidad = new VfxCatalogo.Habilidad();
            return perfil;
        }

        /// <summary>Los cuatro tiempos del ataque de un héroe: Vol_&lt;quien&gt;_Anticipacion, _Disparo, el proyectil y _Impacto.</summary>
        private static void Ataque(VfxCatalogo.Ataque ataque, string quien, string proyectil)
        {
            ataque.anticipacion = Poner(ataque.anticipacion, $"Vol_{quien}_Anticipacion");
            ataque.disparo = Poner(ataque.disparo, $"Vol_{quien}_Disparo");
            ataque.proyectil = Poner(ataque.proyectil, proyectil);
            ataque.impacto = Poner(ataque.impacto, $"Vol_{quien}_Impacto");
        }

        private static void AsignarCatalogo()
        {
            var catalogo = AssetDatabase.LoadAssetAtPath<VfxCatalogo>(RutaCatalogo);
            if (catalogo == null)
            {
                Debug.LogWarning("[VfxVolumenBuilder] No hay catálogo en " + RutaCatalogo + ": créalo con VFX → Crear los efectos que falten.");
                return;
            }

            VfxCatalogo.PerfilHeroe mago = Perfil(catalogo, "mago", "El Mago (arcano)", "atac");
            Ataque(mago.ataque, "Mago", "Vol_Mago_Orbe");
            mago.habilidad.lanzamiento = Poner(mago.habilidad.lanzamiento, "Vol_Mago_Pacto");
            mago.habilidad.precio = Poner(mago.habilidad.precio, "Vol_Mago_Precio");
            mago.habilidad.potenciado = Poner(mago.habilidad.potenciado, "Vol_Mago_Poder");

            VfxCatalogo.PerfilHeroe ahorcado = Perfil(catalogo, "ahorcado", "El Ahorcado (luz)", "cura");
            Ataque(ahorcado.ataque, "Ahorcado", "Vol_Ahorcado_Lanza");
            ahorcado.habilidad.lanzamiento = Poner(ahorcado.habilidad.lanzamiento, "Vol_Ahorcado_Ofrenda");
            ahorcado.habilidad.transferencia = Poner(ahorcado.habilidad.transferencia, "Vol_Ahorcado_Alma");
            ahorcado.habilidad.enObjetivo = Poner(ahorcado.habilidad.enObjetivo, "Vol_Ahorcado_Sanacion");

            VfxCatalogo.PerfilHeroe golem = Perfil(catalogo, "golem", "El Golem (piedra)", "tanq");
            Ataque(golem.ataque, "Golem", "Vol_Golem_Roca");
            golem.habilidad.lanzamiento = Poner(golem.habilidad.lanzamiento, "Vol_Golem_Pisoton");
            golem.habilidad.transferencia = Poner(golem.habilidad.transferencia, "Vol_Golem_Onda");
            golem.habilidad.enObjetivo = Poner(golem.habilidad.enObjetivo, "Vol_Golem_Muralla");

            // Héroes sin perfil (Pecador 1 y 2 del catálogo): sus sabores apuntan también a los efectos con volumen.
            Ataque(catalogo.fuego, "Mago", "Vol_Mago_Orbe");
            Ataque(catalogo.hierro, "Golem", "Vol_Golem_Roca");
            Ataque(catalogo.luz, "Ahorcado", "Vol_Ahorcado_Lanza");

            // El Juez: su espada. Sin anticipación propia (sus ataques se telegrafían con la retícula).
            catalogo.sangre.anticipacion = Sustituible(catalogo.sangre.anticipacion) ? null : catalogo.sangre.anticipacion;
            catalogo.sangre.disparo = Poner(catalogo.sangre.disparo, "Vol_Juez_Disparo");
            catalogo.sangre.proyectil = Poner(catalogo.sangre.proyectil, "Vol_Juez_Espada");
            catalogo.sangre.impacto = Poner(catalogo.sangre.impacto, "Vol_Juez_Impacto");
            catalogo.carga = Poner(catalogo.carga, "Vol_Juez_Carga");
            catalogo.estallidoCarga = Poner(catalogo.estallidoCarga, "Vol_Juez_Estallido");
            // Las cadenas del pecador: cruzan su carta clavadas a la mesa, con el candado en el cruce.
            catalogo.candado = Poner(catalogo.candado, "Vol_Cadenas");

            catalogo.sangreHeroe = Poner(catalogo.sangreHeroe, "Vol_Sangre");
            catalogo.icorJuez = Poner(catalogo.icorJuez, "Vol_Icor");
            catalogo.bloqueo = Poner(catalogo.bloqueo, "Vol_Bloqueo");
            catalogo.escudo = Poner(catalogo.escudo, "Vol_Escudo");
            catalogo.curacion = Poner(catalogo.curacion, "Vol_Curacion");
            catalogo.muerte = Poner(catalogo.muerte, "Vol_Muerte");
            catalogo.ondaPolvo = Poner(catalogo.ondaPolvo, "Vol_Polvo");
            catalogo.grieta = Poner(catalogo.grieta, "Vol_Grieta");
            AsignarMartillo(catalogo);
            EditorUtility.SetDirty(catalogo);
        }
    }
}
