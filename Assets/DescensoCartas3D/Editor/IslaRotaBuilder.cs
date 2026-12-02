using System;
using System.Collections.Generic;
using DescensoCartas3D.Entorno;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Instala la isla rota (DAI-31) en Isla.prefab:
    /// <list type="bullet">
    /// <item>la malla IslaRota (losa, muro y paredes de las hendiduras, partidos por las líneas de las grietas; ver
    /// <see cref="IslaRotaGeometria"/>), rehecha en su sitio (conserva su GUID);</item>
    /// <item>las cintas de las grietas rehechas: la principal al fondo de su hendidura, con el trozo de cada vértice;</item>
    /// <item>el material M_Isla_Hendidura (si falta), con la piedra de M_Losa;</item>
    /// <item>el hijo "IslaRota" con su componente, en lugar de Losa y Cuerpo (quedan apagados, no se borran);</item>
    /// <item>en EscaladaJuez, la isla y los trozos que ceden en cada etapa (si la etapa aún no tiene ninguno);</item>
    /// <item>dos llamas del anillo de fuego corridas fuera de las hendiduras, y el bloque de Vol_Isla_Desprendimiento
    /// apagado (cae el bloque real del muro).</item>
    /// </list>
    /// Lo editable no se pisa: con "rehacer" solo se reescriben los datos que salen de la geometría (celdas, trozos,
    /// bloques, grietas y llamas del componente IslaRota).
    /// </summary>
    public static class IslaRotaBuilder
    {
        private const string RutaIsla = "Assets/DescensoCartas3D/Prefabs/Entorno/Isla.prefab";
        private const string CarpetaMalla = "Assets/DescensoCartas3D/Models/Generated/Entorno/IslaRota";
        private const string RutaMalla = CarpetaMalla + "/IslaRota.asset";
        private const string RutaShader = "Assets/DescensoCartas3D/Shaders/Entorno/Hendidura.shader";
        private const string RutaHendidura = "Assets/DescensoCartas3D/Materials/Entorno/M_Isla_Hendidura.mat";
        private const string RutaLosa = "Assets/DescensoCartas3D/Materials/Entorno/M_Losa.mat";
        private const string RutaMuro = "Assets/DescensoCartas3D/Materials/Entorno/M_Isla_Muro.mat";
        private const string RutaDesprendimiento = "Assets/DescensoCartas3D/Prefabs/Vfx/Volumen/Vol_Isla_Desprendimiento.prefab";
        private const string Nombre = "IslaRota";
        private const float RadioFuego = 5.35f;

        /// <summary>Las llamas del anillo de fuego que caerían sobre una hendidura, y a qué ángulo (grados) se corren.</summary>
        private static readonly (string llama, float desde, float hasta)[] LlamasCorridas = { ("Llama_2", 56.25f, 60f), ("Llama_5", 123.75f, 119f) };

        [MenuItem("Tools/Descenso al Infierno/Entorno/Isla rota: instalar lo que falte")]
        private static void InstalarDesdeMenu() => Instalar(false);

        [MenuItem("Tools/Descenso al Infierno/Entorno/Isla rota: rehacer la malla y sus datos")]
        private static void RehacerDesdeMenu() => Instalar(true);

        /// <summary>Para el modo batch: <c>-executeMethod DescensoCartas3D.EditorTools.IslaRotaBuilder.InstalarEnLote [-rehacer]</c>.</summary>
        public static void InstalarEnLote()
        {
            bool rehacer = Array.IndexOf(Environment.GetCommandLineArgs(), "-rehacer") >= 0;
            bool bien;
            try { bien = Instalar(rehacer); }
            catch (Exception e)
            {
                Debug.LogException(e);
                bien = false;
            }
            EditorApplication.Exit(bien ? 0 : 1);
        }

        /// <summary>Hace todo lo de la cabecera. Devuelve false si falta algo para hacerlo.</summary>
        public static bool Instalar(bool rehacer)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(RutaIsla) == null)
            {
                Debug.LogWarning("[IslaRotaBuilder] Falta " + RutaIsla + ": genera el entorno primero.");
                return false;
            }
            IslaRotaGeometria.Resultado geometria = IslaRotaGeometria.Construir();
            foreach (string aviso in geometria.Avisos) Debug.LogWarning("[IslaRotaBuilder] " + aviso);
            Mesh malla = GuardarMalla(geometria.Malla);
            VfxVolumenBuilder.RehacerMallasDeGrietas();
            Material hendidura = MaterialHendidura();
            bool instalada = InstalarEnIsla(geometria, malla, hendidura, rehacer);
            ApagarBloqueDelEfecto();
            AssetDatabase.SaveAssets();
            Debug.Log($"[IslaRotaBuilder] Isla rota: {malla.vertexCount} vértices, {malla.triangles.Length / 3} triángulos, losa {geometria.AreaLosa:F3} u²" +
                      $" ({geometria.Avisos.Count} avisos){(instalada ? ", instalada en Isla.prefab" : "")}.");
            return geometria.Avisos.Count == 0;
        }

        private static Mesh GuardarMalla(Mesh nueva)
        {
            if (!AssetDatabase.IsValidFolder(CarpetaMalla))
                AssetDatabase.CreateFolder("Assets/DescensoCartas3D/Models/Generated/Entorno", Nombre);
            nueva.name = Nombre;
            var existente = AssetDatabase.LoadAssetAtPath<Mesh>(RutaMalla);
            if (existente == null)
            {
                AssetDatabase.CreateAsset(nueva, RutaMalla);
                return nueva;
            }
            // Sobre el asset que ya existe: conserva su GUID y el prefab sigue apuntando a él.
            EditorUtility.CopySerialized(nueva, existente);
            existente.name = Nombre;
            EditorUtility.SetDirty(existente);
            Object.DestroyImmediate(nueva);
            return existente;
        }

        /// <summary>M_Isla_Hendidura: si ya existe no se toca; nueva, con la piedra y la niebla de M_Losa.</summary>
        private static Material MaterialHendidura()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(RutaHendidura);
            if (material != null) return material;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(RutaShader);
            if (shader == null) throw new InvalidOperationException("Falta " + RutaShader);
            material = new Material(shader) { name = "M_Isla_Hendidura" };
            var losa = AssetDatabase.LoadAssetAtPath<Material>(RutaLosa);
            if (losa != null)
            {
                foreach (string color in new[] { "_ColorLuz", "_ColorMedio", "_ColorSombra", "_TonoVariante" })
                    if (losa.HasProperty(color)) material.SetColor(color, losa.GetColor(color));
                foreach (string valor in new[] { "_CorteLuz", "_CorteSombra", "_VariacionPieza", "_Niebla" })
                    if (losa.HasProperty(valor)) material.SetFloat(valor, losa.GetFloat(valor));
            }
            AssetDatabase.CreateAsset(material, RutaHendidura);
            return material;
        }

        private static bool InstalarEnIsla(IslaRotaGeometria.Resultado geometria, Mesh malla, Material hendidura, bool rehacer)
        {
            GameObject raiz = PrefabUtility.LoadPrefabContents(RutaIsla);
            try
            {
                Transform losa = raiz.transform.Find("Losa"), cuerpo = raiz.transform.Find("Cuerpo");
                Transform existente = raiz.transform.Find(Nombre);
                bool nueva = existente == null;
                GameObject go = nueva ? new GameObject(Nombre) : existente.gameObject;
                if (nueva)
                {
                    go.transform.SetParent(raiz.transform, false);
                    // Junto a la losa en la jerarquía, y en su capa.
                    if (losa != null)
                    {
                        go.transform.SetSiblingIndex(losa.GetSiblingIndex());
                        go.layer = losa.gameObject.layer;
                    }
                }
                // En el centro de la isla, siempre: la semilla de tono de PiedraCel sale de su posición.
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;

                MeshFilter filtro = go.GetComponent<MeshFilter>();
                if (filtro == null) filtro = go.AddComponent<MeshFilter>();
                filtro.sharedMesh = malla;
                MeshRenderer renderer = go.GetComponent<MeshRenderer>();
                if (renderer == null)
                {
                    renderer = go.AddComponent<MeshRenderer>();
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    Material materialLosa = MaterialDe(losa), materialMuro = MaterialDe(cuerpo);
                    renderer.sharedMaterials = new[]
                    {
                        materialLosa != null ? materialLosa : AssetDatabase.LoadAssetAtPath<Material>(RutaLosa),
                        materialMuro != null ? materialMuro : AssetDatabase.LoadAssetAtPath<Material>(RutaMuro),
                        hendidura
                    };
                }

                IslaRota isla = go.GetComponent<IslaRota>();
                bool datos = isla == null || rehacer;
                if (isla == null) isla = go.AddComponent<IslaRota>();
                if (losa != null) losa.gameObject.SetActive(false);
                if (cuerpo != null) cuerpo.gameObject.SetActive(false);

                // Las llamas del anillo que quedarían sobre una hendidura se corren unos grados (solo si siguen en su sitio).
                Transform fuego = raiz.transform.Find("Derrumbe/Fuego");
                if (fuego != null)
                {
                    foreach ((string nombre, float desde, float hasta) in LlamasCorridas)
                    {
                        Transform llama = fuego.Find(nombre);
                        if (llama == null) continue;
                        Vector3 p = llama.localPosition;
                        float grados = Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg;
                        if (Mathf.Abs(Mathf.DeltaAngle(grados, desde)) > 0.5f) continue;
                        float a = hasta * Mathf.Deg2Rad;
                        llama.localPosition = new Vector3(Mathf.Cos(a) * RadioFuego, p.y, Mathf.Sin(a) * RadioFuego);
                    }
                }

                if (datos)
                {
                    var grietas = new Renderer[IslaRotaGeometria.NumGrietas];
                    for (int k = 0; k < grietas.Length; k++)
                    {
                        Transform grieta = raiz.transform.Find((k < 5 ? "Grietas/" : "Derrumbe/") + "Grieta_" + k);
                        grietas[k] = grieta != null ? grieta.GetComponent<Renderer>() : null;
                        if (grietas[k] == null) Debug.LogWarning("[IslaRotaBuilder] Falta la grieta " + k + " en Isla.prefab.");
                    }
                    isla.grietas = grietas;
                    isla.trozos = geometria.Trozos;
                    isla.bloques = geometria.Bloques;
                    isla.celdas = geometria.CeldasIsla;
                    var llamas = new List<Transform>();
                    var celdas = new List<int>();
                    if (fuego != null)
                    {
                        foreach (Transform llama in fuego)
                        {
                            if (!llama.name.StartsWith("Llama_", StringComparison.Ordinal)) continue;
                            llamas.Add(llama);
                            celdas.Add(Mathf.Max(0, geometria.Celdas.CeldaEn(new Vector2(llama.localPosition.x, llama.localPosition.z))));
                        }
                    }
                    isla.llamas = llamas.ToArray();
                    isla.celdaDeLlama = celdas.ToArray();
                }

                EscaladaJuez escalada = raiz.GetComponent<EscaladaJuez>();
                if (escalada != null)
                {
                    escalada.isla = isla;
                    if (escalada.etapas != null)
                    {
                        for (int i = 0; i < escalada.etapas.Length; i++)
                        {
                            EscaladaJuez.Etapa etapa = escalada.etapas[i];
                            if (etapa == null) continue;
                            if (etapa.ceden == null || etapa.ceden.Length == 0) etapa.ceden = CesionesPorDefecto(etapa);
                            if (etapa.caidaBloques == null || etapa.caidaBloques.duracion <= 0f) etapa.caidaBloques = new IslaRota.CaidaBloque();
                        }
                    }
                }
                else Debug.LogWarning("[IslaRotaBuilder] Isla.prefab no tiene EscaladaJuez: la isla no se partirá en la pelea.");

                PrefabUtility.SaveAsPrefabAsset(raiz, RutaIsla);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(raiz);
            }
        }

        private static Material MaterialDe(Transform pieza)
        {
            if (pieza == null) return null;
            Renderer renderer = pieza.GetComponent<Renderer>();
            return renderer != null ? renderer.sharedMaterial : null;
        }

        /// <summary>
        /// Lo que cede en cada etapa: en la segunda fase, los dos trozos de detrás del Juez; al 25 %, las dos esquinas de
        /// delante y el trozo de atrás (que se va más abajo aún, con el de detrás a la derecha que lo lleva). Cada trozo
        /// cede cuando sus grietas ya llegaron cerca del borde.
        /// </summary>
        internal static EscaladaJuez.Cesion[] CesionesPorDefecto(EscaladaJuez.Etapa etapa)
        {
            if (etapa.disparo == DisparoEtapa.FaseDelJuez)
            {
                return new[]
                {
                    new EscaladaJuez.Cesion { trozo = IslaRotaGeometria.TrozoDetrasIzquierda, hundimiento = 0.12f, inclinacion = 6f, retraso = 1.55f, duracion = 0.9f },
                    new EscaladaJuez.Cesion { trozo = IslaRotaGeometria.TrozoDetrasDerecha, hundimiento = 0.12f, inclinacion = 6f, retraso = 1.7f, duracion = 0.9f }
                };
            }
            return new[]
            {
                new EscaladaJuez.Cesion { trozo = IslaRotaGeometria.TrozoEsquinaIzquierda, hundimiento = 0.1f, inclinacion = 10f, retraso = 1.5f, duracion = 0.8f },
                new EscaladaJuez.Cesion { trozo = IslaRotaGeometria.TrozoEsquinaDerecha, hundimiento = 0.1f, inclinacion = 10f, retraso = 1.7f, duracion = 0.8f },
                new EscaladaJuez.Cesion { trozo = IslaRotaGeometria.TrozoAtras, hundimiento = 0.1f, inclinacion = 9f, retraso = 1.95f, duracion = 0.8f }
            };
        }

        /// <summary>El bloque de partículas de Vol_Isla_Desprendimiento se apaga: ahora cae el bloque real del muro.</summary>
        private static void ApagarBloqueDelEfecto()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(RutaDesprendimiento) == null) return;
            GameObject raiz = PrefabUtility.LoadPrefabContents(RutaDesprendimiento);
            try
            {
                Transform bloque = raiz.transform.Find("Bloque");
                if (bloque == null || !bloque.gameObject.activeSelf) return;
                bloque.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(raiz, RutaDesprendimiento);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(raiz);
            }
        }
    }
}
