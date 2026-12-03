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
    /// El mazo del Juez (DAI-28): un mazo de tribunal torneado, de madera roja con anillos de oro, que golpea de cara una
    /// casilla (<c>Vol_Juez_Martillo</c>, lo mueve <see cref="MartilloJuez"/>) y lo que salta con el golpe
    /// (<c>Vol_Juez_Martillazo</c>). Medidas de mesa: la casilla mide 0,81 × 0,95 y sus vecinas están a 1,2.
    /// </summary>
    public static partial class VfxVolumenBuilder
    {
        // La cabeza está de pie sobre la casilla, con la cara en y = 0; el mango sale a media altura hacia +X. Con este largo, los
        // mazos de dos casillas simétricas respecto del Juez (a 1,2 de su columna) no se cruzan al levantarse a la vez.
        private const float MazoAlto = 0.74f, MazoRadio = 0.27f, MazoMango = MazoAlto * 0.5f, MazoLargo = 1.22f;
        private const int MazoLados = 16, MangoLados = 10;
        // Tono de las ranuras del torno (multiplica la madera).
        private const float Ranura = 0.45f;

        /// <summary>
        /// Rehace sólo el mazo del Juez y su golpe (mallas, materiales y los dos prefabs), conservando sus GUID, y los pone en
        /// el catálogo. El resto de los efectos con volumen no se toca.
        /// </summary>
        public static void RehacerMartillo()
        {
            _forzar = true;
            try
            {
                Materiales.Clear();
                Mallas.Clear();
                CrearMartillo();
                var catalogo = AssetDatabase.LoadAssetAtPath<VfxCatalogo>(RutaCatalogo);
                if (catalogo == null) throw new InvalidOperationException("Falta el catálogo " + RutaCatalogo);
                AsignarMartillo(catalogo);
                EditorUtility.SetDirty(catalogo);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                _forzar = false;
            }
        }

        /// <summary>Entrada para -executeMethod de <see cref="RehacerMartillo"/>.</summary>
        public static void RehacerMartilloBatch() => RehacerMartillo();

        private static void AsignarMartillo(VfxCatalogo catalogo)
        {
            catalogo.martillo = Poner(catalogo.martillo, "Vol_Juez_Martillo");
            catalogo.martillazo = Poner(catalogo.martillazo, "Vol_Juez_Martillazo");
        }

        private static void CrearMartillo()
        {
            GuardarMalla("Vfx_Martillo_Madera", MazoMadera);
            GuardarMalla("Vfx_Martillo_Oro", MazoOro);
            GuardarMalla("Vfx_Martillo_Sombra", MazoSombra);
            // Caoba y oro viejo: cálidos sobre la isla turquesa. Tinta como la de las demás piezas sólidas.
            Solido("MV_Martillo_Madera", "9C4529", "6E291C", "3A110D", Hdr("FFC98A", 1f), 0.35f, Color.black, 0.012f, "1A0604", true);
            Solido("MV_Martillo_Oro", "FFD873", "D9972E", "8A4E14", Hdr("FFF6D8", 1f), 0.5f, Color.black, 0.009f, "2A1204", true);
            Mat("MV_Martillo_Sombra", "Sprites/Default", m => m.SetColor("_Color", new Color(0.01f, 0.04f, 0.05f, 0.5f)));
            AssetDatabase.SaveAssets();
            PrefabMartillo();
            PrefabMartillazo();
            AssetDatabase.SaveAssets();
        }

        // ================================================================== prefabs
        private static void PrefabMartillo()
        {
            string ruta = $"{CarpetaPrefabs}/Vol_Juez_Martillo.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ruta) != null && !_forzar) return;
            var raiz = new GameObject("Vol_Juez_Martillo");
            try
            {
                Transform cuerpo = Hijo(raiz.transform, "Cuerpo", Vector3.zero);
                var punta = new Vector3(MazoLargo, MazoMango, 0f);
                Transform pivote = Hijo(cuerpo, "Pivote", punta);
                Pieza(pivote, "Madera", Malla("Vfx_Martillo_Madera"), M("MV_Martillo_Madera"), 1f, -punta);
                Pieza(pivote, "Oro", Malla("Vfx_Martillo_Oro"), M("MV_Martillo_Oro"), 1f, -punta);
                GameObject sombra = Pieza(raiz.transform, "Sombra", Malla("Vfx_Martillo_Sombra"), M("MV_Martillo_Sombra"), 1f, new Vector3(0f, 0.004f, 0f));
                var so = new SerializedObject(raiz.AddComponent<MartilloJuez>());
                so.FindProperty("cuerpo").objectReferenceValue = cuerpo;
                so.FindProperty("pivote").objectReferenceValue = pivote;
                so.FindProperty("sombra").objectReferenceValue = sombra.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(raiz, ruta);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void PrefabMartillazo()
        {
            Efecto("Vol_Juez_Martillazo", r =>
            {
                // El mazo parte la losa: la luz y la estrella del golpe tumbadas en la mesa, bajo la cabeza (de pie se cortarían contra
                // ella), trazos que corren por la mesa, pedazos de la casilla (de su mismo color) que saltan y rebotan, y polvo a ras.
                Transform suelo = Suelo(r);
                LuzSuelo(r, Crema, 2.6f, 0.2f, 0f, 0.08f);
                new CapaV(Tumbado(r, "Estrella_Suelo", 0.03f), "Estrella", M("MV_Cel_Chispas"), 45, Flujo.Cel).Tiempo(0.2f).Rafaga(1)
                    .Vida(0.12f, 0.12f).Tam(2.1f, 2.1f).Celdas(Celda.Estrella, 3).Giro(0f, 360f).Tinte(Color.white).Erosion(0.6f)
                    .Crece(0f, 1f, 1f, 0.7f).Alineacion(ParticleSystemRenderSpace.Local);
                Rafagas(r, Crema, Polvo, 12, 9f, 0.05f, 0.5f);
                Color losa = new Color(0.46f, 0.72f, 0.74f), losaOscura = new Color(0.3f, 0.51f, 0.54f);
                new CapaV(r, "Pedazos", M("MV_Roca"), 21, Flujo.Malla).Malla(Guijarros).Rafaga(11).Vida(0.75f, 1.1f).Tam(0.07f, 0.16f).Circulo(0.28f, 0f)
                    .Rapidez(0.9f, 2.3f).Velocidad(new Vector3(0f, 1.9f, 0f), new Vector3(0f, 3.6f, 0f)).Gravedad(1.25f).Rebote(suelo, 0.3f, 0.25f)
                    .Giro3D().RotaEjes(-520f, 520f).Tinte(losaOscura, losa).Mundo().EncogeAlFinal(0.75f);
                new CapaV(r, "Grava", M("MV_Roca"), 20, Flujo.Malla).Malla(Guijarros).Rafaga(12).Vida(0.5f, 0.8f).Tam(0.03f, 0.06f).Circulo(0.28f, 0f)
                    .Rapidez(1.6f, 3.6f).Velocidad(new Vector3(0f, 0.9f, 0f), new Vector3(0f, 2.4f, 0f)).Gravedad(1.25f).Rebote(suelo, 0.3f, 0.25f)
                    .Giro3D().RotaEjes(-700f, 700f).Tinte(losaOscura, losa).Mundo().EncogeAlFinal(0.7f);
                PolvoRasante(r, 9, 0.3f, 2.4f, 0f, 0.36f);
            });
        }

        // ================================================================== mallas
        /// <summary>
        /// La madera: la cabeza (dos extremos anchos de cara plana con bisel, ranuras de torno oscuras y la cintura estrecha) y
        /// el mango (collar, caña que se ensancha, ranura y pomo).
        /// </summary>
        private static Mesh MazoMadera()
        {
            var m = new MallaCel();
            float[] y = { 0f, 0.037f, 0.139f, 0.153f, 0.176f, 0.19f, 0.227f, 0.245f, 0.305f };
            float[] r = { 0.228f, MazoRadio, MazoRadio, 0.238f, 0.238f, 0.259f, 0.259f, 0.228f, 0.216f };
            // Qué tramos son ranura: el fondo entre el extremo y el cordón, y el escalón donde empieza la cintura.
            bool[] hondo = { false, false, true, true, true, false, true, false };
            Vector2[] circulo = MallaCel.Poligono(MazoLados, 1f, 180f / MazoLados);
            for (int i = 0; i < y.Length - 1; i++)
            {
                float tono = hondo[i] ? Ranura : 1f;
                m.Tono = new Color(tono, tono, tono, 1f);
                m.Tronco(circulo, Vector3.zero, y[i], y[i + 1], r[i], r[i + 1], i == 0, false);
                m.Tronco(circulo, Vector3.zero, MazoAlto - y[i + 1], MazoAlto - y[i], r[i + 1], r[i], false, false);
            }
            m.Tono = Color.white;
            m.Tronco(circulo, Vector3.zero, y[y.Length - 1], MazoAlto - y[y.Length - 1], r[r.Length - 1], r[r.Length - 1], false, false);
            // La cara de arriba, la que se ve desde la cámara, con el círculo del torno. Todo en un plano: un escalón tan bajo mide
            // menos de un pixel y su tinta se ve como una fila de puntos.
            Corona(m, circulo, MazoAlto, 0.165f, r[0]);
            m.Tono = new Color(Ranura, Ranura, Ranura, 1f);
            Corona(m, circulo, MazoAlto, 0.138f, 0.165f);
            m.Tono = Color.white;
            Corona(m, circulo, MazoAlto, 0f, 0.138f);
            int cabeza = m.Triangulos;

            float[] x = { 0.19f, 0.36f, 0.55f, 0.8f, 0.93f, 0.98f, 1f, 1.02f, 1.04f, 1.11f, 1.18f, MazoLargo };
            float[] g = { 0.054f, 0.05f, 0.054f, 0.068f, 0.074f, 0.068f, 0.053f, 0.053f, 0.072f, 0.085f, 0.071f, 0.033f };
            m.Matriz = MangoTumbado();
            Vector2[] seccion = MallaCel.Poligono(MangoLados, 1f, 180f / MangoLados);
            for (int i = 0; i < x.Length - 1; i++)
            {
                float tono = i >= 5 && i <= 7 ? Ranura : 1f;
                m.Tono = new Color(tono, tono, tono, 1f);
                m.Tronco(seccion, Vector3.zero, x[i], x[i + 1], g[i], g[i + 1], false, i == x.Length - 2);
            }
            return ConTinta(m, cabeza, "Martillo_Madera");
        }

        /// <summary>El oro: la banda de la cintura y los dos anillos del mango, junto a la cabeza y antes del pomo.</summary>
        private static Mesh MazoOro()
        {
            var m = new MallaCel();
            Vector2[] circulo = MallaCel.Poligono(MazoLados, 1f, 180f / MazoLados);
            Aro(m, circulo, MazoMango - 0.092f, MazoMango + 0.092f, 0.24f, 0.018f);
            int cabeza = m.Triangulos;
            m.Matriz = MangoTumbado();
            Vector2[] seccion = MallaCel.Poligono(MangoLados, 1f, 180f / MangoLados);
            Aro(m, seccion, 0.225f, 0.31f, 0.088f, 0.017f);
            Aro(m, seccion, 0.885f, 0.94f, 0.088f, 0.013f);
            return ConTinta(m, cabeza, "Martillo_Oro");
        }

        /// <summary>Un aro macizo con los dos cantos biselados, entre dos alturas.</summary>
        private static void Aro(MallaCel m, Vector2[] circulo, float desde, float hasta, float radio, float bisel)
        {
            m.Tronco(circulo, Vector3.zero, desde, desde + bisel, radio - bisel, radio, true, false);
            m.Tronco(circulo, Vector3.zero, desde + bisel, hasta - bisel, radio, radio, false, false);
            m.Tronco(circulo, Vector3.zero, hasta - bisel, hasta, radio, radio - bisel, false, true);
        }

        /// <summary>Un anillo plano que mira hacia arriba, entre dos radios. Con el de dentro a 0 es un disco.</summary>
        private static void Corona(MallaCel m, Vector2[] circulo, float y, float dentro, float fuera)
        {
            m.Dentro = new Vector3(0f, y - 1f, 0f);
            for (int i = 0; i < circulo.Length; i++)
            {
                Vector2 a = circulo[i], b = circulo[(i + 1) % circulo.Length];
                m.Quad(new Vector3(a.x * dentro, y, a.y * dentro), new Vector3(a.x * fuera, y, a.y * fuera),
                    new Vector3(b.x * fuera, y, b.y * fuera), new Vector3(b.x * dentro, y, b.y * dentro));
            }
            m.Dentro = Vector3.zero;
        }

        /// <summary>La mancha plana de borde duro que deja la cabeza sobre la casilla.</summary>
        private static Mesh MazoSombra()
        {
            var m = new MallaCel { Dentro = Vector3.down };
            var borde = new List<Vector3>();
            foreach (Vector2 p in MallaCel.Poligono(MazoLados, MazoRadio + 0.02f, 180f / MazoLados)) borde.Add(new Vector3(p.x, 0f, p.y));
            m.Cara(borde);
            return m.Crear("Martillo_Sombra");
        }

        /// <summary>El mango se tornea de pie (+Y) y se tumba: +Y pasa a ser +X, a media altura de la cabeza.</summary>
        private static Matrix4x4 MangoTumbado()
            => Matrix4x4.Translate(new Vector3(0f, MazoMango, 0f)) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -90f));

        /// <summary>
        /// La malla con la tinta hinchada desde el eje de cada torneado (UV1, como en las cadenas) y con sus tonos. Los
        /// <paramref name="cabeza"/> primeros triángulos salen del eje de pie de la cabeza y los demás, del eje del mango. Cerca
        /// de las puntas el centro se queda adentro, así la tinta rodea también las caras.
        /// </summary>
        private static Mesh ConTinta(MallaCel m, int cabeza, string nombre)
        {
            Mesh malla = m.Crear(nombre);
            Vector3[] vertices = malla.vertices;
            var centros = new List<Vector3>(vertices.Length);
            // Cada triángulo lleva sus tres vértices, en el orden en que se añadió.
            for (int i = 0; i < vertices.Length; i++)
                centros.Add(i < cabeza * 3
                    ? new Vector3(0f, Mathf.Clamp(vertices[i].y, MazoRadio, MazoAlto - MazoRadio), 0f)
                    : new Vector3(Mathf.Min(vertices[i].x, MazoLargo - 0.06f), MazoMango, 0f));
            malla.SetUVs(1, centros);
            return malla;
        }
    }
}
