using System;
using System.Collections.Generic;
using System.IO;
using DescensoCartas3D.Vfx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Celda = DescensoCartas3D.Arte.Vfx;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Efectos de combate "cel con volumen" (remake del 24-11-2026). Cada efecto es un prefab en Prefabs/Vfx/Volumen con
    /// <see cref="VfxCel"/> (orientación Mundo: de pie sobre la carta) o <see cref="VfxProyectil"/> (vuela en el mundo) y
    /// un hijo por capa. El volumen sale de:
    /// <list type="bullet">
    /// <item>piezas 3D de verdad (rocas, esquirlas, losas, la espada, la lanza) con luz en tres tonos y tinta
    /// (shader <c>Descenso/VFX/SolidoCel</c>), que caen con gravedad y rebotan en la mesa;</item>
    /// <item>humo, polvo y nubes de energía sombreados como bolas iluminadas (<c>Descenso/VFX/Volumen</c>);</item>
    /// <item>energía sobre mallas (orbes, columnas, cúpulas, espirales) con Fresnel y flujo (<c>Descenso/VFX/Energia</c>);</item>
    /// <item>luz sobre la mesa debajo de cada efecto (resplandor tumbado).</item>
    /// </list>
    /// Las mallas se generan aquí (Models/Generated/Vfx), los materiales viven en Materials/EfectosVolumen y el catálogo
    /// (Resources/Vfx/CatalogoVfx) recibe un perfil por héroe. "Crear los que falten" no toca nada que exista;
    /// "Regenerar" rehace desde este código (con confirmación). En el catálogo sólo se sustituyen los efectos planos de
    /// antes (los de Prefabs/Vfx): lo que se haya puesto a mano desde otra carpeta se respeta.
    /// Convención de cada prefab: el origen es lo alto de la carta, +Y arriba, +X la dirección del golpe; tamaños de mesa
    /// reales (una carta mide 0,72).
    /// </summary>
    public static partial class VfxVolumenBuilder
    {
        public const string CarpetaPrefabs = "Assets/DescensoCartas3D/Prefabs/Vfx/Volumen";
        private const string CarpetaMateriales = "Assets/DescensoCartas3D/Materials/EfectosVolumen";
        private const string CarpetaMallas = "Assets/DescensoCartas3D/Models/Generated/Vfx";
        private const string RutaCatalogo = "Assets/DescensoCartas3D/Resources/Vfx/CatalogoVfx.asset";
        /// <summary>Carpeta de los efectos planos de antes: lo que el catálogo tenga de aquí se sustituye.</summary>
        private const string CarpetaPrefabsPlanos = "Assets/DescensoCartas3D/Prefabs/Vfx/";

        private static bool _forzar;
        private static readonly Dictionary<string, Material> Materiales = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Mesh> Mallas = new Dictionary<string, Mesh>();

        [MenuItem("Tools/Descenso al Infierno/VFX/Volumen: crear los efectos que falten")]
        public static void CrearFaltantes() => Construir(false);

        [MenuItem("Tools/Descenso al Infierno/VFX/Volumen: regenerar todos (sobrescribe)")]
        public static void RegenerarMenu()
        {
            if (!EditorUtility.DisplayDialog("Regenerar efectos con volumen", "Se rehacen desde el código las mallas, los materiales y los prefabs de Prefabs/Vfx/Volumen. Los cambios hechos a mano en ellos se pierden.", "Regenerar", "Cancelar")) return;
            Construir(true);
        }

        /// <summary>Regenera sin diálogo (batch).</summary>
        public static void RegenerarBatch() => Construir(true);

        public static void Construir(bool forzar)
        {
            _forzar = forzar;
            try
            {
                ArteGenerado.Pintar(false);
                foreach (string carpeta in new[] { CarpetaPrefabs, CarpetaMateriales, CarpetaMallas }) Directory.CreateDirectory(carpeta);
                AssetDatabase.Refresh();
                Materiales.Clear();
                Mallas.Clear();
                CrearMallas();
                CrearMateriales();
                AssetDatabase.SaveAssets();
                CrearEfectos();
                AssetDatabase.SaveAssets();
                AsignarCatalogo();
                AssetDatabase.SaveAssets();
            }
            finally
            {
                _forzar = false;
            }
        }

        // ================================================================ colores
        private static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            color.a = alpha;
            return color;
        }

        /// <summary>Color HDR: el tono por una intensidad (por encima de 1 entra en el resplandor de la cámara).</summary>
        private static Color Hdr(string hex, float intensidad)
        {
            Color c = Hex(hex);
            return new Color(c.r * intensidad, c.g * intensidad, c.b * intensidad, 1f);
        }

        // ================================================================= mallas
        private static Mesh Malla(string nombre)
        {
            if (Mallas.TryGetValue(nombre, out Mesh malla) && malla != null) return malla;
            malla = AssetDatabase.LoadAssetAtPath<Mesh>($"{CarpetaMallas}/{nombre}.asset");
            if (malla != null) Mallas[nombre] = malla;
            return malla;
        }

        private static void GuardarMalla(string nombre, Func<Mesh> crear)
        {
            string ruta = $"{CarpetaMallas}/{nombre}.asset";
            var existente = AssetDatabase.LoadAssetAtPath<Mesh>(ruta);
            if (existente != null && !_forzar)
            {
                Mallas[nombre] = existente;
                return;
            }
            Mesh nueva = crear();
            nueva.name = nombre;
            // El sistema de partículas lee el color de vértice de una malla como 4 bytes: guardado en coma flotante, el
            // blanco (1.0f = 00 00 80 3F) se lee como (0, 0, 128, 63), un azul marino. Se guarda siempre como Color32.
            Color32[] colores = nueva.colors32;
            if (colores == null || colores.Length != nueva.vertexCount)
            {
                colores = new Color32[nueva.vertexCount];
                for (int i = 0; i < colores.Length; i++) colores[i] = new Color32(255, 255, 255, 255);
            }
            nueva.SetColors(colores);
            if (existente == null)
            {
                AssetDatabase.CreateAsset(nueva, ruta);
                Mallas[nombre] = nueva;
                return;
            }
            // Se copia sobre el asset que ya existe: conserva su GUID y los prefabs siguen apuntando a él.
            EditorUtility.CopySerialized(nueva, existente);
            existente.name = nombre;
            Object.DestroyImmediate(nueva);
            EditorUtility.SetDirty(existente);
            Mallas[nombre] = existente;
        }

        private static void CrearMallas()
        {
            GuardarMalla("Vfx_Orbe", () => Esfera(24, 16));
            GuardarMalla("Vfx_Pilar", () => Pilar(24, 6));
            GuardarMalla("Vfx_Roca_Grande", () => Roca(new Vector3(0.5f, 0.44f, 0.47f), 11, 1, 0.24f));
            GuardarMalla("Vfx_Roca_A", () => Roca(new Vector3(0.5f, 0.4f, 0.45f), 3, 0, 0.3f));
            GuardarMalla("Vfx_Roca_B", () => Roca(new Vector3(0.45f, 0.5f, 0.4f), 7, 0, 0.34f));
            GuardarMalla("Vfx_Roca_C", () => Roca(new Vector3(0.5f, 0.32f, 0.5f), 19, 0, 0.3f));
            GuardarMalla("Vfx_Esquirla", () => Esquirla(6, 0.16f, 0.3f, 0.55f));
            GuardarMalla("Vfx_Espada", Espada);
            GuardarMalla("Vfx_Lanza", Lanza);
            GuardarMalla("Vfx_Escudo", EscudoEmblema);
            GuardarMalla("Vfx_Losa_A", () => Losa(5, 0.24f, 0.14f, 1f, 23));
            GuardarMalla("Vfx_Losa_B", () => Losa(6, 0.2f, 0.16f, 1f, 41));
            GuardarMalla("Vfx_Losa_C", () => Losa(5, 0.27f, 0.12f, 1f, 67));
            CrearMallasCadenas();
            CrearMallasIsla();
        }

        /// <summary>Esfera de radio 0,5 con normales suaves y UV (U alrededor, V de abajo arriba).</summary>
        private static Mesh Esfera(int meridianos, int paralelos)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int y = 0; y <= paralelos; y++)
            {
                float fy = y / (float)paralelos;
                float phi = Mathf.PI * fy;
                for (int x = 0; x <= meridianos; x++)
                {
                    float fx = x / (float)meridianos;
                    float theta = 2f * Mathf.PI * fx;
                    var d = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    v.Add(d * 0.5f); n.Add(d); uv.Add(new Vector2(fx, 1f - fy));
                }
            }
            for (int y = 0; y < paralelos; y++)
                for (int x = 0; x < meridianos; x++)
                {
                    int a = y * (meridianos + 1) + x, derecha = a + 1, abajo = a + meridianos + 1, abajoDerecha = abajo + 1;
                    // Unity dibuja de frente el triángulo cuyo Cross(B-A, C-A) mira a la cámara: aquí, hacia fuera.
                    tri.Add(a); tri.Add(derecha); tri.Add(abajo);
                    tri.Add(derecha); tri.Add(abajoDerecha); tri.Add(abajo);
                }
            return Construida(v, n, uv, tri);
        }

        /// <summary>Columna abierta de radio 0,5 y alto 1 (de y = 0 a y = 1), normales hacia fuera, V a lo alto.</summary>
        private static Mesh Pilar(int lados, int anillos)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int y = 0; y <= anillos; y++)
            {
                float fy = y / (float)anillos;
                for (int x = 0; x <= lados; x++)
                {
                    float fx = x / (float)lados;
                    float theta = 2f * Mathf.PI * fx;
                    var d = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
                    v.Add(d * 0.5f + Vector3.up * fy); n.Add(d); uv.Add(new Vector2(fx, fy));
                }
            }
            for (int y = 0; y < anillos; y++)
                for (int x = 0; x < lados; x++)
                {
                    int a = y * (lados + 1) + x, derecha = a + 1, arriba = a + lados + 1, arribaDerecha = arriba + 1;
                    tri.Add(a); tri.Add(arriba); tri.Add(derecha);
                    tri.Add(derecha); tri.Add(arriba); tri.Add(arribaDerecha);
                }
            return Construida(v, n, uv, tri);
        }

        private static Mesh Construida(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tri)
        {
            var mesh = new Mesh();
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            var colores = new List<Color32>(v.Count);
            for (int i = 0; i < v.Count; i++) colores.Add(new Color32(255, 255, 255, 255));
            mesh.SetColors(colores);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Roca de caras planas (icosfera abollada), de diámetro ~1.</summary>
        private static Mesh Roca(Vector3 radios, int semilla, int subdivisiones, float aspereza)
        {
            var m = new MallaCel();
            m.Roca(Vector3.zero, radios, semilla, subdivisiones, aspereza);
            return m.Crear("Roca");
        }

        /// <summary>Esquirla de cristal: dos pirámides de base poligonal unidas por la base.</summary>
        private static Mesh Esquirla(int lados, float radio, float abajo, float arriba)
        {
            var m = new MallaCel();
            Vector2[] poligono = MallaCel.Poligono(lados, radio, 11f);
            m.Tronco(poligono, Vector3.zero, -abajo, 0f, 0f, 1f, false, false);
            m.Tronco(poligono, Vector3.zero, 0f, arriba, 1f, 0f, false, false);
            return m.Crear("Esquirla");
        }

        /// <summary>
        /// La espada del Juez, a lo largo de +X con la punta poco más allá del origen (al llegar, la punta se clava en el
        /// objetivo). La hoja es ancha en Z: volando de lado, desde la cámara se ve su cara.
        /// </summary>
        private static Mesh Espada()
        {
            var m = new MallaCel();
            // Se construye a lo alto (+Y) y se tumba: un cuarto de vuelta en Z lleva +Y a +X.
            m.Matriz = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -90f)) * Matrix4x4.Translate(new Vector3(0f, -1.05f, 0f));
            Vector2[] hoja = { new Vector2(0.026f, 0f), new Vector2(0f, 0.085f), new Vector2(-0.026f, 0f), new Vector2(0f, -0.085f) };
            m.Tronco(hoja, Vector3.zero, 0.02f, 0.95f, 1f, 0.62f, true, false);
            m.Tronco(hoja, Vector3.zero, 0.95f, 1.22f, 0.62f, 0f, false, false);
            m.Caja(new Vector3(0f, 0f, 0f), new Vector3(0.07f, 0.045f, 0.36f));
            m.Prisma(MallaCel.Poligono(6, 0.03f), Vector3.zero, -0.27f, -0.02f);
            m.Roca(new Vector3(0f, -0.31f, 0f), new Vector3(0.055f, 0.055f, 0.055f), 5, 0, 0.1f);
            return m.Crear("Espada");
        }

        /// <summary>Lanza de luz: bipirámide hexagonal a lo largo de +X, la punta poco más allá del origen.</summary>
        private static Mesh Lanza()
        {
            var m = new MallaCel();
            m.Matriz = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -90f)) * Matrix4x4.Translate(new Vector3(0f, -0.62f, 0f));
            Vector2[] seccion = MallaCel.Poligono(6, 0.055f);
            m.Tronco(seccion, Vector3.zero, 0f, 0.42f, 0f, 1f, false, false);
            m.Tronco(seccion, Vector3.zero, 0.42f, 0.72f, 1f, 0f, false, false);
            return m.Crear("Lanza");
        }

        /// <summary>
        /// El emblema del escudo: un escudo de caballero (borde recto arriba, punta abajo) facetado como una gema, abombado
        /// por delante y por detrás, en el plano XY (de cara a la cámara cuando la partícula se alinea con la vista).
        /// </summary>
        private static Mesh EscudoEmblema()
        {
            var m = new MallaCel();
            Vector3[] borde =
            {
                new Vector3(-0.5f, 0.5f, 0f), new Vector3(0f, 0.58f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, 0.08f, 0f),
                new Vector3(0.4f, -0.24f, 0f), new Vector3(0.22f, -0.46f, 0f), new Vector3(0f, -0.64f, 0f), new Vector3(-0.22f, -0.46f, 0f),
                new Vector3(-0.4f, -0.24f, 0f), new Vector3(-0.5f, 0.08f, 0f)
            };
            var frente = new Vector3(-0.06f, 0.06f, -0.3f);
            var dorso = new Vector3(0f, 0.02f, 0.18f);
            for (int i = 0; i < borde.Length; i++)
            {
                Vector3 a = borde[i], b = borde[(i + 1) % borde.Length];
                m.Tri(frente, a, b);
                m.Tri(dorso, a, b);
            }
            return m.Crear("Escudo");
        }

        /// <summary>Losa de piedra (un menhir tosco) con el pivote en la base: escalar Y la hace brotar de la mesa.</summary>
        private static Mesh Losa(int lados, float ancho, float fondo, float alto, int semilla)
        {
            var azar = new System.Random(semilla);
            var poligono = new Vector2[lados];
            for (int i = 0; i < lados; i++)
            {
                float angulo = (i * 360f / lados + ((float)azar.NextDouble() - 0.5f) * 30f) * Mathf.Deg2Rad;
                float r = 1f + ((float)azar.NextDouble() - 0.5f) * 0.35f;
                poligono[i] = new Vector2(Mathf.Cos(angulo) * ancho * r, Mathf.Sin(angulo) * fondo * r);
            }
            var m = new MallaCel();
            m.Tronco(poligono, Vector3.zero, 0f, alto * 0.8f, 1f, 0.84f, false, false);
            m.Tronco(poligono, Vector3.zero, alto * 0.8f, alto, 0.84f, 0.28f, false, true);
            return m.Crear("Losa");
        }

        // ============================================================== materiales
        private static Material M(string nombre)
        {
            if (Materiales.TryGetValue(nombre, out Material material) && material != null) return material;
            material = AssetDatabase.LoadAssetAtPath<Material>($"{CarpetaMateriales}/{nombre}.mat");
            if (material != null) Materiales[nombre] = material;
            return material;
        }

        /// <summary>
        /// Laboratorio de materiales para el banco de pruebas (no se guarda): en fila, una roca como partícula, la misma
        /// roca como pieza fija, una esquirla de cristal, una bola de polvo, una de humo arcano y un orbe de energía,
        /// grandes y quietos, para juzgar la luz, las bandas y la tinta de cada shader de cerca.
        /// </summary>
        public static GameObject Laboratorio()
        {
            var raiz = new GameObject("Vol_Laboratorio");
            float x = -2f;
            const float Paso = 0.8f;
            new CapaV(raiz.transform, "Roca_Particula", M("MV_Roca"), 20, Flujo.Malla).Malla(Malla("Vfx_Roca_A")).Rafaga(1).Vida(30f, 30f).Tam(0.6f, 0.6f)
                .Giro3D().En(x, 0f, 0f);
            Pieza(raiz.transform, "Roca_Pieza", Malla("Vfx_Roca_Grande"), M("MV_Roca_Cabeza"), 0.6f, new Vector3(x += Paso, 0f, 0f));
            new CapaV(raiz.transform, "Esquirla", M("MV_Cristal_Arcano"), 20, Flujo.Malla).Malla(Malla("Vfx_Esquirla")).Rafaga(1).Vida(30f, 30f).Tam(0.7f, 0.7f)
                .Giro3D().En(x += Paso, 0f, 0f);
            new CapaV(raiz.transform, "Polvo", M("MV_Humo_Polvo"), 10, Flujo.Volumen).Rafaga(1).Vida(30f, 30f).Tam(0.75f, 0.75f).En(x += Paso, 0f, 0f);
            new CapaV(raiz.transform, "Arcano", M("MV_Humo_Arcano"), 10, Flujo.Volumen).Rafaga(1).Vida(30f, 30f).Tam(0.75f, 0.75f).En(x += Paso, 0f, 0f);
            Pieza(raiz.transform, "Orbe", Malla("Vfx_Orbe"), M("MV_Energia_Nucleo"), 0.6f, new Vector3(x += Paso, 0f, 0f));

            // Fila de atrás: el emblema del escudo (alineado con la vista y local) y el orbe
            // del pacto, para juzgar la energía de frente.
            x = -2f;
            const float Atras = 0.9f;
            new CapaV(raiz.transform, "Emblema_Vista", M("MV_Escudo_Cristal"), 24, Flujo.Malla).Malla(Malla("Vfx_Escudo")).Rafaga(1).Vida(30f, 30f).Tam(0.8f, 0.8f)
                .Alineacion(ParticleSystemRenderSpace.View).En(x, 0.2f, Atras);
            new CapaV(raiz.transform, "Emblema_Local", M("MV_Escudo_Cristal"), 24, Flujo.Malla).Malla(Malla("Vfx_Escudo")).Rafaga(1).Vida(30f, 30f).Tam(0.8f, 0.8f)
                .En(x += Paso, 0.2f, Atras).Girada(55f, 0f, 0f);
            Pieza(raiz.transform, "Orbe_Pacto", Malla("Vfx_Orbe"), M("MV_Energia_Pacto"), 0.5f, new Vector3(x += Paso, 0.2f, Atras));
            return raiz;
        }

        private static Material Mat(string nombre, string shaderName, Action<Material> ajustar)
        {
            string ruta = $"{CarpetaMateriales}/{nombre}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (material != null && !_forzar)
            {
                Materiales[nombre] = material;
                return material;
            }
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Falta el shader " + shaderName);
            if (material == null)
            {
                material = new Material(shader) { name = nombre };
                AssetDatabase.CreateAsset(material, ruta);
            }
            else material.shader = shader;
            ajustar(material);
            EditorUtility.SetDirty(material);
            Materiales[nombre] = material;
            return material;
        }

        private static void Humo(string nombre, string luz, string medio, string sombra, string tinta, float fuerzaTinta, Color borde, float fuerzaBorde,
            Color emision, float fuerzaEmision, float grumos = 0.45f, float escalaGrumos = 2.4f, float grosorTinta = 0.05f)
        {
            Mat(nombre, "Descenso/VFX/Volumen", m =>
            {
                m.SetColor("_ColorLuz", Hex(luz));
                m.SetColor("_ColorMedio", Hex(medio));
                m.SetColor("_ColorSombra", Hex(sombra));
                m.SetColor("_ColorTinta", Hex(tinta, fuerzaTinta));
                m.SetColor("_ColorBorde", borde);
                m.SetFloat("_FuerzaBorde", fuerzaBorde);
                m.SetColor("_ColorEmision", emision);
                m.SetFloat("_Emision", fuerzaEmision);
                m.SetFloat("_Grumos", grumos);
                m.SetFloat("_EscalaGrumos", escalaGrumos);
                m.SetFloat("_Lobulos", 0.4f);
                m.SetFloat("_Tinta", grosorTinta);
                // Luz rasante desde arriba a la izquierda de la pantalla: la cara que mira a la cámara queda en el tono
                // medio, el lado de la luz en el claro y el contrario en sombra (las tres bandas se ven siempre).
                m.SetVector("_LuzVista", new Vector4(-0.72f, 0.55f, 0.3f, 0f));
                m.SetFloat("_CorteLuz", 0.42f);
                m.SetFloat("_CorteSombra", -0.05f);
                m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            });
        }

        private static void Energia(string nombre, Color nucleo, Color cuerpo, Color borde, float intensidad, float fresnel, float pesoNucleo, float escalones,
            Vector2 escalaRuido, Vector2 flujo, float fuerzaRuido, CullMode caras, float fundidoBase = 0f, float fundidoPunta = 0f, bool ruidoEnEspacio = false)
        {
            Mat(nombre, "Descenso/VFX/Energia", m =>
            {
                m.SetFloat("_RuidoEnEspacio", ruidoEnEspacio ? 1f : 0f);
                m.SetColor("_ColorNucleo", nucleo);
                m.SetColor("_ColorCuerpo", cuerpo);
                m.SetColor("_ColorBorde", borde);
                m.SetFloat("_Intensidad", intensidad);
                m.SetFloat("_Fresnel", fresnel);
                m.SetFloat("_Nucleo", pesoNucleo);
                m.SetFloat("_Escalones", escalones);
                m.SetVector("_EscalaRuido", escalaRuido);
                m.SetVector("_Flujo", flujo);
                m.SetFloat("_FuerzaRuido", fuerzaRuido);
                m.SetFloat("_FundidoBase", fundidoBase);
                m.SetFloat("_FundidoPunta", fundidoPunta);
                m.SetFloat("_Cull", (float)caras);
                m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            });
        }

        private static void Solido(string nombre, string luz, string medio, string sombra, Color borde, float fuerzaBorde, Color emision, float grosorTinta, string tinta, bool deParticula)
        {
            Mat(nombre, "Descenso/VFX/SolidoCel", m =>
            {
                m.SetColor("_ColorLuz", Hex(luz));
                m.SetColor("_ColorMedio", Hex(medio));
                m.SetColor("_ColorSombra", Hex(sombra));
                m.SetColor("_ColorBorde", borde);
                m.SetFloat("_FuerzaBorde", fuerzaBorde);
                m.SetColor("_ColorEmision", emision);
                m.SetFloat("_GrosorTinta", grosorTinta);
                m.SetColor("_ColorTinta", Hex(tinta));
                m.SetFloat("_CentroDeParticula", deParticula ? 1f : 0f);
            });
        }

        private static void Cel(string nombre, string nucleo, string cuerpo, string sombra, string tinta, float fuerzaTinta = 1f, float entrada = 0f, float hervor = 0.012f, float grosorTinta = 0.22f)
        {
            Mat(nombre, "Descenso/VFX/CelParticula", m =>
            {
                m.SetTexture("_MainTex", ArteGenerado.Textura("T_Vfx_Atlas"));
                m.SetFloat("_Celdas", Celda.Lado);
                m.SetColor("_ColorNucleo", Hex(nucleo));
                m.SetColor("_ColorCuerpo", Hex(cuerpo));
                m.SetColor("_ColorSombra", Hex(sombra));
                m.SetColor("_ColorTinta", Hex(tinta, fuerzaTinta));
                m.SetColor("_ColorHebra", Color.Lerp(Hex(nucleo), Color.white, 0.5f));
                m.SetFloat("_Entrada", entrada);
                m.SetFloat("_FiloErosion", entrada > 0f ? 9f : 6f);
                m.SetFloat("_Hervor", hervor);
                m.SetFloat("_Tinta", grosorTinta);
                m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            });
        }

        private static void Sello(string nombre, Color linea, Color halo, float grosor, float trazado)
        {
            Mat(nombre, "Descenso/VFX/Sello", m =>
            {
                m.SetColor("_ColorNucleo", linea);
                m.SetColor("_ColorHalo", halo);
                m.SetFloat("_Grosor", grosor);
                m.SetFloat("_Trazado", trazado);
                m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            });
        }

        private static void Estela(string nombre, string nucleo, string cuerpo, string sombra, string tinta)
        {
            Mat(nombre, "Descenso/VFX/CelEstela", m =>
            {
                m.SetColor("_ColorNucleo", Hex(nucleo));
                m.SetColor("_ColorCuerpo", Hex(cuerpo));
                m.SetColor("_ColorSombra", Hex(sombra));
                m.SetColor("_ColorTinta", Hex(tinta));
                m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            });
        }

        private static void CrearMateriales()
        {
            // ---- Humo, polvo y nubes (bolas iluminadas en tres tonos)
            Humo("MV_Humo_Polvo", "CDC6B2", "958F7C", "5E5A4D", "26241F", 0.6f, Hdr("FFF4DE", 1f), 0.18f, Color.black, 0f, 0.5f, 2.2f);
            Humo("MV_Humo_Arcano", "D6A8FF", "9257E0", "4E2690", "2A0E5C", 0.8f, Hdr("FF8FF0", 1.2f), 0.45f, Hdr("B04CFF", 1f), 0.7f);
            Humo("MV_Humo_ArcanoOscuro", "9C6CD0", "5E3590", "2E1748", "16081F", 0.85f, Hdr("FF7AE6", 1.2f), 0.5f, Hdr("B04CFF", 1f), 0.35f, 0.5f, 2.3f);
            Humo("MV_Humo_ArcanoBrillo", "FFF0FF", "EBB8FF", "B566F5", "4A1A8A", 0f, Hdr("FFFFFF", 1f), 0.3f, Hdr("F08CFF", 1f), 1.3f, 0.35f, 2f, 0f);
            Humo("MV_Humo_Oscuro", "6C3B4B", "3F1F2C", "1E0C15", "0A0306", 0.85f, Hdr("FF4A55", 1.2f), 0.35f, Color.black, 0f);
            Humo("MV_Humo_Sangre", "EC3540", "A3121F", "560712", "2A0208", 0.85f, Hdr("FF8F84", 1f), 0.2f, Color.black, 0f, 0.6f, 2.6f);
            Humo("MV_Humo_Icor", "B0204E", "6A0B2C", "300414", "120006", 0.9f, Hdr("FF5A8A", 1f), 0.25f, Color.black, 0f, 0.6f, 2.6f);
            Humo("MV_Humo_Carmesi", "FF8A66", "E21A2C", "7A0A18", "3A0410", 0.8f, Hdr("FFD0B0", 1f), 0.3f, Hdr("FF3A2A", 1f), 1.2f);
            Humo("MV_Humo_Luz", "FFFBEA", "FFE7A0", "F0BC55", "7A4A10", 0f, Hdr("FFFFFF", 1f), 0.3f, Hdr("FFD86A", 1f), 1f, 0.35f, 2f, 0f);
            Humo("MV_Humo_Curacion", "F2FFF6", "A8F7CC", "4CCB8E", "0E5A38", 0f, Hdr("FFFFFF", 1f), 0.3f, Hdr("7DFFB8", 1f), 0.9f, 0.35f, 2f, 0f);
            Humo("MV_Humo_Escudo", "EAF7FF", "AED8FF", "6A9EE0", "1C3A70", 0f, Hdr("FFFFFF", 1f), 0.3f, Hdr("A8DCFF", 1f), 0.8f, 0.35f, 2f, 0f);
            Humo("MV_Humo_Ceniza", "5A4A56", "362A33", "1A1219", "080406", 0.85f, Hdr("FF4A60", 1f), 0.25f, Color.black, 0f, 0.55f, 2.3f);

            // ---- Energía sobre mallas (aditiva, con Fresnel y flujo). Las esferas llevan el ruido en el espacio (sin costura).
            Energia("MV_Energia_Nucleo", Hdr("FFFFFF", 3f), Hdr("FFD8FF", 2.2f), Hdr("FFB8FF", 2.4f), 1.6f, 1.2f, 1.2f, 3f, new Vector2(5f, 3f), new Vector2(0f, 2f), 0.2f, CullMode.Back, 0f, 0f, true);
            // Columnas: el borde encendido y el centro casi transparente, con vetas que suben (una columna de luz, no un tubo).
            Energia("MV_Energia_ArcanoColumna", Hdr("FFE6FF", 1.3f), Hdr("8A30F0", 0.6f), Hdr("E080FF", 1.3f), 0.75f, 1.4f, 0.12f, 3f, new Vector2(8f, 1.2f), new Vector2(0f, 1.8f), 0.8f, CullMode.Off, 0.06f, 0.6f);
            Energia("MV_Energia_Pacto", Hdr("FFD0E0", 2.2f), Hdr("B0103A", 1.2f), Hdr("FF4AA0", 1.6f), 1.3f, 1.5f, 1.6f, 3f, new Vector2(5f, 3f), new Vector2(0f, 2.5f), 0.5f, CullMode.Back, 0f, 0f, true);
            Energia("MV_Energia_Sangre", Hdr("FFD0C0", 2.4f), Hdr("E0182A", 1.2f), Hdr("FF4040", 2.2f), 1.3f, 2.6f, 0.25f, 4f, new Vector2(3f, 6f), new Vector2(0f, -2f), 0.5f, CullMode.Off);
            Energia("MV_Energia_Luz", Hdr("FFFFFF", 1.2f), Hdr("FFC850", 0.55f), Hdr("FFF0B0", 1.2f), 0.7f, 1.4f, 0.12f, 3f, new Vector2(8f, 1.2f), new Vector2(0f, 1.6f), 0.8f, CullMode.Off, 0.06f, 0.6f);
            Energia("MV_Energia_LuzLanza", Hdr("FFFFFF", 2.4f), Hdr("FFD86A", 1.2f), Hdr("FFF0B0", 1.8f), 1.3f, 1.6f, 0.8f, 3f, new Vector2(3f, 3f), new Vector2(0f, 2f), 0.2f, CullMode.Back, 0f, 0f, true);
            Energia("MV_Energia_LuzNucleo", Hdr("FFFFFF", 2.6f), Hdr("FFF4D6", 1.8f), Hdr("FFFFFF", 2f), 1.4f, 1.2f, 1.2f, 2f, new Vector2(3f, 3f), new Vector2(0f, 2f), 0.15f, CullMode.Back, 0f, 0f, true);
            Energia("MV_Energia_Curacion", Hdr("F4FFF0", 2f), Hdr("4FE8A0", 0.9f), Hdr("C8FFD8", 1.6f), 1.1f, 1.6f, 0.4f, 3f, new Vector2(1f, 6f), new Vector2(0f, 1.8f), 0.5f, CullMode.Off, 0.15f, 0.35f);
            Energia("MV_Energia_CuracionOrbe", Hdr("F4FFF0", 2.2f), Hdr("4FE8A0", 1f), Hdr("C8FFD8", 1.6f), 1.3f, 2.2f, 0.9f, 3f, new Vector2(5f, 3f), new Vector2(0f, 1.5f), 0.4f, CullMode.Back, 0f, 0f, true);
            Energia("MV_Energia_Alma", Hdr("FFFFFF", 2.4f), Hdr("8FD8FF", 1f), Hdr("D8F4FF", 1.8f), 1.4f, 2f, 0.9f, 3f, new Vector2(5f, 3f), new Vector2(0f, 2f), 0.4f, CullMode.Back, 0f, 0f, true);

            // ---- Piezas sólidas (opacas, tres tonos y tinta)
            Solido("MV_Roca", "A7B3A4", "727F74", "414B48", Hdr("E8FFF4", 1f), 0.3f, Color.black, 0.012f, "0A1214", true);
            Solido("MV_Roca_Cabeza", "A7B3A4", "727F74", "414B48", Hdr("E8FFF4", 1f), 0.3f, Color.black, 0.014f, "0A1214", false);
            Solido("MV_Losa", "9AA89C", "667568", "38433F", Hdr("8FFFF0", 1.4f), 0.45f, Color.black, 0.012f, "0A1214", true);
            Solido("MV_Cristal_Arcano", "D99CFF", "9A4AEC", "4A1A92", Hdr("FFFFFF", 1.3f), 0.5f, Hdr("6A1CA8", 0.35f), 0.008f, "1E0838", true);
            Solido("MV_Escudo_Cristal", "A8D2FF", "5E98E4", "2E56A6", Hdr("E8F6FF", 1.2f), 0.4f, Hdr("1A3C78", 0.3f), 0.012f, "0A1A30", true);
            Solido("MV_Cristal_Hielo", "F0FAFF", "A8D4F4", "5A86C4", Hdr("FFFFFF", 1.5f), 0.55f, Hdr("3A6AA8", 0.4f), 0.008f, "0A1A30", true);
            Solido("MV_Esquirla_Oscura", "8A2230", "4E0E1A", "220408", Hdr("FF5A4A", 1.6f), 0.6f, Hdr("400008", 1f), 0.01f, "0C0003", true);
            Solido("MV_Espada", "94282E", "56121C", "26040C", Hdr("FF5A4A", 1.8f), 0.7f, Hdr("2E0004", 1f), 0.012f, "0C0003", false);

            // ---- Formas cel del atlas, en el mundo (se ocultan detrás de cartas y losas)
            Cel("MV_Cel_Chispas", "FFFFFF", "FFFFFF", "E4E4E4", "000000", 0f, 0f, 0f);
            Cel("MV_Cel_Sangre", "FF9A8C", "E0182A", "A00C20", "4A0612", 1f, 0f, 0.012f, 0.13f);
            Cel("MV_Cel_Icor", "FF5C8A", "9E1040", "4E071E", "1E040E", 1f, 0f, 0.012f, 0.13f);
            Cel("MV_Cel_Grieta", "6A625A", "2A2622", "121010", "000000", 1f, 0.3f);
            Cel("MV_Cel_Curacion", "F4FFE8", "7BF0A4", "28B46E", "0E5A38");
            Cel("MV_Cel_Luz", "FFFFFF", "FFE58A", "F2A93B", "7A4A10");
            Cel("MV_Cel_Arcano", "FBEEFF", "C47CFF", "6A28C8", "2A0E5C");
            Cel("MV_Cel_Runa", "F0FFFB", "5BE8DA", "1FA39C", "0B4A4C");
            Cel("MV_Cel_Hielo", "FFFFFF", "A8DCFF", "5A96D8", "1C3A70");
            Cel("MV_Cel_Tinta", "B3122F", "2A060E", "12040A", "000000", 1f, 0.35f);

            // ---- Sello del pacto (procedural)
            Sello("MV_Sello_Arcano", Hdr("F4C8FF", 2.6f), Hdr("A040FF", 1.1f), 0.018f, 0.35f);
            Sello("MV_Sello_Poder", Hdr("F4C8FF", 2.6f), Hdr("A040FF", 1.1f), 0.022f, 0.2f);

            // ---- Luz: resplandor (también tumbado en la mesa) y estelas
            Mat("MV_Resplandor", "Descenso/VFX/Resplandor", m =>
            {
                m.SetColor("_Color", Color.white);
                m.SetFloat("_Intensidad", 1f);
                m.SetFloat("_Caida", 2f);
                m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            });
            Estela("MV_Estela_Arcano", "FBEEFF", "C47CFF", "6A28C8", "2A0E5C");
            Estela("MV_Estela_Sangre", "FFB4A8", "E0182A", "8C0A1C", "3A0410");
            Estela("MV_Estela_Luz", "FFFFFF", "FFE58A", "F2A93B", "7A4A10");
            Estela("MV_Estela_Curacion", "F4FFE8", "7BF0A4", "28B46E", "0E5A38");
            CrearMaterialesCadenas();
            CrearMaterialesIsla();
        }

        // ================================================================== capas
        /// <summary>Qué flujos de vértice pide cada familia de shader.</summary>
        private enum Flujo { Cel, Volumen, Malla }

        /// <summary>Una capa de partículas de un efecto, configurada con llamadas encadenadas.</summary>
        private sealed class CapaV
        {
            public readonly GameObject Go;
            public readonly ParticleSystem Ps;
            public readonly ParticleSystemRenderer R;
            private readonly List<ParticleSystem.Burst> _rafagas = new List<ParticleSystem.Burst>();
            private bool _velocidad;

            public CapaV(Transform padre, string nombre, Material material, int orden, Flujo flujo)
            {
                Go = new GameObject(nombre);
                Go.transform.SetParent(padre, false);
                Ps = Go.AddComponent<ParticleSystem>();
                R = Go.GetComponent<ParticleSystemRenderer>();
                ParticleSystem.MainModule main = Ps.main;
                main.playOnAwake = true;
                main.loop = false;
                main.duration = 1f;
                main.startSpeed = 0f;
                main.startLifetime = 1f;
                main.startSize = 1f;
                main.startColor = Color.white;
                main.gravityModifier = 0f;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.maxParticles = 200;
                ParticleSystem.EmissionModule emission = Ps.emission;
                emission.enabled = true;
                emission.rateOverTime = 0f;
                ParticleSystem.ShapeModule shape = Ps.shape;
                shape.enabled = false;
                Ps.useAutoRandomSeed = false;
                Ps.randomSeed = Semilla(padre.root.name + "/" + padre.name + "/" + nombre);
                R.sharedMaterial = material;
                R.renderMode = ParticleSystemRenderMode.Billboard;
                R.alignment = ParticleSystemRenderSpace.View;
                R.sortingOrder = 100 + orden;
                R.shadowCastingMode = ShadowCastingMode.Off;
                R.receiveShadows = false;
                R.minParticleSize = 0f;
                R.maxParticleSize = 3f;
                var flujos = new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position };
                if (flujo == Flujo.Malla) flujos.Add(ParticleSystemVertexStream.Normal);
                flujos.Add(ParticleSystemVertexStream.Color);
                flujos.Add(ParticleSystemVertexStream.UV);
                flujos.Add(ParticleSystemVertexStream.AgePercent);
                flujos.Add(ParticleSystemVertexStream.StableRandomX);
                if (flujo != Flujo.Cel) flujos.Add(ParticleSystemVertexStream.Center);
                R.SetActiveVertexStreams(flujos);
            }

            private static uint Semilla(string texto)
            {
                uint hash = 2166136261u;
                foreach (char c in texto) hash = (hash ^ c) * 16777619u;
                return (hash & 0x7fffffffu) + 1u;
            }

            private static ParticleSystem.MinMaxCurve Entre(float a, float b) => Mathf.Approximately(a, b) ? new ParticleSystem.MinMaxCurve(a) : new ParticleSystem.MinMaxCurve(a, b);

            // ---- tiempo y emisión
            public CapaV Tiempo(float duracion, bool bucle = false, float retardo = 0f)
            {
                ParticleSystem.MainModule main = Ps.main;
                main.duration = duracion;
                main.loop = bucle;
                main.startDelay = retardo;
                return this;
            }

            public CapaV Bucle() => Tiempo(1f, true);

            public CapaV Rafaga(int cantidad, float en = 0f, int ciclos = 1, float intervalo = 0.05f)
            {
                _rafagas.Add(new ParticleSystem.Burst(en, (short)cantidad, (short)cantidad, ciclos, intervalo));
                ParticleSystem.EmissionModule emission = Ps.emission;
                emission.SetBursts(_rafagas.ToArray());
                return this;
            }

            public CapaV PorSegundo(float cantidad) { ParticleSystem.EmissionModule e = Ps.emission; e.rateOverTime = cantidad; return this; }
            public CapaV PorDistancia(float porUnidad) { ParticleSystem.EmissionModule e = Ps.emission; e.rateOverDistance = porUnidad; return this; }

            // ---- inicio de cada partícula
            public CapaV Vida(float min, float max) { ParticleSystem.MainModule m = Ps.main; m.startLifetime = Entre(min, max); return this; }
            public CapaV Rapidez(float min, float max) { ParticleSystem.MainModule m = Ps.main; m.startSpeed = Entre(min, max); return this; }
            public CapaV Tam(float min, float max) { ParticleSystem.MainModule m = Ps.main; m.startSize = Entre(min, max); return this; }

            public CapaV Tam3(Vector3 min, Vector3 max)
            {
                ParticleSystem.MainModule m = Ps.main;
                m.startSize3D = true;
                m.startSizeX = Entre(min.x, max.x);
                m.startSizeY = Entre(min.y, max.y);
                m.startSizeZ = Entre(min.z, max.z);
                return this;
            }

            public CapaV Tinte(Color a) { ParticleSystem.MainModule m = Ps.main; m.startColor = a; return this; }
            public CapaV Tinte(Color a, Color b) { ParticleSystem.MainModule m = Ps.main; m.startColor = new ParticleSystem.MinMaxGradient(a, b); return this; }
            public CapaV Max(int n) { ParticleSystem.MainModule m = Ps.main; m.maxParticles = n; return this; }
            public CapaV Mundo() { ParticleSystem.MainModule m = Ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; return this; }
            public CapaV Precalentar() { ParticleSystem.MainModule m = Ps.main; m.prewarm = true; return this; }

            /// <summary>Giro inicial en el plano de la vista (billboards), en grados.</summary>
            public CapaV Giro(float min, float max) { ParticleSystem.MainModule m = Ps.main; m.startRotation = Entre(min * Mathf.Deg2Rad, max * Mathf.Deg2Rad); return this; }

            /// <summary>Giro inicial al azar en los tres ejes (piezas 3D).</summary>
            public CapaV Giro3D()
            {
                ParticleSystem.MainModule m = Ps.main;
                m.startRotation3D = true;
                m.startRotationX = Entre(0f, 2f * Mathf.PI);
                m.startRotationY = Entre(0f, 2f * Mathf.PI);
                m.startRotationZ = Entre(0f, 2f * Mathf.PI);
                return this;
            }

            /// <summary>Giro inicial por ejes, en grados (una losa de pie: poca inclinación en X y Z, cualquier giro en Y).</summary>
            public CapaV GiroEjes(Vector3 min, Vector3 max)
            {
                ParticleSystem.MainModule m = Ps.main;
                m.startRotation3D = true;
                m.startRotationX = Entre(min.x * Mathf.Deg2Rad, max.x * Mathf.Deg2Rad);
                m.startRotationY = Entre(min.y * Mathf.Deg2Rad, max.y * Mathf.Deg2Rad);
                m.startRotationZ = Entre(min.z * Mathf.Deg2Rad, max.z * Mathf.Deg2Rad);
                return this;
            }

            /// <summary>Gravedad del mundo (1 = 9,81 m/s² hacia abajo).</summary>
            public CapaV Gravedad(float g) { ParticleSystem.MainModule m = Ps.main; m.gravityModifier = g; return this; }

            // ---- forma de emisión
            public CapaV En(float x, float y, float z = 0f) { Go.transform.localPosition = new Vector3(x, y, z); return this; }
            public CapaV En(Vector3 p) { Go.transform.localPosition = p; return this; }
            public CapaV Girada(float x, float y, float z) { Go.transform.localRotation = Quaternion.Euler(x, y, z); return this; }

            public CapaV Esfera(float radio, float grosor = 1f)
            {
                ParticleSystem.ShapeModule s = Ps.shape;
                s.enabled = true;
                s.shapeType = ParticleSystemShapeType.Sphere;
                s.radius = Mathf.Max(0.001f, radio);
                s.radiusThickness = grosor;
                return this;
            }

            /// <summary>Cono que sale por +Z de la forma; <paramref name="rotacion"/> lo orienta (-90, 0, 0) = hacia arriba, (0, 90, 0) = hacia +X.</summary>
            public CapaV Cono(float angulo, float radio, Vector3 rotacion)
            {
                ParticleSystem.ShapeModule s = Ps.shape;
                s.enabled = true;
                s.shapeType = ParticleSystemShapeType.Cone;
                s.angle = angulo;
                s.radius = Mathf.Max(0.001f, radio);
                s.radiusThickness = 1f;
                s.rotation = rotacion;
                return this;
            }

            /// <summary>Círculo tumbado en la mesa (plano XZ): las partículas salen hacia fuera por el suelo.</summary>
            public CapaV Circulo(float radio, float grosor = 1f)
            {
                ParticleSystem.ShapeModule s = Ps.shape;
                s.enabled = true;
                s.shapeType = ParticleSystemShapeType.Circle;
                s.radius = Mathf.Max(0.001f, radio);
                s.radiusThickness = grosor;
                s.arc = 360f;
                s.rotation = new Vector3(90f, 0f, 0f);
                return this;
            }

            /// <summary>Círculo en el plano XY de la capa (dentro de un hijo tumbado, eso es la mesa).</summary>
            public CapaV CirculoPlano(float radio, float grosor = 1f)
            {
                ParticleSystem.ShapeModule s = Ps.shape;
                s.enabled = true;
                s.shapeType = ParticleSystemShapeType.Circle;
                s.radius = Mathf.Max(0.001f, radio);
                s.radiusThickness = grosor;
                s.arc = 360f;
                s.rotation = Vector3.zero;
                return this;
            }

            public CapaV Caja(float x, float y, float z)
            {
                ParticleSystem.ShapeModule s = Ps.shape;
                s.enabled = true;
                s.shapeType = ParticleSystemShapeType.Box;
                s.scale = new Vector3(x, y, z);
                return this;
            }

            // ---- movimiento
            private ParticleSystem.VelocityOverLifetimeModule VelocidadBase()
            {
                ParticleSystem.VelocityOverLifetimeModule v = Ps.velocityOverLifetime;
                if (_velocidad) return v;
                _velocidad = true;
                v.enabled = true;
                v.space = ParticleSystemSimulationSpace.Local;
                v.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                v.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                return v;
            }

            public CapaV Velocidad(Vector3 min, Vector3 max)
            {
                ParticleSystem.VelocityOverLifetimeModule v = VelocidadBase();
                v.x = new ParticleSystem.MinMaxCurve(min.x, max.x);
                v.y = new ParticleSystem.MinMaxCurve(min.y, max.y);
                v.z = new ParticleSystem.MinMaxCurve(min.z, max.z);
                return this;
            }

            /// <summary>Sube <paramref name="distancia"/> frenando hasta pararse en la fracción <paramref name="hasta"/> de la vida.</summary>
            public CapaV Sube(float distancia, float hasta)
            {
                ParticleSystem.VelocityOverLifetimeModule v = Ps.velocityOverLifetime;
                _velocidad = true;
                v.enabled = true;
                v.space = ParticleSystemSimulationSpace.Local;
                float vida = Ps.main.startLifetime.constantMax;
                float k = 2f * distancia / Mathf.Max(0.01f, vida * hasta);
                var frena = new AnimationCurve(new Keyframe(0f, 1f, -1f / hasta, -1f / hasta), new Keyframe(hasta, 0f, -1f / hasta, 0f), new Keyframe(1f, 0f));
                var nada = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 0f));
                v.x = new ParticleSystem.MinMaxCurve(0f, nada);
                v.y = new ParticleSystem.MinMaxCurve(k, frena);
                v.z = new ParticleSystem.MinMaxCurve(0f, nada);
                return this;
            }

            /// <summary>Velocidad desde el centro de la capa (negativa = hacia el centro).</summary>
            public CapaV Radial(float min, float max)
            {
                ParticleSystem.VelocityOverLifetimeModule v = VelocidadBase();
                v.radial = new ParticleSystem.MinMaxCurve(min, max);
                return this;
            }

            /// <summary>Giro alrededor de los ejes de la capa (vueltas por segundo en radianes: π = media vuelta).</summary>
            public CapaV Orbital(Vector3 min, Vector3 max)
            {
                ParticleSystem.VelocityOverLifetimeModule v = VelocidadBase();
                v.orbitalX = new ParticleSystem.MinMaxCurve(min.x, max.x);
                v.orbitalY = new ParticleSystem.MinMaxCurve(min.y, max.y);
                v.orbitalZ = new ParticleSystem.MinMaxCurve(min.z, max.z);
                return this;
            }

            public CapaV Freno(float arrastre)
            {
                ParticleSystem.LimitVelocityOverLifetimeModule l = Ps.limitVelocityOverLifetime;
                l.enabled = true;
                l.limit = 1000f;
                l.dampen = 0f;
                l.drag = arrastre;
                l.multiplyDragByParticleSize = false;
                l.multiplyDragByParticleVelocity = false;
                return this;
            }

            public CapaV Ruido(float fuerza, float frecuencia = 0.8f, float desplazamiento = 0.5f)
            {
                ParticleSystem.NoiseModule n = Ps.noise;
                n.enabled = true;
                n.strength = fuerza;
                n.frequency = frecuencia;
                n.scrollSpeed = desplazamiento;
                n.quality = ParticleSystemNoiseQuality.Medium;
                return this;
            }

            public CapaV Heredar(float factor)
            {
                ParticleSystem.InheritVelocityModule h = Ps.inheritVelocity;
                h.enabled = true;
                h.mode = ParticleSystemInheritVelocityMode.Initial;
                h.curve = factor;
                return this;
            }

            /// <summary>Rebota en un plano (su +Y es la normal): la mesa bajo el efecto.</summary>
            public CapaV Rebote(Transform plano, float rebote, float amortigua)
            {
                ParticleSystem.CollisionModule c = Ps.collision;
                c.enabled = true;
                c.type = ParticleSystemCollisionType.Planes;
                c.mode = ParticleSystemCollisionMode.Collision3D;
                c.SetPlane(0, plano);
                c.bounce = rebote;
                c.dampen = amortigua;
                c.lifetimeLoss = 0f;
                c.radiusScale = 0.5f;
                return this;
            }

            // ---- a lo largo de la vida
            /// <summary>Tamaño a lo largo de la vida, como pares (tiempo, valor).</summary>
            public CapaV Crece(params float[] claves)
            {
                ParticleSystem.SizeOverLifetimeModule s = Ps.sizeOverLifetime;
                s.enabled = true;
                s.separateAxes = false;
                s.size = new ParticleSystem.MinMaxCurve(1f, Curva(claves));
                return this;
            }

            /// <summary>Tamaño por ejes (una losa que brota: sólo crece en Y).</summary>
            public CapaV CreceEjes(float[] x, float[] y, float[] z)
            {
                ParticleSystem.SizeOverLifetimeModule s = Ps.sizeOverLifetime;
                s.enabled = true;
                s.separateAxes = true;
                s.x = new ParticleSystem.MinMaxCurve(1f, Curva(x));
                s.y = new ParticleSystem.MinMaxCurve(1f, Curva(y));
                s.z = new ParticleSystem.MinMaxCurve(1f, Curva(z));
                return this;
            }

            /// <summary>Entera hasta <paramref name="desde"/> y se encoge hasta desaparecer (piezas sólidas: no se funden).</summary>
            public CapaV EncogeAlFinal(float desde) => Crece(0f, 1f, desde, 1f, 1f, 0f);

            /// <summary>Vida para los shaders cel, de volumen y de energía (alfa = vida): entera hasta <paramref name="hold"/> y se erosiona.</summary>
            public CapaV Erosion(float hold = 0.3f, float entrada = 0f, float final = 0f)
            {
                var alfas = new List<GradientAlphaKey>();
                if (entrada > 0f) { alfas.Add(new GradientAlphaKey(0f, 0f)); alfas.Add(new GradientAlphaKey(1f, entrada)); }
                else alfas.Add(new GradientAlphaKey(1f, 0f));
                alfas.Add(new GradientAlphaKey(1f, Mathf.Max(entrada + 0.01f, hold)));
                alfas.Add(new GradientAlphaKey(final, 1f));
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alfas.ToArray());
                ParticleSystem.ColorOverLifetimeModule c = Ps.colorOverLifetime;
                c.enabled = true;
                c.color = new ParticleSystem.MinMaxGradient(g);
                return this;
            }

            /// <summary>Resplandor: sube de golpe y se apaga (aquí el alfa sí es intensidad).</summary>
            public CapaV Fundido(float pico = 0.1f)
            {
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, pico), new GradientAlphaKey(0f, 1f) });
                ParticleSystem.ColorOverLifetimeModule c = Ps.colorOverLifetime;
                c.enabled = true;
                c.color = new ParticleSystem.MinMaxGradient(g);
                return this;
            }

            /// <summary>Giro en el plano de la vista a lo largo de la vida (grados por segundo).</summary>
            public CapaV Rota(float min, float max)
            {
                ParticleSystem.RotationOverLifetimeModule r = Ps.rotationOverLifetime;
                r.enabled = true;
                r.separateAxes = false;
                r.z = Entre(min * Mathf.Deg2Rad, max * Mathf.Deg2Rad);
                return this;
            }

            /// <summary>Giro en los tres ejes a lo largo de la vida (piezas 3D que dan vueltas), grados por segundo.</summary>
            public CapaV RotaEjes(float min, float max)
            {
                ParticleSystem.RotationOverLifetimeModule r = Ps.rotationOverLifetime;
                r.enabled = true;
                r.separateAxes = true;
                r.x = new ParticleSystem.MinMaxCurve(min * Mathf.Deg2Rad, max * Mathf.Deg2Rad);
                r.y = new ParticleSystem.MinMaxCurve(min * Mathf.Deg2Rad, max * Mathf.Deg2Rad);
                r.z = new ParticleSystem.MinMaxCurve(min * Mathf.Deg2Rad, max * Mathf.Deg2Rad);
                return this;
            }

            /// <summary>Giro a lo largo de la vida por ejes (grados por segundo): una espiral que gira sólo sobre Y.</summary>
            public CapaV RotaEjes3(Vector3 min, Vector3 max)
            {
                ParticleSystem.RotationOverLifetimeModule r = Ps.rotationOverLifetime;
                r.enabled = true;
                r.separateAxes = true;
                r.x = new ParticleSystem.MinMaxCurve(min.x * Mathf.Deg2Rad, max.x * Mathf.Deg2Rad);
                r.y = new ParticleSystem.MinMaxCurve(min.y * Mathf.Deg2Rad, max.y * Mathf.Deg2Rad);
                r.z = new ParticleSystem.MinMaxCurve(min.z * Mathf.Deg2Rad, max.z * Mathf.Deg2Rad);
                return this;
            }

            // ---- cómo se dibuja
            public CapaV Malla(params Mesh[] mallas)
            {
                R.renderMode = ParticleSystemRenderMode.Mesh;
                R.alignment = ParticleSystemRenderSpace.Local;
                if (mallas.Length == 1) R.mesh = mallas[0];
                else
                {
                    R.SetMeshes(mallas);
                    R.meshDistribution = ParticleSystemMeshDistribution.UniformRandom;
                }
                return this;
            }

            public CapaV Alineacion(ParticleSystemRenderSpace espacio) { R.alignment = espacio; return this; }

            public CapaV Estirado(float largo, float porVelocidad = 0f)
            {
                R.renderMode = ParticleSystemRenderMode.Stretch;
                R.lengthScale = largo;
                R.velocityScale = porVelocidad;
                R.cameraVelocityScale = 0f;
                return this;
            }

            /// <summary>Elige al nacer una celda del atlas cel entre <paramref name="cantidad"/> seguidas.</summary>
            public CapaV Celdas(int primera, int cantidad = 1)
            {
                ParticleSystem.TextureSheetAnimationModule t = Ps.textureSheetAnimation;
                t.enabled = true;
                t.mode = ParticleSystemAnimationMode.Grid;
                t.numTilesX = Celda.Lado;
                t.numTilesY = Celda.Lado;
                t.animation = ParticleSystemAnimationType.WholeSheet;
                t.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
                t.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                float total = Celda.Lado * Celda.Lado;
                t.startFrame = cantidad > 1 ? new ParticleSystem.MinMaxCurve(primera / total, (primera + cantidad - 0.01f) / total) : new ParticleSystem.MinMaxCurve((primera + 0.01f) / total);
                t.cycleCount = 1;
                return this;
            }

            /// <summary>
            /// Cada partícula deja su propia estela al moverse (hebras que suben girando). <paramref name="fraccionVida"/> es
            /// lo que dura la estela respecto a la vida de la partícula.
            /// </summary>
            public CapaV EstelaPorParticula(Material material, float fraccionVida, bool soloEstela = true)
            {
                ParticleSystem.TrailModule t = Ps.trails;
                t.enabled = true;
                t.mode = ParticleSystemTrailMode.PerParticle;
                t.lifetime = fraccionVida;
                t.textureMode = ParticleSystemTrailTextureMode.Stretch;
                t.sizeAffectsWidth = true;
                t.inheritParticleColor = true;
                t.dieWithParticles = true;
                t.minVertexDistance = 0.02f;
                t.worldSpace = true;
                t.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f)));
                R.trailMaterial = material;
                if (soloEstela) R.renderMode = ParticleSystemRenderMode.None;
                return this;
            }

            /// <summary>
            /// Cinta que une las partículas en orden (la estela de lo que se mueve). Con <paramref name="soloEstela"/> las
            /// partículas no se dibujan: sólo la cinta.
            /// </summary>
            public CapaV Estela(Material material, bool soloEstela = true)
            {
                ParticleSystem.TrailModule t = Ps.trails;
                t.enabled = true;
                t.mode = ParticleSystemTrailMode.Ribbon;
                t.ribbonCount = 1;
                t.textureMode = ParticleSystemTrailTextureMode.Stretch;
                t.sizeAffectsWidth = true;
                t.inheritParticleColor = true;
                t.dieWithParticles = true;
                t.minVertexDistance = 0.02f;
                t.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.15f)));
                R.trailMaterial = material;
                if (soloEstela) R.renderMode = ParticleSystemRenderMode.None;
                return this;
            }
        }

        private static AnimationCurve Curva(params float[] claves)
        {
            var curva = new AnimationCurve();
            for (int i = 0; i + 1 < claves.Length; i += 2) curva.AddKey(new Keyframe(claves[i], claves[i + 1]));
            for (int i = 0; i < curva.length; i++) curva.SmoothTangents(i, 0f);
            return curva;
        }

        // ============================================================ piezas y prefabs
        /// <summary>El plano de la mesa bajo el efecto (las piezas rebotan en él): lo alto de la carta.</summary>
        private static Transform Suelo(Transform raiz)
        {
            var go = new GameObject("Suelo");
            go.transform.SetParent(raiz, false);
            return go.transform;
        }

        /// <summary>Un hijo tumbado en la mesa: sus capas (alineadas en Local) quedan planas sobre ella.</summary>
        private static Transform Tumbado(Transform raiz, string nombre, float y)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(raiz, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return go.transform;
        }

        private static Transform Hijo(Transform padre, string nombre, Vector3 posicion)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            go.transform.localPosition = posicion;
            return go.transform;
        }

        /// <summary>Una pieza fija (MeshRenderer): la roca, la espada o el orbe que vuelan en la cabeza de un proyectil.</summary>
        private static GameObject Pieza(Transform padre, string nombre, Mesh malla, Material material, float escala, Vector3 posicion = default)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            go.transform.localPosition = posicion;
            go.transform.localScale = Vector3.one * escala;
            go.AddComponent<MeshFilter>().sharedMesh = malla;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        /// <summary>Destello de luz que nace y se apaga (billboard aditivo).</summary>
        private static CapaV Destello(Transform padre, string nombre, Color color, float tam, float vida, Vector3 en, float retardo = 0f, int orden = 30)
            => new CapaV(padre, nombre, M("MV_Resplandor"), orden, Flujo.Cel).Tiempo(0.2f, false, retardo).Rafaga(1).Vida(vida, vida).Tam(tam, tam)
                .Tinte(color).Fundido(0.08f).Crece(0f, 0.6f, 0.25f, 1f, 1f, 1.15f).En(en);

        /// <summary>La luz que el efecto echa sobre la mesa: un resplandor tumbado bajo él.</summary>
        private static CapaV LuzSuelo(Transform raiz, Color color, float tam, float vida, float retardo = 0f, float pico = 0.12f)
        {
            Transform plano = Tumbado(raiz, "Luz_Suelo", 0.012f);
            return new CapaV(plano, "Luz", M("MV_Resplandor"), -20, Flujo.Cel).Tiempo(0.2f, false, retardo).Rafaga(1).Vida(vida, vida).Tam(tam, tam)
                .Tinte(color).Fundido(pico).Alineacion(ParticleSystemRenderSpace.Local);
        }

        private static GameObject Efecto(string nombre, Action<Transform> construir, bool seguirDireccion = false, float duracion = 0f, float alzado = 0f)
        {
            string ruta = $"{CarpetaPrefabs}/{nombre}.prefab";
            var existente = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
            if (existente != null && !_forzar) return existente;
            var raiz = new GameObject(nombre);
            try
            {
                var vfx = raiz.AddComponent<VfxCel>();
                vfx.orientacion = OrientacionVfx.Mundo;
                vfx.seguirDireccion = seguirDireccion;
                vfx.duracion = duracion;
                vfx.alzado = alzado;
                construir(raiz.transform);
                vfx.capasTenibles = new ParticleSystem[0];
                return PrefabUtility.SaveAsPrefabAsset(raiz, ruta);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void Proyectil(string nombre, Action<Transform, Transform> construir, bool orientar3D, Vector3 giro, float arco, float alzado, float vidaTrasLlegar, AnimationCurve avance = null)
        {
            string ruta = $"{CarpetaPrefabs}/{nombre}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ruta) != null && !_forzar) return;
            var raiz = new GameObject(nombre);
            try
            {
                var proyectil = raiz.AddComponent<VfxProyectil>();
                proyectil.arcoEnMundo = true;
                proyectil.orientar3D = orientar3D;
                proyectil.giroCabeza = giro;
                proyectil.arco = arco;
                proyectil.alzado = alzado;
                proyectil.vidaTrasLlegar = vidaTrasLlegar;
                if (avance != null) proyectil.avance = avance;
                var cabeza = new GameObject("Cabeza");
                cabeza.transform.SetParent(raiz.transform, false);
                proyectil.cabeza = cabeza.transform;
                construir(cabeza.transform, raiz.transform);
                PrefabUtility.SaveAsPrefabAsset(raiz, ruta);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

    }
}
