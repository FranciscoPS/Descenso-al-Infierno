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
    /// Los efectos como prefabs de partículas por capas (Prefabs/Vfx), sus materiales de paleta (Materials/EfectosCel) y el
    /// catálogo que dice cuál se usa en cada momento (Resources/Vfx/CatalogoVfx). "Crear lo que falte" nunca
    /// sobrescribe: un prefab o un material que ya existe es tuyo. Cada efecto es una raíz con VfxCel y un hijo por
    /// capa (resplandor, humo, forma principal, destello, materia, chispas), todas con el atlas de formas cel.
    /// </summary>
    public static class VfxBuilder
    {
        private const string MaterialFolder = "Assets/DescensoCartas3D/Materials/EfectosCel";
        private const string PrefabFolder = "Assets/DescensoCartas3D/Prefabs/Vfx";
        private const string CatalogFolder = "Assets/DescensoCartas3D/Resources/Vfx";
        private const string CatalogPath = CatalogFolder + "/CatalogoVfx.asset";
        private static bool _force;
        private static readonly Dictionary<string, Material> Materiales = new Dictionary<string, Material>();

        [MenuItem("Tools/Descenso al Infierno/VFX/Crear los efectos que falten")]
        public static void CrearFaltantes() => Construir(false);

        [MenuItem("Tools/Descenso al Infierno/VFX/Regenerar todos los efectos (sobrescribe)")]
        public static void Regenerar()
        {
            if (!EditorUtility.DisplayDialog("Regenerar efectos", "Se rehacen desde el código los materiales y los prefabs de efectos y se reasigna el catálogo. Los cambios hechos a mano en ellos se pierden.", "Regenerar", "Cancelar")) return;
            Construir(true);
        }

        /// <summary>Rehace sólo los efectos nombrados (y crea lo que falte). El resto no se toca.</summary>
        public static void Rehacer(params string[] nombres)
        {
            Forzados.Clear();
            foreach (string nombre in nombres) Forzados.Add(nombre);
            try { Construir(false); }
            finally { Forzados.Clear(); }
        }

        private static readonly HashSet<string> Forzados = new HashSet<string>();

        public static void Construir(bool forzar)
        {
            _force = forzar;
            ArteGenerado.Pintar(false);
            foreach (string folder in new[] { MaterialFolder, PrefabFolder, CatalogFolder }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            Materiales.Clear();
            CrearMateriales();
            AssetDatabase.SaveAssets();
            CrearAmbiente();
            CrearCombate();
            AssetDatabase.SaveAssets();
            AsignarCatalogo();
            AssetDatabase.SaveAssets();
            _force = false;
        }

        // --------------------------------------------------------------- materiales
        private static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            color.a = alpha;
            return color;
        }

        private static Material M(string name) => Materiales.TryGetValue(name, out Material material) ? material : null;

        private static Material Asset(string name, string shaderName, Action<Material> setup)
        {
            string path = $"{MaterialFolder}/M_Cel_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null && !_force)
            {
                Materiales[name] = material;
                return material;
            }
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Falta el shader " + shaderName);
            if (material == null)
            {
                material = new Material(shader) { name = "M_Cel_" + name };
                AssetDatabase.CreateAsset(material, path);
            }
            else material.shader = shader;
            setup(material);
            EditorUtility.SetDirty(material);
            Materiales[name] = material;
            return material;
        }

        private static void Cel(string name, string core, string body, string shade, string ink, float inkAlpha = 1f, bool world = false, float entrada = 0f, float boil = 0.012f, float inkWidth = 0.22f)
        {
            Asset(name, "Descenso/VFX/CelParticula", m =>
            {
                m.SetTexture("_MainTex", ArteGenerado.Textura("T_Vfx_Atlas"));
                m.SetFloat("_Celdas", Celda.Lado);
                m.SetColor("_ColorNucleo", Hex(core));
                m.SetColor("_ColorCuerpo", Hex(body));
                m.SetColor("_ColorSombra", Hex(shade));
                m.SetColor("_ColorTinta", Hex(ink, inkAlpha));
                m.SetColor("_ColorHebra", Color.Lerp(Hex(core), Color.white, 0.5f));
                m.SetFloat("_Entrada", entrada);
                m.SetFloat("_FiloErosion", entrada > 0f ? 9f : 6f);
                m.SetFloat("_Hervor", boil);
                m.SetFloat("_Tinta", inkWidth);
                m.SetFloat("_ZTest", (float)(world ? CompareFunction.LessEqual : CompareFunction.Always));
            });
        }

        private const string LlamaPlanaShader = "Descenso/VFX/LlamaPlana";

        /// <summary>
        /// Paletas de las llamas de los braseros (shader LlamaPlana, siempre en el mundo): núcleo (casi blanco), claro (la
        /// llama de delante), cuerpo (la capa de atrás) y sombra (los jirones lejanos).
        /// </summary>
        private static readonly (string name, string core, string light, string body, string shade)[] PaletasLlamaBrasero =
        {
            ("Cian_Mundo", "F2FFFD", "86F5E8", "32CFC3", "137F7A"),
            ("Sangre_Mundo", "FFE0C8", "FF8A5C", "F0283A", "A80C22"),
        };

        private static void PaletaLlamaBrasero(Material m, (string name, string core, string light, string body, string shade) p)
        {
            m.SetColor("_ColorNucleo", Hex(p.core));
            m.SetColor("_ColorClaro", Hex(p.light));
            m.SetColor("_ColorCuerpo", Hex(p.body));
            m.SetColor("_ColorSombra", Hex(p.shade));
            m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
        }

        /// <summary>
        /// Crea los materiales de la llama de los braseros que falten (M_Cel_LlamaPlana_*). Público para que
        /// EntornoBuilder pueda crearlos también en batch; con <paramref name="guardar"/> escribe los assets al
        /// terminar. No sobrescribe los que ya existen salvo en una regeneración forzada.
        /// </summary>
        public static void CrearMaterialesLlamaPlana(bool guardar = true)
        {
            Directory.CreateDirectory(MaterialFolder);
            foreach (var paleta in PaletasLlamaBrasero)
                Asset("LlamaPlana_" + paleta.name, LlamaPlanaShader, m => PaletaLlamaBrasero(m, paleta));
            if (guardar) AssetDatabase.SaveAssets();
        }

        /// <summary>Menú de <see cref="RestablecerMaterialesLlamaPlana"/>, con confirmación.</summary>
        [MenuItem("Tools/Descenso al Infierno/VFX/Restablecer los materiales de la llama de los braseros (sobrescribe)")]
        public static void RestablecerMaterialesLlamaPlanaMenu()
        {
            if (!EditorUtility.DisplayDialog("Restablecer la llama de los braseros", "Los materiales M_Cel_LlamaPlana_* vuelven a los valores del shader y a su paleta. Los ajustes hechos a mano en ellos se pierden.", "Restablecer", "Cancelar")) return;
            RestablecerMaterialesLlamaPlana();
        }

        /// <summary>
        /// Rehace en limpio los materiales de la llama de los braseros que ya existen: todos los valores por defecto del
        /// shader y su paleta, sin propiedades de shaders anteriores. Se copian sobre el asset existente, así conserva su
        /// .meta y los prefabs siguen apuntando al mismo material. Es el paso explícito para que un ajuste hecho en el
        /// shader llegue a los materiales; a diferencia de la regeneración forzada no toca ningún otro efecto. Sin diálogo,
        /// para batch:
        /// <c>-executeMethod DescensoCartas3D.EditorTools.VfxBuilder.RestablecerMaterialesLlamaPlana</c>.
        /// </summary>
        public static void RestablecerMaterialesLlamaPlana()
        {
            Shader shader = Shader.Find(LlamaPlanaShader);
            if (shader == null) throw new InvalidOperationException("Falta el shader " + LlamaPlanaShader);
            int restablecidos = 0;
            foreach (var paleta in PaletasLlamaBrasero)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/M_Cel_LlamaPlana_{paleta.name}.mat");
                if (material == null) continue;
                var limpio = new Material(shader);
                try
                {
                    PaletaLlamaBrasero(limpio, paleta);
                    string nombre = material.name;
                    EditorUtility.CopySerialized(limpio, material);
                    material.name = nombre;
                }
                finally
                {
                    Object.DestroyImmediate(limpio);
                }
                EditorUtility.SetDirty(material);
                restablecidos++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[VfxBuilder] {restablecidos} material(es) de la llama de los braseros restablecidos a los valores del shader.");
        }

        /// <summary>Paleta de una llama grande (shader LlamaCel): núcleo, claro, cuerpo, borde y tinta.</summary>
        private static void LlamaMat(string name, string core, string light, string body, string shade, string ink, bool world = false)
        {
            Asset("Llama_" + name, "Descenso/VFX/LlamaCel", m =>
            {
                m.SetColor("_ColorNucleo", Hex(core));
                m.SetColor("_ColorClaro", Hex(light));
                m.SetColor("_ColorCuerpo", Hex(body));
                m.SetColor("_ColorSombra", Hex(shade));
                m.SetColor("_ColorTinta", Hex(ink, 0.9f));
                m.SetFloat("_ZTest", (float)(world ? CompareFunction.LessEqual : CompareFunction.Always));
            });
        }

        private static void Estela(string name, string core, string body, string shade, string ink)
        {
            Asset("Estela_" + name, "Descenso/VFX/CelEstela", m =>
            {
                m.SetColor("_ColorNucleo", Hex(core));
                m.SetColor("_ColorCuerpo", Hex(body));
                m.SetColor("_ColorSombra", Hex(shade));
                m.SetColor("_ColorTinta", Hex(ink));
            });
        }

        private static void CrearMateriales()
        {
            // Paletas: núcleo casi blanco, cuerpo saturado, sombra saturada y oscura, tinta del mismo matiz.
            (string name, string core, string body, string shade, string ink)[] palettes =
            {
                ("Fuego", "FFF6C8", "FFC83A", "F0721E", "7A1410"),
                ("Arcano", "FBEEFF", "B45CFF", "6A28C8", "2A0E5C"),
                ("Hierro", "FFFFFF", "C9DAF2", "7F93B8", "1E2A4A"),
                ("Luz", "FFFFFF", "FFE58A", "F2A93B", "7A4A10"),

                ("Cian", "F0FFFB", "5BE8DA", "1FA39C", "0B4A4C"),
                ("Verde", "F4FFE8", "7BF0A4", "28B46E", "0E5A38"),
                ("Hielo", "FFFFFF", "A8DCFF", "5A96D8", "1C3A70"),
                ("Piedra", "A6D3AE", "6E946E", "3B6351", "0B1F1E"),
                ("Oro", "FFF6D0", "F6D98A", "D9A441", "7A5A1E"),
                ("HumoOscuro", "C9B8D8", "6E5A86", "3A2E4E", "160F22"),
            };
            foreach (var p in palettes) Cel(p.name, p.core, p.body, p.shade, p.ink);
            // La sangre se dibuja con formas finas (chorros, gotas): su tinta es más delgada para que mande el rojo.
            Cel("Sangre", "FF9A8C", "E0182A", "A00C20", "4A0612", 1f, false, 0f, 0.012f, 0.13f);
            Cel("Icor", "FF5C8A", "9E1040", "4E071E", "1E040E", 1f, false, 0f, 0.012f, 0.13f);
            Cel("Humo", "F7F2E6", "D8D2C8", "A8A8A4", "3A4A4A", 0.75f);
            Cel("Tinta", "B3122F", "2A060E", "12040A", "000000");
            // Trazos: se dibujan de un extremo a otro y se borran por detrás (tajos, zarpazos, brochazos, grietas).
            Cel("Trazo_Hierro", "FFFFFF", "C9DAF2", "7F93B8", "1E2A4A", 1f, false, 0.4f);
            Cel("Trazo_Sangre", "FFB4A8", "E0182A", "8C0A1C", "3A0410", 1f, false, 0.4f);
            Cel("Trazo_Luz", "FFFFFF", "FFE58A", "F2A93B", "7A4A10", 1f, false, 0.4f);
            Cel("Trazo_Tinta", "B3122F", "2A060E", "12040A", "000000", 1f, false, 0.35f);
            Cel("Trazo_Grieta", "FF6A5C", "3A0A12", "16060A", "000000", 1f, false, 0.3f);
            // Teñibles: blancos, los colorea cada partícula (casillas y objetos de cualquier color, chispas, gotas).
            Cel("Tenible", "FFFFFF", "E6E6E6", "A8A8A8", "262626", 0.85f);
            Cel("Chispas", "FFFFFF", "FFFFFF", "E4E4E4", "000000", 0f, false, 0f, 0f);
            // Ambiente: se ocultan detrás de la geometría (prueba de profundidad normal).
            Cel("Cian_Mundo", "F0FFFB", "5BE8DA", "1FA39C", "0B4A4C", 1f, true);
            Cel("Sangre_Mundo", "FFB0A0", "F0283A", "9A0C20", "3A0410", 1f, true);
            Cel("Niebla", "74D2C6", "2F8F8C", "1B5C5E", "0E3A3D", 0.45f, true, 0f, 0.006f);
            Cel("Motas_Mundo", "FFFFFF", "FFFFFF", "E4E4E4", "000000", 0f, true, 0f, 0f);
            Cel("Ojos", "FFE0D0", "FF2A3C", "A00E20", "30040A", 1f, true, 0f, 0f);

            // Llamas grandes: una sola silueta que arde, con sus tonos por dentro.
            LlamaMat("Fuego", "FFF9DC", "FFE46A", "FFA928", "F0621A", "7A1410");
            LlamaMat("Arcano", "FFF4FF", "E3B0FF", "B45CFF", "7430D0", "2A0E5C");
            LlamaMat("Sangre", "FFE0C8", "FF8A5C", "F0283A", "A80C22", "3A0410");
            LlamaMat("Cian_Mundo", "F4FFFC", "A6FFF0", "5BE8DA", "1FA39C", "0B4A4C", true);
            LlamaMat("Sangre_Mundo", "FFE0C8", "FF8A5C", "F0283A", "A80C22", "3A0410", true);

            // La llama de los braseros (una sola, en un plano, al modo de Belmont's Curse), con las mismas paletas de mundo.
            CrearMaterialesLlamaPlana(false);

            Asset("Resplandor", "Descenso/VFX/Resplandor", m =>
            {
                m.SetColor("_Color", Color.white);
                m.SetFloat("_Intensidad", 0.8f);
                m.SetFloat("_Caida", 2f);
            });
            Estela("Arcano", "FBEEFF", "B45CFF", "6A28C8", "2A0E5C");
            Estela("Hierro", "FFFFFF", "C9DAF2", "7F93B8", "1E2A4A");
            Estela("Luz", "FFFFFF", "FFE58A", "F2A93B", "7A4A10");
            Estela("Sangre", "FF9A8C", "E0182A", "8C0A1C", "3A0410");
            Asset("Linea_Apuntado", "Descenso/VFX/LineaPintada", m =>
            {
                m.SetTexture("_MainTex", ArteGenerado.Textura("T_Guion"));
                m.SetTextureScale("_MainTex", new Vector2(2.6f, 1f));
                m.SetColor("_Color", Hex("FF4A5A"));
                m.SetFloat("_Velocidad", 2.2f);
                m.SetFloat("_ZTest", (float)CompareFunction.Always);
            });
            Asset("Cadena", "Descenso/VFX/LineaPintada", m =>
            {
                m.SetTexture("_MainTex", ArteGenerado.Textura("T_Cadena"));
                m.SetTextureScale("_MainTex", new Vector2(2.4f, 1f));
                m.SetColor("_Color", new Color(1f, 0.62f, 0.62f, 1f));
                m.SetFloat("_ZTest", (float)CompareFunction.Always);
            });
        }

        // ------------------------------------------------------------------- capas
        /// <summary>Una capa de partículas de un efecto, configurada con llamadas encadenadas.</summary>
        private sealed class Capa
        {
            public readonly GameObject Go;
            public readonly ParticleSystem Ps;
            public readonly ParticleSystemRenderer Render;
            private readonly List<ParticleSystem.Burst> _bursts = new List<ParticleSystem.Burst>();

            public Capa(Transform parent, string name, Material material, int order)
            {
                Go = new GameObject(name);
                Go.transform.SetParent(parent, false);
                Ps = Go.AddComponent<ParticleSystem>();
                Render = Go.GetComponent<ParticleSystemRenderer>();
                ParticleSystem.MainModule main = Ps.main;
                main.playOnAwake = true;
                main.loop = false;
                main.duration = 1f;
                main.startSpeed = 0f;
                main.startLifetime = 0.5f;
                main.startSize = 1f;
                main.startColor = Color.white;
                main.gravityModifier = 0f;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.maxParticles = 160;
                ParticleSystem.EmissionModule emission = Ps.emission;
                emission.enabled = true;
                emission.rateOverTime = 0f;
                ParticleSystem.ShapeModule shape = Ps.shape;
                shape.enabled = false;
                Ps.useAutoRandomSeed = false;
                Ps.randomSeed = Semilla(parent.name + "/" + name);
                Render.sharedMaterial = material;
                Render.renderMode = ParticleSystemRenderMode.Billboard;
                Render.alignment = ParticleSystemRenderSpace.Local;
                Render.sortingOrder = 100 + order;
                Render.shadowCastingMode = ShadowCastingMode.Off;
                Render.receiveShadows = false;
                Render.minParticleSize = 0f;
                Render.maxParticleSize = 20f;
                Render.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
                {
                    ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
                    ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX
                });
            }

            private static uint Semilla(string text)
            {
                uint hash = 2166136261u;
                foreach (char c in text) hash = (hash ^ c) * 16777619u;
                return (hash & 0x7fffffffu) + 1u;
            }

            private static ParticleSystem.MinMaxCurve Entre(float a, float b) => Mathf.Approximately(a, b) ? new ParticleSystem.MinMaxCurve(a) : new ParticleSystem.MinMaxCurve(a, b);

            public Capa Tiempo(float duration, bool loop = false, float delay = 0f)
            {
                ParticleSystem.MainModule main = Ps.main;
                main.duration = duration;
                main.loop = loop;
                main.startDelay = delay;
                return this;
            }

            public Capa Rafaga(int count, float at = 0f, int cycles = 1, float interval = 0.05f)
            {
                _bursts.Add(new ParticleSystem.Burst(at, (short)count, (short)count, cycles, interval));
                ParticleSystem.EmissionModule emission = Ps.emission;
                emission.SetBursts(_bursts.ToArray());
                return this;
            }

            public Capa Flujo(float perSecond) { ParticleSystem.EmissionModule emission = Ps.emission; emission.rateOverTime = perSecond; return this; }
            public Capa PorDistancia(float perUnit) { ParticleSystem.EmissionModule emission = Ps.emission; emission.rateOverDistance = perUnit; return this; }
            public Capa Vida(float min, float max) { ParticleSystem.MainModule main = Ps.main; main.startLifetime = Entre(min, max); return this; }
            public Capa Rapidez(float min, float max) { ParticleSystem.MainModule main = Ps.main; main.startSpeed = Entre(min, max); return this; }
            public Capa Tam(float min, float max) { ParticleSystem.MainModule main = Ps.main; main.startSize = Entre(min, max); return this; }
            public Capa Max(int count) { ParticleSystem.MainModule main = Ps.main; main.maxParticles = count; return this; }
            public Capa Mundo() { ParticleSystem.MainModule main = Ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; return this; }
            public Capa Precalentar() { ParticleSystem.MainModule main = Ps.main; main.prewarm = true; return this; }
            public Capa DeCara() { Render.alignment = ParticleSystemRenderSpace.View; return this; }
            /// <summary>Punto de la partícula que queda en su posición, en tamaños de partícula (0, 0.5 = apoyada en su base).</summary>
            public Capa Pivote(float x, float y) { Render.pivot = new Vector3(x, y, 0f); return this; }

            /// <summary>Nace en el perímetro de un rectángulo (el marco de una carta).</summary>
            public Capa Marco(float width, float height)
            {
                ParticleSystem.ShapeModule shape = Ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.BoxEdge;
                shape.scale = new Vector3(width, height, 0.001f);
                return this;
            }

            /// <summary>Se aleja en una dirección y vuelve al punto de partida a lo largo de su vida (un latido).</summary>
            public Capa Latido(float x, float y, float distance)
            {
                var curve = new AnimationCurve(new Keyframe(0f, 1f, -2f, -2f), new Keyframe(1f, -1f, -2f, -2f));
                float life = Ps.main.startLifetime.constantMax;
                float speed = distance / Mathf.Max(0.01f, life * 0.25f);
                ParticleSystem.VelocityOverLifetimeModule velocity = Ps.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.Local;
                velocity.x = new ParticleSystem.MinMaxCurve(x * speed, curve);
                velocity.y = new ParticleSystem.MinMaxCurve(y * speed, curve);
                velocity.z = new ParticleSystem.MinMaxCurve(0f, curve);
                return this;
            }

            public Capa En(float x, float y, float z = 0f) { Go.transform.localPosition = new Vector3(x, y, z); return this; }

            /// <summary>Tamaño distinto en ancho y alto (formas que no son cuadradas).</summary>
            public Capa Tam2(float width, float height, float variation = 0f)
            {
                ParticleSystem.MainModule main = Ps.main;
                main.startSize3D = true;
                main.startSizeX = Entre(width * (1f - variation), width * (1f + variation));
                main.startSizeY = Entre(height * (1f - variation), height * (1f + variation));
                main.startSizeZ = 1f;
                return this;
            }

            public Capa Giro(float minDegrees, float maxDegrees)
            {
                ParticleSystem.MainModule main = Ps.main;
                main.startRotation = Entre(minDegrees * Mathf.Deg2Rad, maxDegrees * Mathf.Deg2Rad);
                return this;
            }

            public Capa Tinte(Color color) { ParticleSystem.MainModule main = Ps.main; main.startColor = color; return this; }
            public Capa Tinte(Color a, Color b) { ParticleSystem.MainModule main = Ps.main; main.startColor = new ParticleSystem.MinMaxGradient(a, b); return this; }

            /// <summary>Elige al nacer una celda del atlas entre <paramref name="count"/> seguidas y la conserva toda la vida.</summary>
            public Capa Celdas(int first, int count = 1)
            {
                ParticleSystem.TextureSheetAnimationModule sheet = Ps.textureSheetAnimation;
                sheet.enabled = true;
                sheet.mode = ParticleSystemAnimationMode.Grid;
                sheet.numTilesX = Celda.Lado;
                sheet.numTilesY = Celda.Lado;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                float total = Celda.Lado * Celda.Lado;
                sheet.startFrame = count > 1 ? new ParticleSystem.MinMaxCurve(first / total, (first + count - 0.01f) / total) : new ParticleSystem.MinMaxCurve((first + 0.01f) / total);
                sheet.cycleCount = 1;
                return this;
            }

            /// <summary>Abanico en el plano del efecto: sale de un disco de radio dado, repartido en <paramref name="arc"/> grados alrededor de <paramref name="direction"/> (0 = +X, 90 = arriba).</summary>
            public Capa Abanico(float arc, float direction = 90f, float radius = 0.05f, float thickness = 1f)
            {
                ParticleSystem.ShapeModule shape = Ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = Mathf.Max(0.001f, radius);
                shape.radiusThickness = thickness;
                shape.arc = Mathf.Clamp(arc, 1f, 360f);
                shape.arcMode = ParticleSystemShapeMultiModeValue.Random;
                shape.rotation = new Vector3(0f, 0f, direction - arc * 0.5f);
                return this;
            }

            /// <summary>Línea horizontal de la que las partículas salen hacia arriba (el pie de una carta, un brasero).</summary>
            public Capa Borde(float halfLength)
            {
                ParticleSystem.ShapeModule shape = Ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.SingleSidedEdge;
                shape.radius = halfLength;
                return this;
            }

            /// <summary>Volumen de caja; las partículas nacen quietas dentro (se mueven con Velocidad).</summary>
            public Capa Caja(float x, float y, float z)
            {
                ParticleSystem.ShapeModule shape = Ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(x, y, z);
                return this;
            }

            public Capa Velocidad(Vector3 min, Vector3 max)
            {
                ParticleSystem.VelocityOverLifetimeModule velocity = Ps.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.Local;
                velocity.x = new ParticleSystem.MinMaxCurve(min.x, max.x);
                velocity.y = new ParticleSystem.MinMaxCurve(min.y, max.y);
                velocity.z = new ParticleSystem.MinMaxCurve(min.z, max.z);
                return this;
            }

            /// <summary>Velocidad radial (negativa = hacia el centro del efecto).</summary>
            public Capa Radial(float min, float max)
            {
                ParticleSystem.VelocityOverLifetimeModule velocity = Ps.velocityOverLifetime;
                if (!velocity.enabled)
                {
                    velocity.enabled = true;
                    velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                    velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                    velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                }
                velocity.radial = new ParticleSystem.MinMaxCurve(min, max);
                return this;
            }

            /// <summary>Gravedad hacia abajo en el plano del efecto (abajo en pantalla).</summary>
            public Capa Gravedad(float g)
            {
                ParticleSystem.ForceOverLifetimeModule force = Ps.forceOverLifetime;
                force.enabled = true;
                force.space = ParticleSystemSimulationSpace.Local;
                force.x = 0f;
                force.y = -g;
                force.z = 0f;
                return this;
            }

            public Capa Freno(float drag)
            {
                ParticleSystem.LimitVelocityOverLifetimeModule limit = Ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.limit = 1000f;
                limit.dampen = 0f;
                limit.drag = drag;
                limit.multiplyDragByParticleSize = false;
                limit.multiplyDragByParticleVelocity = false;
                return this;
            }

            /// <summary>
            /// Vida de la forma (alfa del color = vida para el shader cel): entera hasta <paramref name="hold"/> y
            /// después se erosiona hasta desaparecer. Con <paramref name="entrada"/> > 0 nace "des-erosionándose".
            /// </summary>
            public Capa Erosion(float hold = 0.3f, float entrada = 0f, float final = 0f)
            {
                var gradient = new Gradient();
                var alpha = new List<GradientAlphaKey>();
                if (entrada > 0f) { alpha.Add(new GradientAlphaKey(0f, 0f)); alpha.Add(new GradientAlphaKey(1f, entrada)); }
                else alpha.Add(new GradientAlphaKey(1f, 0f));
                alpha.Add(new GradientAlphaKey(1f, Mathf.Max(entrada + 0.01f, hold)));
                alpha.Add(new GradientAlphaKey(final, 1f));
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alpha.ToArray());
                ParticleSystem.ColorOverLifetimeModule color = Ps.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(gradient);
                return this;
            }

            /// <summary>Resplandor: sube de golpe y se apaga (aquí el alfa sí es intensidad).</summary>
            public Capa Fundido(float peakAt = 0.1f)
            {
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, peakAt), new GradientAlphaKey(0f, 1f) });
                ParticleSystem.ColorOverLifetimeModule color = Ps.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(gradient);
                return this;
            }

            /// <summary>Curva de tamaño a lo largo de la vida, como pares (tiempo, valor).</summary>
            public Capa Crece(params float[] keys)
            {
                var curve = new AnimationCurve();
                for (int i = 0; i + 1 < keys.Length; i += 2) curve.AddKey(new Keyframe(keys[i], keys[i + 1]));
                for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
                ParticleSystem.SizeOverLifetimeModule size = Ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, curve);
                return this;
            }

            public Capa Rota(float minDegreesPerSecond, float maxDegreesPerSecond)
            {
                ParticleSystem.RotationOverLifetimeModule rotation = Ps.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = Entre(minDegreesPerSecond * Mathf.Deg2Rad, maxDegreesPerSecond * Mathf.Deg2Rad);
                return this;
            }

            public Capa Ruido(float strength, float frequency = 0.6f, float scroll = 0.4f)
            {
                ParticleSystem.NoiseModule noise = Ps.noise;
                noise.enabled = true;
                noise.strength = strength;
                noise.frequency = frequency;
                noise.scrollSpeed = scroll;
                noise.quality = ParticleSystemNoiseQuality.Medium;
                noise.separateAxes = true;
                noise.strengthX = strength;
                noise.strengthY = strength;
                noise.strengthZ = 0f;
                return this;
            }

            /// <summary>Alarga la partícula en la dirección en que vuela (chispas, gotas, líneas de velocidad).</summary>
            public Capa Estirado(float length, float bySpeed = 0f)
            {
                Render.renderMode = ParticleSystemRenderMode.Stretch;
                Render.lengthScale = length;
                Render.velocityScale = bySpeed;
                Render.cameraVelocityScale = 0f;
                return this;
            }

            /// <summary>Cae hacia abajo a <paramref name="speed"/> durante la primera fracción <paramref name="until"/> de la vida y se queda clavada.</summary>
            public Capa Caida(float speed, float until)
            {
                var curve = new AnimationCurve(new Keyframe(0f, 1f, 0f, 0f), new Keyframe(until, 1f, 0f, 0f), new Keyframe(until + 0.02f, 0f, 0f, 0f), new Keyframe(1f, 0f, 0f, 0f));
                ParticleSystem.VelocityOverLifetimeModule velocity = Ps.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.Local;
                velocity.x = new ParticleSystem.MinMaxCurve(0f, curve);
                velocity.y = new ParticleSystem.MinMaxCurve(-speed, curve);
                velocity.z = new ParticleSystem.MinMaxCurve(0f, curve);
                return this;
            }

            public Capa Heredar(float multiplier)
            {
                ParticleSystem.InheritVelocityModule inherit = Ps.inheritVelocity;
                inherit.enabled = true;
                inherit.mode = ParticleSystemInheritVelocityMode.Initial;
                inherit.curve = multiplier;
                return this;
            }
        }

        // ------------------------------------------------------------ ayudas de capa
        private static Capa Resplandor(Transform root, Color color, float size, float life, float delay = 0f, int order = 0)
            => new Capa(root, "Resplandor", M("Resplandor"), order).Tiempo(0.3f, false, delay).Rafaga(1).Vida(life, life).Tam(size, size).Tinte(color).Fundido(0.08f).Crece(0f, 0.7f, 0.2f, 1f, 1f, 1.15f);

        /// <summary>El blanco de dos cuadros con el que nace todo golpe: una estrella de puntas, nunca un disco.</summary>
        private static Capa Fogonazo(Transform root, float size, float delay = 0f, int order = 32)
            => new Capa(root, "Fogonazo", M("Chispas"), order).Tiempo(0.3f, false, delay).Rafaga(1).Vida(0.1f, 0.1f).Tam(size * 2.1f, size * 2.1f).Celdas(Celda.Estrella, 3).Giro(0f, 360f).Erosion(0.6f).Crece(0f, 1f, 0.5f, 0.8f, 1f, 0.62f);

        /// <summary>Estrella de puntas desiguales: nace pasada de tamaño, encoge y se erosiona desde las puntas.</summary>
        private static Capa Estrella(Transform root, string name, Material material, float size, float life, float delay = 0f, int order = 25)
            => new Capa(root, name, material, order).Tiempo(0.3f, false, delay).Rafaga(1).Vida(life, life).Tam(size, size).Celdas(Celda.Estrella, 3).Giro(0f, 360f).Erosion(0.22f).Crece(0f, 1.18f, 0.14f, 1f, 1f, 0.86f);

        /// <summary>Nubes de humo: salen despacio, crecen y se rompen lóbulo a lóbulo.</summary>
        private static Capa Humo(Transform root, Material material, int count, float sizeMin, float sizeMax, float speed, float lifeMin, float lifeMax, float radius = 0.3f, float delay = 0.03f, int order = 10, float arc = 360f, float direction = 90f)
            => new Capa(root, "Humo", material, order).Tiempo(0.4f, false, delay).Rafaga(count).Vida(lifeMin, lifeMax).Tam(sizeMin, sizeMax).Rapidez(speed * 0.5f, speed).Celdas(Celda.Nube, 4)
                .Abanico(arc, direction, radius).Giro(0f, 360f).Rota(-25f, 25f).Freno(2.2f).Velocidad(new Vector3(0f, 0.25f, 0f), new Vector3(0f, 0.6f, 0f)).Erosion(0.3f).Crece(0f, 0.55f, 0.25f, 0.95f, 1f, 1.25f);

        /// <summary>Chispas rápidas alineadas con su vuelo, que mueren enseguida.</summary>
        private static Capa Chispas(Transform root, Color a, Color b, int count, float speedMin, float speedMax, float size, float lifeMin, float lifeMax, float gravity = 5f, float arc = 360f, float direction = 90f, float delay = 0.02f, int order = 40)
            => new Capa(root, "Chispas", M("Chispas"), order).Tiempo(0.3f, false, delay).Rafaga(count).Vida(lifeMin, lifeMax).Tam(size * 1.3f, size * 2.1f).Rapidez(speedMin, speedMax).Celdas(Celda.Chispa)
                .Abanico(arc, direction, 0.12f).Estirado(3.2f).Tinte(a, b).Freno(3.5f).Gravedad(gravity).Erosion(0.35f);

        /// <summary>Pavesas: motas que flotan hacia arriba meciéndose, lo último que queda de un efecto.</summary>
        private static Capa Pavesas(Transform root, Color a, Color b, int count, float lifeMin, float lifeMax, float radius = 0.5f, float rise = 0.8f, float delay = 0.05f, int order = 42)
            => new Capa(root, "Pavesas", M("Chispas"), order).Tiempo(0.5f, false, delay).Rafaga(count).Vida(lifeMin, lifeMax).Tam(0.06f, 0.14f).Rapidez(0.4f, 1.6f).Celdas(Celda.Brasa)
                .Abanico(360f, 90f, radius).Giro(0f, 360f).Rota(-180f, 180f).Tinte(a, b).Freno(2.5f).Velocidad(new Vector3(0f, rise * 0.5f, 0f), new Vector3(0f, rise, 0f)).Ruido(0.6f, 0.9f, 0.6f).Erosion(0.55f);

        /// <summary>Lenguas de fuego que suben: el cuerpo de cualquier llama.</summary>
        private static Capa Lenguas(Transform root, string name, Material material, int count, float width, float height, float speedMin, float speedMax, float lifeMin, float lifeMax, float halfLength, float delay = 0.02f, int order = 20)
            => new Capa(root, name, material, order).Tiempo(0.4f, false, delay).Rafaga(count).Vida(lifeMin, lifeMax).Tam2(width, height, 0.25f).Rapidez(speedMin, speedMax).Celdas(Celda.Lengua, 4)
                .Borde(halfLength).Giro(-14f, 14f).Freno(1.2f).Erosion(0.18f).Crece(0f, 0.75f, 0.2f, 1f, 1f, 0.9f);

        /// <summary>
        /// Una llama grande, entera: nace apoyada en su base, crece de golpe, arde un momento y se deshace en jirones.
        /// </summary>
        private static Capa LlamaGrande(Transform root, string name, Material material, float width, float height, float life, float delay = 0f, int order = 20, float hold = 0.45f)
            => new Capa(root, name, material, order).Tiempo(0.3f, false, delay).Rafaga(1).Vida(life, life).Tam2(width, height).Pivote(0f, 0.34f).DeCara()
                .Erosion(hold).Crece(0f, 0.35f, 0.14f, 1.08f, 0.3f, 1f, 1f, 1.06f);

        /// <summary>Una llama grande que arde sin fin (una sola partícula que se releva sin corte).</summary>
        private static Capa LlamaPerpetua(Transform root, string name, Material material, float width, float height, int order = 20)
            => new Capa(root, name, material, order).Tiempo(600f, true).Rafaga(1).Vida(600f, 600f).Tam2(width, height).Pivote(0f, 0.34f).DeCara().Erosion(0.999f, 0f, 1f);

        /// <summary>Trozos de materia con gravedad y giro (esquirlas, cascotes).</summary>
        private static Capa Trozos(Transform root, Material material, int cell, int cells, int count, float sizeMin, float sizeMax, float speedMin, float speedMax, float gravity, float lifeMin, float lifeMax, float arc = 360f, float direction = 90f, int order = 38)
            => new Capa(root, "Trozos", material, order).Tiempo(0.3f, false, 0.02f).Rafaga(count).Vida(lifeMin, lifeMax).Tam(sizeMin, sizeMax).Rapidez(speedMin, speedMax).Celdas(cell, cells)
                .Abanico(arc, direction, 0.15f).Giro(0f, 360f).Rota(-540f, 540f).Gravedad(gravity).Freno(0.8f).Erosion(0.75f);

        private static Capa Destellos(Transform root, Material material, int count, float sizeMin, float sizeMax, float radius, float lifeMin, float lifeMax, float delay = 0.04f, int cycles = 3, int order = 44)
            => new Capa(root, "Destellos", material, order).Tiempo(0.6f, false, delay).Rafaga(Mathf.Max(1, count / cycles), 0f, cycles, 0.09f).Vida(lifeMin, lifeMax).Tam(sizeMin, sizeMax).Celdas(Celda.Destello)
                .Abanico(360f, 90f, radius).Rapidez(0f, 0.2f).Erosion(0.3f).Crece(0f, 0.3f, 0.2f, 1.15f, 0.45f, 0.9f, 1f, 0.5f);

        // ----------------------------------------------------------------- prefabs
        private static GameObject Prefab(string name, Action<Transform> build, OrientacionVfx orientation = OrientacionVfx.Pantalla, bool follow = false, float duration = 0f, float lift = 0.15f)
        {
            string path = $"{PrefabFolder}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !_force && !Forzados.Contains(name)) return existing;
            var root = new GameObject(name);
            try
            {
                var vfx = root.AddComponent<VfxCel>();
                vfx.orientacion = orientation;
                vfx.seguirDireccion = follow;
                vfx.duracion = duration;
                vfx.alzado = lift;
                build(root.transform);
                // Las capas con el material teñible (y el resplandor que las acompaña) toman el color que dé el juego.
                var tintable = new List<ParticleSystem>();
                bool any = false;
                foreach (ParticleSystemRenderer renderer in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    if (renderer.sharedMaterial == M("Tenible")) { any = true; break; }
                if (any)
                    foreach (ParticleSystemRenderer renderer in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
                        if (renderer.sharedMaterial == M("Tenible") || renderer.sharedMaterial == M("Resplandor")) tintable.Add(renderer.GetComponent<ParticleSystem>());
                vfx.capasTenibles = tintable.ToArray();
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static T Cargar<T>(string name) where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{name}.prefab");
            return prefab != null ? prefab.GetComponent<T>() : null;
        }

        // ---------------------------------------------------------------- ambiente
        private static void Llama(Transform root, Material material, Color ember)
        {
            // Fuego de brasero: una llama grande de cara a la cámara y motas que se le escapan.
            LlamaPerpetua(root, "Llama", material, 1.35f, 2.0f, 2).Pivote(0f, 0.5f);
            new Capa(root, "Motas", M("Motas_Mundo"), 3).Tiempo(1f, true).Flujo(5f).Vida(0.9f, 1.6f).Tam(0.04f, 0.085f).Rapidez(0.5f, 1.0f).Celdas(Celda.Punto)
                .Borde(0.16f).Tinte(ember, Color.white).Ruido(0.35f, 1.1f, 0.5f).Erosion(0.5f).DeCara().Precalentar().Max(20).En(0f, 0.3f);
        }

        private static void CrearAmbiente()
        {
            Prefab("Vfx_Llama_Cian", root => Llama(root, M("Llama_Cian_Mundo"), Hex("5BE8DA")), OrientacionVfx.Libre, false, -1f, 0f);
            Prefab("Vfx_Llama_Carmesi", root => Llama(root, M("Llama_Sangre_Mundo"), Hex("FF5A4A")), OrientacionVfx.Libre, false, -1f, 0f);

            Prefab("Vfx_Niebla_Abismo", root =>
            {
                // Bancos de niebla en tres tonos planos que nacen y mueren por erosión, derivando despacio.
                new Capa(root, "Bancos", M("Niebla"), -50).Tiempo(10f, true).Flujo(1.5f).Vida(20f, 28f).Tam(7f, 12f).Celdas(Celda.Nube, 4)
                    .Caja(46f, 3.5f, 34f).Giro(0f, 360f).Rota(-2f, 2f).Velocidad(new Vector3(0.12f, 0f, 0f), new Vector3(0.3f, 0.05f, 0f))
                    .Erosion(0.72f, 0.16f).DeCara().Precalentar().Max(70);
            }, OrientacionVfx.Libre, false, -1f, 0f);

            Prefab("Vfx_Motas_Abismo", root =>
            {
                new Capa(root, "Motas", M("Motas_Mundo"), -10).Tiempo(5f, true).Flujo(7f).Vida(6f, 9f).Tam(0.045f, 0.1f).Celdas(Celda.Punto)
                    .Caja(24f, 7f, 16f).Tinte(Hex("5BE8DA"), Hex("C9FFF6")).Velocidad(new Vector3(-0.05f, 0.08f, 0f), new Vector3(0.08f, 0.22f, 0f)).Ruido(0.25f, 0.4f, 0.2f)
                    .Erosion(0.7f, 0.15f).DeCara().Precalentar().Max(90);
            }, OrientacionVfx.Libre, false, -1f, 0f);

            Prefab("Vfx_Ojos", root =>
            {
                // Un par de ojos rojos que se abren, parpadean y se cierran en la oscuridad.
                foreach (float x in new[] { -0.2f, 0.2f })
                    new Capa(root, x < 0f ? "Ojo_Izq" : "Ojo_Der", M("Ojos"), -5).Tiempo(6.5f, true, 0.5f).Rafaga(1).Vida(4.6f, 4.6f).Tam2(0.34f, 0.2f).Celdas(Celda.Ojo)
                        .Erosion(0.82f, 0.08f).Crece(0f, 1f, 0.5f, 1f, 0.53f, 0.2f, 0.57f, 1f, 1f, 1f).DeCara().En(x, 0f);
            }, OrientacionVfx.Libre, false, -1f, 0f);
        }

        // ----------------------------------------------------------------- combate
        private static void CrearCombate()
        {
            Color violeta = Hex("C58BFF"), lila = Hex("F0D8FF"), crema = Hex("FFF1C2"), ambar = Hex("FFB23E");
            Color rojo = Hex("E0182A"), rojoClaro = Hex("FF6A5C"), granate = Hex("8C0A1C");
            Color oro = Hex("FFD86A"), acero = Hex("C9DAF2"), hielo = Hex("A8DCFF"), verde = Hex("7BF0A4");

            // ---- Impactos (el +X del prefab es la dirección del golpe)
            Prefab("Vfx_Impacto_Fuego", root =>
            {
                // Fuego arcano del mago: el objetivo prende en UNA llamarada grande (otra detrás le da fondo), con el
                // estallido del golpe, volutas que saltan, humo lila y pavesas.
                Resplandor(root, violeta, 3.8f, 0.5f);
                Humo(root, M("HumoOscuro"), 5, 0.7f, 1.2f, 1.6f, 0.8f, 1.25f, 0.3f);
                LlamaGrande(root, "Llama_Fondo", M("Llama_Arcano"), 2.5f, 2.5f, 0.62f, 0.05f, 18, 0.35f).Tinte(new Color(0.6f, 0.5f, 0.85f, 1f));
                Estrella(root, "Estrella", M("Arcano"), 2.5f, 0.3f);
                LlamaGrande(root, "Llama", M("Llama_Arcano"), 1.9f, 3.1f, 0.78f, 0.03f, 23);
                new Capa(root, "Volutas", M("Arcano"), 22).Tiempo(0.3f, false, 0.04f).Rafaga(6).Vida(0.4f, 0.65f).Tam(0.4f, 0.7f).Rapidez(2f, 4.5f).Celdas(Celda.Voluta, 2)
                    .Abanico(360f, 90f, 0.2f).Giro(0f, 360f).Rota(-220f, 220f).Freno(3f).Erosion(0.2f);
                Estrella(root, "Estrella_Blanca", M("Chispas"), 1.9f, 0.2f, 0f, 31);
                Fogonazo(root, 1.5f);
                Chispas(root, lila, violeta, 12, 5f, 10f, 0.2f, 0.2f, 0.36f, 2f);
                Pavesas(root, lila, violeta, 16, 0.8f, 1.5f);
            }, OrientacionVfx.Pantalla, true);

            Prefab("Vfx_Impacto_Hierro", root =>
            {
                // Hierro del tanque: un tajo que cruza, esquirlas, chispas calientes y polvo.
                Resplandor(root, acero, 3.0f, 0.3f);
                Humo(root, M("Humo"), 3, 0.5f, 0.8f, 1.2f, 0.5f, 0.8f, 0.25f);
                new Capa(root, "Tajo", M("Trazo_Hierro"), 24).Tiempo(0.3f).Rafaga(1).Vida(0.3f, 0.3f).Tam2(2.9f, 2.9f).Celdas(Celda.Tajo, 3).Giro(-18f, 18f).Erosion(0.45f).Crece(0f, 0.9f, 0.3f, 1.05f, 1f, 1.1f);
                new Capa(root, "Lineas", M("Chispas"), 23).Tiempo(0.3f).Rafaga(4).Vida(0.16f, 0.24f).Tam(0.6f, 1.0f).Rapidez(7f, 12f).Celdas(Celda.Linea)
                    .Abanico(40f, 0f, 0.3f).Estirado(3.2f).Tinte(Color.white, acero).Freno(4f).Erosion(0.3f);
                Estrella(root, "Estrella", M("Chispas"), 1.7f, 0.18f, 0.03f, 31);
                Fogonazo(root, 1.2f, 0.02f);
                Trozos(root, M("Hierro"), Celda.Esquirla, 3, 9, 0.32f, 0.6f, 3.5f, 7f, 11f, 0.5f, 0.85f, 130f, 0f);
                Chispas(root, crema, ambar, 18, 6f, 12f, 0.2f, 0.2f, 0.42f, 7f, 150f, 0f);
            }, OrientacionVfx.Pantalla, true);

            Prefab("Vfx_Impacto_Luz", root =>
            {
                // Luz de la curadora: destello, rayos que suben, plumas que caen despacio y motas doradas.
                Resplandor(root, oro, 3.4f, 0.45f);
                new Capa(root, "Rayos", M("Luz"), 20).Tiempo(0.3f, false, 0.02f).Rafaga(6).Vida(0.3f, 0.45f).Tam2(0.3f, 1.5f, 0.2f).Rapidez(1.5f, 4f).Celdas(Celda.Rayo)
                    .Borde(0.5f).Giro(-8f, 8f).Freno(2f).Erosion(0.25f).En(0f, -0.3f);
                Estrella(root, "Estrella", M("Luz"), 2.6f, 0.34f);
                Estrella(root, "Estrella_Blanca", M("Chispas"), 1.8f, 0.2f, 0f, 31);
                Fogonazo(root, 1.4f);
                Destellos(root, M("Luz"), 9, 0.4f, 0.8f, 0.75f, 0.3f, 0.5f);
                new Capa(root, "Plumas", M("Luz"), 36).Tiempo(0.3f, false, 0.05f).Rafaga(7).Vida(0.9f, 1.4f).Tam2(0.22f, 0.42f, 0.2f).Rapidez(1.5f, 3.2f).Celdas(Celda.Pluma, 2)
                    .Abanico(360f, 90f, 0.2f).Giro(0f, 360f).Rota(-90f, 90f).Freno(3.5f).Gravedad(0.9f).Ruido(0.4f, 0.8f, 0.4f).Erosion(0.6f);
                Pavesas(root, crema, oro, 14, 0.8f, 1.4f);
            }, OrientacionVfx.Pantalla, true);

            Prefab("Vfx_Impacto_Sangre", root =>
            {
                // El veredicto del Juez: una espada carmesí cae y se clava; del golpe saltan zarpazo, fuego y chispas.
                Resplandor(root, rojo, 3.6f, 0.45f, 0.1f);
                new Capa(root, "Espada", M("Sangre"), 26).Tiempo(0.3f).Rafaga(1).Vida(0.55f, 0.55f).Tam2(1.15f, 2.5f).Celdas(Celda.Espada)
                    .Caida(24f, 0.15f).Erosion(0.6f).En(0f, 2.0f);
                Humo(root, M("HumoOscuro"), 4, 0.6f, 1.0f, 1.4f, 0.7f, 1.1f, 0.3f, 0.12f);
                new Capa(root, "Garra", M("Trazo_Sangre"), 24).Tiempo(0.3f, false, 0.1f).Rafaga(1).Vida(0.3f, 0.3f).Tam2(2.7f, 2.7f).Celdas(Celda.Garra).Giro(-25f, -5f).Erosion(0.45f).Crece(0f, 0.9f, 1f, 1.1f);
                Estrella(root, "Estrella", M("Sangre"), 2.6f, 0.32f, 0.1f);
                LlamaGrande(root, "Llama", M("Llama_Sangre"), 1.7f, 2.4f, 0.6f, 0.12f, 21);
                Fogonazo(root, 1.5f, 0.1f);
                Chispas(root, rojoClaro, crema, 14, 5f, 10f, 0.2f, 0.2f, 0.4f, 6f, 360f, 90f, 0.11f);
            }, OrientacionVfx.Pantalla, true);

            // ---- Quien recibe
            Action<Transform, Material, Color, Color, float> sangre = (root, material, a, b, scale) =>
            {
                // La sangre sale en la dirección del golpe: un rociado plano, gotas con peso y manchas que se quedan.
                new Capa(root, "Rociado", material, 22).Tiempo(0.3f).Rafaga(2).Vida(0.36f, 0.48f).Tam2(1.9f * scale, 1.5f * scale, 0.12f).Celdas(Celda.Rociado, 2).Giro(-14f, 14f)
                    .Erosion(0.35f).Crece(0f, 0.45f, 0.18f, 1f, 1f, 1.08f).En(0.75f * scale, 0f);
                new Capa(root, "Gotas", M("Chispas"), 36).Tiempo(0.3f).Rafaga(16).Vida(0.4f, 0.75f).Tam(0.12f * scale, 0.24f * scale).Rapidez(3f, 7.5f).Celdas(Celda.Gota)
                    .Abanico(70f, 0f, 0.15f).Estirado(2.4f).Tinte(a, b).Gravedad(13f).Freno(0.6f).Erosion(0.7f);
                new Capa(root, "Manchas", material, 12).Tiempo(0.4f, false, 0.06f).Rafaga(1, 0f, 3, 0.05f).Vida(1.5f, 2.1f).Tam(0.45f * scale, 0.9f * scale).Celdas(Celda.Mancha, 3)
                    .Abanico(60f, 0f, 0.9f * scale).Giro(0f, 360f).Erosion(0.7f).Crece(0f, 0.3f, 0.06f, 1.05f, 0.14f, 1f, 1f, 1f);
            };
            Prefab("Vfx_Sangre_Heroe", root => sangre(root, M("Sangre"), rojo, granate, 1f), OrientacionVfx.Pantalla, true);
            Prefab("Vfx_Icor_Juez", root =>
            {
                sangre(root, M("Icor"), Hex("8E0E3A"), Hex("3E0518"), 1.25f);
                Humo(root, M("HumoOscuro"), 3, 0.6f, 0.9f, 1.2f, 0.7f, 1.0f, 0.3f, 0.05f, 9);
            }, OrientacionVfx.Pantalla, true);

            Prefab("Vfx_Bloqueo", root =>
            {
                // El escudo para el golpe: el blasón salta, tintinea y se astilla en rombos.
                Resplandor(root, hielo, 2.6f, 0.3f);
                new Capa(root, "Blason", M("Hielo"), 24).Tiempo(0.3f).Rafaga(1).Vida(0.55f, 0.55f).Tam(1.5f, 1.5f).Celdas(Celda.Escudo).Erosion(0.5f).Crece(0f, 1.35f, 0.14f, 0.95f, 0.3f, 1f, 1f, 1f);
                Estrella(root, "Estrella", M("Chispas"), 1.5f, 0.16f, 0f, 31);
                Trozos(root, M("Hielo"), Celda.Rombo, 1, 7, 0.14f, 0.26f, 2.5f, 5f, 7f, 0.45f, 0.7f);
                Chispas(root, Color.white, hielo, 12, 5f, 9f, 0.18f, 0.18f, 0.32f, 3f);
            });

            Prefab("Vfx_Curacion", root =>
            {
                // Curación: hojas de luz que suben, cruces que brotan y destellos; todo asciende.
                Resplandor(root, verde, 3.0f, 0.7f);
                new Capa(root, "Hojas", M("Verde"), 20).Tiempo(0.5f).Rafaga(3, 0f, 3, 0.1f).Vida(0.7f, 1.0f).Tam2(0.34f, 0.8f, 0.2f).Rapidez(1.2f, 2.4f).Celdas(Celda.Hoja)
                    .Borde(0.45f).Giro(-10f, 10f).Freno(1.2f).Erosion(0.3f, 0.12f).En(0f, -0.45f);
                new Capa(root, "Cruces", M("Verde"), 26).Tiempo(0.5f, false, 0.08f).Rafaga(2, 0f, 2, 0.14f).Vida(0.8f, 1.1f).Tam(0.24f, 0.4f).Rapidez(0.8f, 1.6f).Celdas(Celda.Cruz)
                    .Borde(0.4f).Freno(1.5f).Erosion(0.5f).Crece(0f, 0.2f, 0.15f, 1.2f, 0.3f, 1f, 1f, 1f).En(0f, -0.2f);
                Destellos(root, M("Verde"), 9, 0.3f, 0.6f, 0.7f, 0.3f, 0.5f);
                Pavesas(root, Hex("E8FFD8"), verde, 14, 0.9f, 1.5f, 0.5f, 1.2f);
            });

            Prefab("Vfx_Escudo", root =>
            {
                // Ganar escudo: cuatro cantoneras se cierran sobre la carta y el blasón queda un instante.
                Resplandor(root, hielo, 2.8f, 0.6f);
                float[] angles = { 0f, -90f, 180f, 90f };
                Vector2[] corners = { new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) };
                for (int i = 0; i < 4; i++)
                    new Capa(root, "Cantonera_" + i, M("Hielo"), 22).Tiempo(0.3f).Rafaga(1).Vida(0.6f, 0.6f).Tam(0.7f, 0.7f).Celdas(Celda.Esquina).Giro(angles[i], angles[i])
                        .Velocidad(new Vector3(-corners[i].x * 3.6f, -corners[i].y * 3.6f, 0f), new Vector3(-corners[i].x * 3.6f, -corners[i].y * 3.6f, 0f)).Freno(9f).Erosion(0.55f).En(corners[i].x * 0.85f, corners[i].y * 0.95f);
                new Capa(root, "Blason", M("Hielo"), 26).Tiempo(0.3f, false, 0.12f).Rafaga(1).Vida(0.7f, 0.7f).Tam(1.25f, 1.25f).Celdas(Celda.Escudo).Erosion(0.55f, 0.12f).Crece(0f, 0.7f, 0.18f, 1.12f, 0.32f, 1f, 1f, 1f);
                Trozos(root, M("Hielo"), Celda.Rombo, 1, 6, 0.12f, 0.2f, 1.5f, 3f, 2f, 0.5f, 0.8f).Tiempo(0.3f, false, 0.14f);
            });

            Prefab("Vfx_Muerte", root =>
            {
                // Muerte: dos brochazos de tinta tachan la carta, la sangre queda debajo y la ceniza sube.
                Resplandor(root, rojo, 3.2f, 0.5f);
                new Capa(root, "Charco", M("Sangre"), 8).Tiempo(0.3f, false, 0.1f).Rafaga(1).Vida(2.2f, 2.2f).Tam(1.9f, 1.9f).Celdas(Celda.Mancha, 3).Giro(0f, 360f).Erosion(0.75f).Crece(0f, 0.3f, 0.12f, 1f, 1f, 1.06f);
                Humo(root, M("HumoOscuro"), 6, 0.6f, 1.1f, 1.0f, 1.0f, 1.6f, 0.4f, 0.1f);
                new Capa(root, "Tacha_A", M("Trazo_Tinta"), 26).Tiempo(0.3f).Rafaga(1).Vida(1.2f, 1.2f).Tam2(2.5f, 1.3f).Celdas(Celda.Brochazo, 3).Giro(-38f, -32f).Erosion(0.75f);
                new Capa(root, "Tacha_B", M("Trazo_Tinta"), 27).Tiempo(0.3f, false, 0.14f).Rafaga(1).Vida(1.1f, 1.1f).Tam2(2.5f, 1.3f).Celdas(Celda.Brochazo, 3).Giro(212f, 218f).Erosion(0.75f);
                new Capa(root, "Ceniza", M("Chispas"), 40).Tiempo(0.6f, false, 0.15f).Rafaga(8, 0f, 3, 0.12f).Vida(1.1f, 1.9f).Tam(0.12f, 0.24f).Rapidez(0.3f, 1.2f).Celdas(Celda.Ceniza)
                    .Abanico(360f, 90f, 0.5f).Giro(0f, 360f).Rota(-120f, 120f).Tinte(Hex("2A1A22"), Hex("6A3A4A")).Velocidad(new Vector3(0f, 0.6f, 0f), new Vector3(0f, 1.3f, 0f)).Ruido(0.7f, 0.8f, 0.5f).Freno(1.5f).Erosion(0.5f);
            });

            // ---- Señales
            Action<Transform, Material, Color, Color, float, float> turno = (root, material, tint, pale, halfX, halfY) =>
            {
                // De quién es el turno: un marco de luz tumbado en la mesa alrededor de la carta. Cuatro cantoneras
                // que laten hacia fuera y vuelven, un resplandor que respira debajo y destellos que recorren el borde.
                const float beat = 1.6f;
                float[] angles = { 0f, -90f, 180f, 90f };
                Vector2[] corners = { new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) };
                float size = Mathf.Lerp(0.44f, 0.7f, Mathf.InverseLerp(0.33f, 0.9f, halfX));
                new Capa(root, "Resplandor", M("Resplandor"), 0).Tiempo(beat, true).Rafaga(1).Vida(beat, beat).Tam(halfY * 4.4f, halfY * 4.4f).Tinte(new Color(tint.r, tint.g, tint.b, 0.55f)).Fundido(0.5f);
                for (int i = 0; i < 4; i++)
                    new Capa(root, "Cantonera_" + i, material, 20).Tiempo(beat, true).Rafaga(1).Vida(beat, beat).Tam(size, size).Celdas(Celda.Esquina).Giro(angles[i], angles[i])
                        .Latido(corners[i].x, corners[i].y, 0.05f).Erosion(0.999f, 0f, 1f).En(corners[i].x * (halfX + 0.03f), corners[i].y * (halfY + 0.03f));
                new Capa(root, "Destellos", material, 24).Tiempo(1f, true).Flujo(3.2f).Vida(0.45f, 0.7f).Tam(0.16f, 0.3f).Celdas(Celda.Destello)
                    .Marco(halfX * 2f + 0.06f, halfY * 2f + 0.06f).Erosion(0.3f).Crece(0f, 0.3f, 0.25f, 1.15f, 1f, 0.4f).Precalentar();
                new Capa(root, "Motas", M("Chispas"), 26).Tiempo(1f, true).Flujo(4f).Vida(0.7f, 1.1f).Tam(0.05f, 0.1f).Celdas(Celda.Punto)
                    .Marco(halfX * 2f, halfY * 2f).Tinte(tint, pale).Velocidad(new Vector3(0f, 0f, -0.5f), new Vector3(0f, 0f, -0.25f)).Erosion(0.5f).Precalentar();
            };
            Prefab("Vfx_Aura_Heroe", root => turno(root, M("Luz"), oro, crema, 0.33f, 0.37f), OrientacionVfx.Mesa, false, -1f, 0f);
            Prefab("Vfx_Aura_Juez", root => turno(root, M("Sangre"), rojo, rojoClaro, 0.8f, 1.1f), OrientacionVfx.Mesa, false, -1f, 0f);

            Prefab("Vfx_Marca_Objetivo", root =>
            {
                // Objetivo marcado: cuatro cantoneras carmesí que se cierran y laten una vez por segundo.
                float[] angles = { 0f, -90f, 180f, 90f };
                Vector2[] corners = { new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) };
                for (int i = 0; i < 4; i++)
                    new Capa(root, "Cantonera_" + i, M("Sangre"), 20).Tiempo(0.8f, true).Rafaga(1).Vida(0.8f, 0.8f).Tam(0.52f, 0.52f).Celdas(Celda.Esquina).Giro(angles[i], angles[i])
                        .Velocidad(new Vector3(-corners[i].x * 1.6f, -corners[i].y * 1.6f, 0f), new Vector3(-corners[i].x * 1.6f, -corners[i].y * 1.6f, 0f)).Freno(8f).Erosion(0.7f, 0f, 0.55f).En(corners[i].x * 0.62f, corners[i].y * 0.72f);
                new Capa(root, "Resplandor", M("Resplandor"), 0).Tiempo(0.8f, true).Rafaga(1).Vida(0.8f, 0.8f).Tam(2.2f, 2.2f).Tinte(new Color(1f, 0.15f, 0.2f, 0.5f)).Fundido(0.15f);
                new Capa(root, "Flechas", M("Sangre"), 21).Tiempo(0.8f, true).Rafaga(1).Vida(0.5f, 0.5f).Tam(0.3f, 0.3f).Celdas(Celda.Flecha).Giro(-90f, -90f)
                    .Velocidad(new Vector3(0f, -1.2f, 0f), new Vector3(0f, -1.2f, 0f)).Erosion(0.5f, 0.15f).En(0f, 1.15f);
            }, OrientacionVfx.Pantalla, false, -1f, 0.1f);

            Prefab("Vfx_Arranque", root =>
            {
                // La tirada confirmada prende al héroe: rayos que suben, chispas y polvo que se abre a los lados.
                Resplandor(root, oro, 2.6f, 0.5f);
                new Capa(root, "Rayos", M("Luz"), 20).Tiempo(0.4f).Rafaga(3, 0f, 2, 0.08f).Vida(0.3f, 0.45f).Tam2(0.26f, 1.3f, 0.2f).Rapidez(2f, 4.5f).Celdas(Celda.Rayo)
                    .Borde(0.4f).Giro(-6f, 6f).Freno(2.5f).Erosion(0.25f).En(0f, -0.4f);
                Humo(root, M("Humo"), 4, 0.35f, 0.6f, 2.2f, 0.4f, 0.65f, 0.25f, 0f, 10, 40f, 0f).En(0.1f, -0.45f);
                new Capa(root, "Humo_Izq", M("Humo"), 10).Tiempo(0.3f).Rafaga(4).Vida(0.4f, 0.65f).Tam(0.35f, 0.6f).Rapidez(1.1f, 2.2f).Celdas(Celda.Nube, 4)
                    .Abanico(40f, 180f, 0.25f).Giro(0f, 360f).Freno(2.5f).Erosion(0.3f).Crece(0f, 0.55f, 1f, 1.2f).En(-0.1f, -0.45f);
                Chispas(root, crema, oro, 10, 3f, 7f, 0.16f, 0.2f, 0.36f, 1f, 80f, 90f);
            });

            // ---- El golpe cargado del Juez
            Prefab("Vfx_Candado", root =>
            {
                // El candado que cierra la cadena: salta al cerrarse y late mientras el héroe sigue encadenado.
                new Capa(root, "Candado", M("Hierro"), 28).Tiempo(1.2f, true).Rafaga(1).Vida(1.2f, 1.2f).Tam(0.62f, 0.62f).Celdas(Celda.Candado).Tinte(new Color(1f, 0.72f, 0.72f))
                    .Erosion(0.9f, 0f, 0.7f).Crece(0f, 1.3f, 0.1f, 0.95f, 0.2f, 1f, 1f, 1f);
                new Capa(root, "Eslabones", M("Hierro"), 26).Tiempo(1.2f, true).Rafaga(2).Vida(1.2f, 1.2f).Tam2(0.5f, 0.32f).Celdas(Celda.Eslabon).Tinte(new Color(1f, 0.72f, 0.72f))
                    .Abanico(360f, 0f, 0.42f, 0f).Erosion(0.9f, 0f, 0.7f);
                Chispas(root, crema, rojoClaro, 8, 3f, 6f, 0.16f, 0.2f, 0.3f, 4f).Tiempo(1.2f, true);
            }, OrientacionVfx.Pantalla, false, -1f, 0.2f);

            Prefab("Vfx_Carga_Juez", root =>
            {
                // El Juez carga: fuego carmesí que crece, motas y líneas que se le clavan desde fuera.
                new Capa(root, "Resplandor", M("Resplandor"), 0).Tiempo(1f, true).Flujo(3f).Vida(0.7f, 0.7f).Tam(4.2f, 5.2f).Tinte(new Color(1f, 0.12f, 0.18f, 0.6f)).Fundido(0.4f);
                LlamaPerpetua(root, "Llama_Fondo", M("Llama_Sangre"), 3.4f, 3.0f, 17).Tinte(new Color(0.7f, 0.45f, 0.5f, 1f)).En(0.2f, -0.4f);
                LlamaPerpetua(root, "Llama", M("Llama_Sangre"), 2.6f, 3.8f, 18).En(0f, -0.45f);
                new Capa(root, "Motas", M("Chispas"), 30).Tiempo(1f, true).Flujo(22f).Vida(0.45f, 0.7f).Tam(0.07f, 0.14f).Celdas(Celda.Brasa)
                    .Abanico(360f, 0f, 2.6f, 0.1f).Giro(0f, 360f).Tinte(rojoClaro, crema).Radial(-5.5f, -3.5f).Erosion(0.6f, 0.2f);
                new Capa(root, "Lineas", M("Chispas"), 28).Tiempo(1f, true).Flujo(9f).Vida(0.3f, 0.4f).Tam(0.5f, 0.9f).Celdas(Celda.Linea)
                    .Abanico(360f, 0f, 2.9f, 0.05f).Estirado(3f).Tinte(rojoClaro, Color.white).Radial(-9f, -7f).Erosion(0.5f, 0.2f);
            }, OrientacionVfx.Pantalla, false, -1f, 0.1f);

            Prefab("Vfx_Estallido_Carga", root =>
            {
                Resplandor(root, rojo, 6f, 0.55f);
                Humo(root, M("HumoOscuro"), 8, 0.9f, 1.6f, 2.4f, 0.9f, 1.5f, 0.5f);
                Estrella(root, "Estrella", M("Sangre"), 4.4f, 0.4f);
                LlamaGrande(root, "Llama_Fondo", M("Llama_Sangre"), 4.4f, 3.6f, 0.75f, 0.04f, 19, 0.35f).Tinte(new Color(0.7f, 0.45f, 0.5f, 1f)).En(0.2f, -0.3f);
                LlamaGrande(root, "Llama", M("Llama_Sangre"), 3.2f, 4.6f, 0.95f, 0.02f, 21).En(0f, -0.35f);
                Estrella(root, "Estrella_Blanca", M("Chispas"), 3f, 0.22f, 0f, 31);
                Fogonazo(root, 2.4f);
                Chispas(root, rojoClaro, crema, 26, 6f, 14f, 0.24f, 0.25f, 0.5f, 5f);
                Pavesas(root, rojoClaro, crema, 22, 0.9f, 1.7f, 0.9f);
            });

            // ---- Tablero y objetos (teñibles: el juego les da el color de la casilla o del objeto)
            Prefab("Vfx_Casilla_Nace", root =>
            {
                // Una casilla despierta: su runa se eleva, una columna de rayos y esquirlas de luz.
                new Capa(root, "Resplandor", M("Resplandor"), 0).Tiempo(0.3f).Rafaga(1).Vida(0.9f, 0.9f).Tam(2.6f, 2.6f).Fundido(0.15f);
                new Capa(root, "Rayos", M("Tenible"), 18).Tiempo(0.5f).Rafaga(3, 0f, 3, 0.08f).Vida(0.4f, 0.6f).Tam2(0.22f, 1.2f, 0.25f).Rapidez(1.5f, 3.5f).Celdas(Celda.Rayo)
                    .Borde(0.34f).Giro(-5f, 5f).Freno(2f).Erosion(0.25f).En(0f, -0.3f);
                new Capa(root, "Runa", M("Tenible"), 26).Tiempo(0.3f, false, 0.05f).Rafaga(1).Vida(1.15f, 1.15f).Tam(0.8f, 0.8f).Celdas(Celda.Runa, 3)
                    .Velocidad(new Vector3(0f, 0.7f, 0f), new Vector3(0f, 0.7f, 0f)).Erosion(0.55f, 0.12f).Crece(0f, 0.6f, 0.15f, 1.15f, 0.3f, 1f, 1f, 1f);
                Trozos(root, M("Tenible"), Celda.Rombo, 1, 8, 0.1f, 0.2f, 1.5f, 3.5f, 3f, 0.5f, 0.9f, 120f, 90f);
            });
            Prefab("Vfx_Casilla_Activa", root =>
            {
                new Capa(root, "Resplandor", M("Resplandor"), 0).Tiempo(0.3f).Rafaga(1).Vida(0.5f, 0.5f).Tam(2.8f, 2.8f).Fundido(0.1f);
                Estrella(root, "Estrella", M("Tenible"), 2.2f, 0.3f);
                Estrella(root, "Estrella_Blanca", M("Chispas"), 1.5f, 0.18f, 0f, 31);
                new Capa(root, "Runa", M("Tenible"), 26).Tiempo(0.3f).Rafaga(1).Vida(0.7f, 0.7f).Tam(0.7f, 0.7f).Celdas(Celda.Runa, 3)
                    .Velocidad(new Vector3(0f, 1.1f, 0f), new Vector3(0f, 1.1f, 0f)).Freno(2f).Erosion(0.45f).Crece(0f, 1.3f, 0.15f, 1f, 1f, 1f).En(0f, 0.3f);
                Trozos(root, M("Tenible"), Celda.Rombo, 1, 10, 0.1f, 0.2f, 2.5f, 5f, 5f, 0.4f, 0.8f);
            });
            Prefab("Vfx_Objeto", root =>
            {
                new Capa(root, "Resplandor", M("Resplandor"), 0).Tiempo(0.3f).Rafaga(1).Vida(0.6f, 0.6f).Tam(2.6f, 2.6f).Fundido(0.12f);
                Destellos(root, M("Tenible"), 9, 0.35f, 0.75f, 0.6f, 0.3f, 0.5f, 0f);
                Trozos(root, M("Tenible"), Celda.Rombo, 1, 8, 0.1f, 0.18f, 1.5f, 3.5f, 2f, 0.5f, 0.9f);
                new Capa(root, "Plumas", M("Tenible"), 30).Tiempo(0.3f, false, 0.05f).Rafaga(5).Vida(0.7f, 1.1f).Tam2(0.18f, 0.36f, 0.2f).Rapidez(1f, 2.4f).Celdas(Celda.Pluma, 2)
                    .Abanico(360f, 90f, 0.2f).Giro(0f, 360f).Rota(-120f, 120f).Freno(3f).Erosion(0.55f);
            });
            Prefab("Vfx_Paso", root =>
            {
                // Un paso: polvo bajo que se abre a los lados y dos líneas de velocidad.
                new Capa(root, "Polvo", M("Humo"), 10).Tiempo(0.3f).Rafaga(5).Vida(0.35f, 0.6f).Tam(0.28f, 0.5f).Rapidez(0.8f, 2f).Celdas(Celda.Nube, 4)
                    .Abanico(160f, 90f, 0.3f).Giro(0f, 360f).Freno(3f).Erosion(0.3f).Crece(0f, 0.5f, 1f, 1.2f).En(0f, -0.3f);
                new Capa(root, "Lineas", M("Chispas"), 20).Tiempo(0.3f).Rafaga(3).Vida(0.18f, 0.26f).Tam(0.5f, 0.8f).Rapidez(4f, 7f).Celdas(Celda.Linea)
                    .Abanico(30f, 180f, 0.3f).Estirado(3f).Tinte(new Color(1f, 1f, 1f, 1f), Hex("D8D2C8")).Erosion(0.3f);
            }, OrientacionVfx.Pantalla, true);

            Prefab("Vfx_Onda_Polvo", root =>
            {
                // Golpe fuerte contra la mesa: polvo que corre a ras de suelo en todas direcciones (sin anillos dibujados).
                new Capa(root, "Polvo", M("Humo"), 6).Tiempo(0.3f).Rafaga(16).Vida(0.5f, 0.9f).Tam(0.4f, 0.75f).Rapidez(2.4f, 4.2f).Celdas(Celda.Nube, 4)
                    .Abanico(360f, 0f, 0.5f, 0.2f).Giro(0f, 360f).Freno(3.2f).Erosion(0.3f).Crece(0f, 0.5f, 0.3f, 1f, 1f, 1.25f).DeCara();
                new Capa(root, "Cascotes", M("Piedra"), 30).Tiempo(0.3f).Rafaga(9).Vida(0.5f, 0.8f).Tam(0.12f, 0.26f).Rapidez(1.5f, 3.4f).Celdas(Celda.Cascote, 2)
                    .Abanico(360f, 0f, 0.4f).Giro(0f, 360f).Rota(-400f, 400f).Velocidad(new Vector3(0f, 0f, -3.2f), new Vector3(0f, 0f, -1.6f)).Freno(1.2f).Erosion(0.75f).DeCara();
            }, OrientacionVfx.Mesa, false, 0f, 0f);

            Prefab("Vfx_Grieta", root =>
            {
                // La mesa se raja bajo el golpe: la grieta se abre desde el centro y queda un momento, tumbada en la losa.
                new Capa(root, "Grieta", M("Trazo_Grieta"), -20).Tiempo(0.3f).Rafaga(1).Vida(1.9f, 1.9f).Tam(2.7f, 2.7f).Celdas(Celda.Grieta, 2).Giro(0f, 360f).Erosion(0.72f);
            }, OrientacionVfx.Mesa, false, 0f, 0f);

            // ---- Proyectiles
            Proyectil("Vfx_Proyectil_Fuego", M("Arcano"), M("Estela_Arcano"), violeta, lila, 1.25f, (head, root) =>
            {
                new Capa(root, "Rastro", M("Arcano"), 14).Tiempo(1f, true).PorDistancia(4.5f).Vida(0.32f, 0.5f).Tam(0.36f, 0.62f).Celdas(Celda.Voluta, 2).Giro(0f, 360f).Rota(-160f, 160f).Erosion(0.15f).Mundo();
                new Capa(root, "Humo", M("HumoOscuro"), 8).Tiempo(1f, true).PorDistancia(1.6f).Vida(0.5f, 0.75f).Tam(0.4f, 0.7f).Celdas(Celda.Nube, 4).Giro(0f, 360f).Erosion(0.25f).Crece(0f, 0.6f, 1f, 1.2f).Mundo();
            });
            Proyectil("Vfx_Proyectil_Hierro", M("Hierro"), M("Estela_Hierro"), acero, Color.white, 1.1f, (head, root) =>
            {
                new Capa(head, "Estocada", M("Hierro"), 22).Tiempo(0.1f, true).Flujo(12f).Vida(0.09f, 0.09f).Tam2(1.9f, 1.0f).Celdas(Celda.Estocada).En(0.2f, 0f);
                new Capa(root, "Polvo", M("Humo"), 8).Tiempo(1f, true).PorDistancia(1.8f).Vida(0.3f, 0.5f).Tam(0.26f, 0.44f).Celdas(Celda.Nube, 4).Giro(0f, 360f).Erosion(0.25f).Mundo();
            }, false);
            Proyectil("Vfx_Proyectil_Luz", M("Luz"), M("Estela_Luz"), oro, crema, 1.05f, (head, root) =>
            {
                new Capa(head, "Destello", M("Luz"), 24).Tiempo(0.1f, true).Flujo(12f).Vida(0.09f, 0.09f).Tam(1.25f, 1.45f).Celdas(Celda.Destello).Giro(0f, 90f);
                new Capa(root, "Destellos", M("Luz"), 16).Tiempo(1f, true).PorDistancia(3.2f).Vida(0.3f, 0.5f).Tam(0.25f, 0.5f).Celdas(Celda.Destello).Erosion(0.3f).Crece(0f, 0.4f, 0.25f, 1.1f, 1f, 0.5f).Mundo();
            });
            Proyectil("Vfx_Proyectil_Sangre", M("Sangre"), M("Estela_Sangre"), rojo, rojoClaro, 1.45f, (head, root) =>
            {
                new Capa(root, "Gotas", M("Chispas"), 14).Tiempo(1f, true).PorDistancia(4f).Vida(0.35f, 0.6f).Tam(0.1f, 0.2f).Celdas(Celda.Punto).Tinte(rojo, granate).Gravedad(6f).Erosion(0.6f).Mundo();
                new Capa(root, "Humo", M("HumoOscuro"), 8).Tiempo(1f, true).PorDistancia(1.8f).Vida(0.5f, 0.8f).Tam(0.45f, 0.8f).Celdas(Celda.Nube, 4).Giro(0f, 360f).Erosion(0.25f).Crece(0f, 0.6f, 1f, 1.2f).Mundo();
            });

            // ---- Líneas (LineRenderer): la línea de apuntado y la cadena del Juez
            Linea("Vfx_Linea_Apuntado", M("Linea_Apuntado"), 0.16f, 0.22f, 0.25f);
            Linea("Vfx_Cadena", M("Cadena"), 0.26f, 0.5f, 0.55f);
        }

        /// <summary>
        /// Proyectil: raíz con VfxProyectil; un hijo "Cabeza" (cometa a 12 dibujos por segundo y resplandor) que gira
        /// hacia donde vuela, capas de rastro que se quedan en el mundo y pavesas.
        /// </summary>
        private static void Proyectil(string name, Material palette, Material ribbon, Color glow, Color ember, float headSize, Action<Transform, Transform> extra, bool comet = true)
        {
            string path = $"{PrefabFolder}/{name}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null && !_force) return;
            var root = new GameObject(name);
            try
            {
                var projectile = root.AddComponent<VfxProyectil>();
                var head = new GameObject("Cabeza");
                head.transform.SetParent(root.transform, false);
                projectile.cabeza = head.transform;
                new Capa(head.transform, "Resplandor", M("Resplandor"), 0).Tiempo(0.2f, true).Flujo(10f).Vida(0.2f, 0.2f).Tam(headSize * 2.2f, headSize * 2.2f).Tinte(new Color(glow.r, glow.g, glow.b, 0.7f)).Fundido(0.3f);
                if (comet)
                    new Capa(head.transform, "Cometa", palette, 22).Tiempo(0.1f, true).Flujo(12f).Vida(0.09f, 0.09f).Tam2(headSize * 2.1f, headSize * 1.5f).Celdas(Celda.Cometa, 2).Precalentar();
                extra(head.transform, root.transform);
                new Capa(root.transform, "Pavesas", M("Chispas"), 18).Tiempo(1f, true).PorDistancia(6f).Vida(0.45f, 0.8f).Tam(0.06f, 0.13f).Rapidez(0.2f, 1f).Celdas(Celda.Brasa)
                    .Abanico(360f, 90f, 0.15f).Giro(0f, 360f).Tinte(ember, glow).Ruido(0.5f, 1f, 0.5f).Erosion(0.5f).Mundo();

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void Linea(string name, Material material, float width, float sag, float drawTime)
        {
            string path = $"{PrefabFolder}/{name}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null && !_force) return;
            var root = new GameObject(name);
            try
            {
                var line = root.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.textureMode = LineTextureMode.Tile;
                line.alignment = LineAlignment.View;
                line.widthMultiplier = width;
                line.numCapVertices = 0;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.sortingOrder = 108;
                line.positionCount = 2;
                line.SetPosition(0, Vector3.zero);
                line.SetPosition(1, Vector3.right * 3f);
                var vfx = root.AddComponent<VfxLinea>();
                vfx.combadura = sag;
                vfx.tiempoDeTendido = drawTime;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ----------------------------------------------------------------- catálogo
        private static void AsignarCatalogo()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<VfxCatalogo>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<VfxCatalogo>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            // Sólo se rellena lo que esté vacío (o todo, si se regenera): lo que hayas cambiado a mano se respeta. Un efecto
            // con volumen (Prefabs/Vfx/Volumen, de VfxVolumenBuilder) no se sustituye nunca por uno plano, ni al regenerar.
            T Pick<T>(T current, string prefab) where T : Component
                => current != null && (!_force || AssetDatabase.GetAssetPath(current).StartsWith(VfxVolumenBuilder.CarpetaPrefabs, StringComparison.OrdinalIgnoreCase))
                    ? current
                    : Cargar<T>(prefab);
            void Attack(VfxCatalogo.Ataque attack, string flavour, string windUp)
            {
                attack.anticipacion = Pick(attack.anticipacion, windUp);
                attack.proyectil = Pick(attack.proyectil, "Vfx_Proyectil_" + flavour);
                attack.impacto = Pick(attack.impacto, "Vfx_Impacto_" + flavour);
            }
            if (_force)
            {
                catalog.escalaGolpes = 0.72f;
                catalog.escalaProyectiles = 0.7f;
                catalog.umbralGolpeFuerte = 0.55f;
            }
            Attack(catalog.fuego, "Fuego", "Vfx_Arranque");
            Attack(catalog.hierro, "Hierro", "Vfx_Arranque");
            Attack(catalog.luz, "Luz", "Vfx_Arranque");
            Attack(catalog.sangre, "Sangre", "Vfx_Arranque");
            catalog.sangreHeroe = Pick(catalog.sangreHeroe, "Vfx_Sangre_Heroe");
            catalog.icorJuez = Pick(catalog.icorJuez, "Vfx_Icor_Juez");
            catalog.bloqueo = Pick(catalog.bloqueo, "Vfx_Bloqueo");
            catalog.curacion = Pick(catalog.curacion, "Vfx_Curacion");
            catalog.escudo = Pick(catalog.escudo, "Vfx_Escudo");
            catalog.muerte = Pick(catalog.muerte, "Vfx_Muerte");
            catalog.auraHeroe = Pick(catalog.auraHeroe, "Vfx_Aura_Heroe");
            catalog.auraJuez = Pick(catalog.auraJuez, "Vfx_Aura_Juez");
            catalog.marcaObjetivo = Pick(catalog.marcaObjetivo, "Vfx_Marca_Objetivo");
            catalog.lineaApuntado = Pick(catalog.lineaApuntado, "Vfx_Linea_Apuntado");
            catalog.arranque = Pick(catalog.arranque, "Vfx_Arranque");
            catalog.cadena = Pick(catalog.cadena, "Vfx_Cadena");
            catalog.candado = Pick(catalog.candado, "Vfx_Candado");
            catalog.carga = Pick(catalog.carga, "Vfx_Carga_Juez");
            catalog.estallidoCarga = Pick(catalog.estallidoCarga, "Vfx_Estallido_Carga");
            catalog.casillaNace = Pick(catalog.casillaNace, "Vfx_Casilla_Nace");
            catalog.casillaActiva = Pick(catalog.casillaActiva, "Vfx_Casilla_Activa");
            catalog.objeto = Pick(catalog.objeto, "Vfx_Objeto");
            catalog.paso = Pick(catalog.paso, "Vfx_Paso");
            catalog.ondaPolvo = Pick(catalog.ondaPolvo, "Vfx_Onda_Polvo");
            catalog.grieta = Pick(catalog.grieta, "Vfx_Grieta");
            EditorUtility.SetDirty(catalog);
        }

        /// <summary>Nombres de los prefabs de combate, para el banco de pruebas de BelmontBatch.</summary>
        public static readonly string[] EfectosDeCombate =
        {
            "Vfx_Impacto_Fuego", "Vfx_Impacto_Hierro", "Vfx_Impacto_Luz", "Vfx_Impacto_Sangre", "Vfx_Sangre_Heroe", "Vfx_Icor_Juez",
            "Vfx_Bloqueo", "Vfx_Curacion", "Vfx_Escudo", "Vfx_Muerte", "Vfx_Arranque", "Vfx_Estallido_Carga",
            "Vfx_Casilla_Nace", "Vfx_Casilla_Activa", "Vfx_Objeto", "Vfx_Paso", "Vfx_Onda_Polvo", "Vfx_Grieta",
            "Vfx_Aura_Heroe", "Vfx_Aura_Juez", "Vfx_Marca_Objetivo", "Vfx_Candado", "Vfx_Carga_Juez", "Vfx_Llama_Cian",
            "Vfx_Proyectil_Fuego", "Vfx_Proyectil_Hierro", "Vfx_Proyectil_Luz", "Vfx_Proyectil_Sangre", "Vfx_Niebla_Abismo", "Vfx_Ojos"
        };

        public const string CarpetaDePrefabs = PrefabFolder;
    }
}
