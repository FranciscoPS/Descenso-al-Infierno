using System;
using System.Collections.Generic;
using System.IO;
using DescensoCartas3D.Entorno;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// El entorno del primer nivel como piezas editables: mallas en Models/Generated/Entorno, materiales en
    /// Materials/Entorno y prefabs en Prefabs/Entorno (la isla, las ruinas, las rocas, los cristales, los braseros, las
    /// cadenas y el prefab raíz Entorno_Abismo que los coloca). "Crear lo que falte" nunca sobrescribe: lo que ya
    /// existe es tuyo y se edita en el Inspector. "Regenerar" lo rehace todo desde el código.
    /// </summary>
    public static class EntornoBuilder
    {
        private const string MeshFolder = "Assets/DescensoCartas3D/Models/Generated/Entorno";
        private const string MaterialFolder = "Assets/DescensoCartas3D/Materials/Entorno";
        private const string PrefabFolder = "Assets/DescensoCartas3D/Prefabs/Entorno";
        private const string VfxPrefabFolder = "Assets/DescensoCartas3D/Prefabs/Vfx";
        private const string SlotPrefabPath = "Assets/DescensoCartas3D/Prefabs/Casilla.prefab";
        public const string RootName = "Entorno_Abismo";
        public const string RootPrefabPath = PrefabFolder + "/" + RootName + ".prefab";
        private static bool _force;

        [MenuItem("Tools/Descenso al Infierno/Entorno/Crear lo que falte y colocarlo en MesaAuto")]
        public static void CrearYColocar()
        {
            Construir(false);
            InstalarEnMesaAuto();
        }

        [MenuItem("Tools/Descenso al Infierno/Entorno/Regenerar todo el entorno (sobrescribe)")]
        public static void Regenerar()
        {
            if (!EditorUtility.DisplayDialog("Regenerar entorno", "Se rehacen desde el código las mallas, los materiales y los prefabs del entorno. Los cambios hechos a mano en ellos se pierden.", "Regenerar", "Cancelar")) return;
            Construir(true);
            InstalarEnMesaAuto();
        }

        // ------------------------------------------------------------------ assets
        public static void Construir(bool forzar)
        {
            _force = forzar;
            ArteGenerado.Pintar(false);
            foreach (string folder in new[] { MeshFolder, MaterialFolder, PrefabFolder }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();

            // Todo el escenario va en tonos sólidos, sin texturas (DAI-24). Las rocas, la raíz de la isla, las ruinas y el
            // muro de la isla: dos tonos planos (luz cenital y un solo color de sombra, medio = sombra), sin tinta entre
            // caras ni canto, y una variedad por pieza (_VariacionPieza) según su posición.
            Material ruina = MaterialSolido("M_Ruina");
            Material roca = Piedra("M_Roca", "3F8580", "1E5354", "1E5354", 0f, 1f, VariacionRocas);
            Material islaMuro = MaterialSolido("M_Isla_Muro");
            Material islaRoca = Piedra("M_Isla_Roca", "426C58", "2A4B3D", "2A4B3D", 0f, 0.8f, 0f);
            // Hierro, oro y cristal (braseros y cristales) también van como las rocas: solo silueta, sin tinta entre caras.
            Material hierro = Piedra("M_Hierro", "5E8A88", "2B4A4C", "10272A", 0.2f, 0.5f, 0f);
            Material oro = Piedra("M_Oro", "F6D98A", "D9A441", "7A5A1E", 0f, 0.3f, 0f);
            Material cristal = Piedra("M_Cristal", "E8FFFA", "5BE8DA", "1E9C97", 0f, 0.35f, 0f);

            Material losa = MaterialSolido("M_Losa");
            Material altar = MaterialSolido("M_Altar");
            Material casilla = MaterialSolido("M_Casilla_Pintada");
            Material casillaHalo = Mat("M_Casilla_Halo", "Descenso/VFX/Resplandor", m =>
            {
                m.SetColor("_Color", Color.white);
                m.SetFloat("_Intensidad", 0.9f);
                m.SetFloat("_Caida", 1.6f);
                m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            });
            Material halo = Mat("M_Halo_Cian", "Descenso/VFX/Resplandor", m =>
            {
                m.SetColor("_Color", Hex("5BE8DA"));
                m.SetFloat("_Intensidad", 0.55f);
                m.SetFloat("_Caida", 2.2f);
                m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            });
            Material haloRojo = Mat("M_Halo_Carmesi", "Descenso/VFX/Resplandor", m =>
            {
                m.SetColor("_Color", Hex("FF3B4E"));
                m.SetFloat("_Intensidad", 0.5f);
                m.SetFloat("_Caida", 2.2f);
                m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            });
            Material cadena = MaterialSolido("M_Cadena");
            MaterialSolido("M_Cielo_Abismo");

            // Mallas.
            Mesh losaPlano = Malla("Losa_Plano", MallaLosa);
            Mesh islaCuerpo = Malla("Isla_Cuerpo", MallaIslaCuerpo);
            Mesh islaRaiz = Malla("Isla_Raiz", MallaIslaRaiz);
            Mesh torre = Malla("Torre", MallaTorre);
            Mesh arco = Malla("Arco", MallaArco);
            Mesh muro = Malla("Muro", MallaMuro);
            Mesh columnata = Malla("Columnata", MallaColumnata);
            Mesh puente = Malla("Puente", MallaPuente);
            Mesh rocaA = Malla("Roca_A", m => m.Roca(Vector3.zero, new Vector3(2.3f, 1.5f, 1.9f), 11, 1, 0.30f, 0.42f, 1.3f));
            Mesh rocaB = Malla("Roca_B", m => m.Roca(Vector3.zero, new Vector3(1.5f, 1.2f, 1.7f), 23, 1, 0.34f, 0.35f, 1.8f));
            Mesh rocaC = Malla("Roca_C", m => m.Roca(Vector3.zero, new Vector3(0.9f, 0.7f, 0.8f), 37, 1, 0.36f, 9f, 0.4f));
            Mesh cristales = Malla("Cristales", MallaCristales);
            Mesh braseroCuerpo = Malla("Brasero_Cuerpo", MallaBrasero);
            Mesh braseroAro = Malla("Brasero_Aro", m => m.Tronco(MallaCel.Poligono(8, 1f, 22.5f), Vector3.zero, 0.98f, 1.1f, 0.38f, 0.41f, false, false));
            Malla("Altar_Caja", MallaAltar);
            Malla("Casilla_Plana", MallaCasilla);
            Mesh plano = Malla("Plano_Halo", m => m.QuadUv(new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), Vector3.back));
            AssetDatabase.SaveAssets();

            // Prefabs de pieza.
            GameObject pTorre = Prefab("Torre", () => Pieza("Torre", torre, ruina));
            GameObject pArco = Prefab("Arco", () => Pieza("Arco", arco, ruina));
            GameObject pMuro = Prefab("Muro", () => Pieza("Muro", muro, ruina));
            GameObject pColumnata = Prefab("Columnata", () => Pieza("Columnata", columnata, ruina));
            GameObject pPuente = Prefab("Puente", () => Pieza("Puente", puente, ruina));
            GameObject pCristales = Prefab("Cristales", () =>
            {
                GameObject go = Pieza("Cristales", cristales, cristal);
                GameObject glow = Pieza("Halo", plano, halo, go.transform);
                glow.transform.localPosition = new Vector3(0f, 0.6f, 0f);
                glow.transform.localScale = Vector3.one * 3.4f;
                glow.AddComponent<MirarCamara>();
                return go;
            });
            GameObject pRocaA = Prefab("Roca_A", () => PiezaFlotante("Roca_A", rocaA, roca, 0.22f, 9f));
            GameObject pRocaB = Prefab("Roca_B", () => PiezaFlotante("Roca_B", rocaB, roca, 0.3f, 7f));
            GameObject pRocaC = Prefab("Roca_C", () => PiezaFlotante("Roca_C", rocaC, roca, 0.4f, 5.5f));
            Material llamaCian = LlamaPlana("Cian_Mundo");
            Material llamaCarmesi = LlamaPlana("Sangre_Mundo");
            GameObject pBrasero = Prefab("Brasero", () => Brasero("Brasero", braseroCuerpo, braseroAro, hierro, oro, plano, halo, llamaCian));
            GameObject pBraseroJuez = Prefab("Brasero_Juez", () => Brasero("Brasero_Juez", braseroCuerpo, braseroAro, hierro, oro, plano, haloRojo, llamaCarmesi));
            GameObject pCadena = Prefab("Cadena", () =>
            {
                var go = new GameObject("Cadena");
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = cadena;
                line.textureMode = LineTextureMode.Tile;
                line.alignment = LineAlignment.View;
                line.widthMultiplier = 0.42f;
                line.numCapVertices = 0;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                var end = new GameObject("Hasta");
                end.transform.SetParent(go.transform, false);
                end.transform.localPosition = new Vector3(-4f, -3f, -1f);
                var hang = go.AddComponent<CadenaColgante>();
                hang.hasta = end.transform;
                hang.Tender();
                return go;
            });
            GameObject pIsla = Prefab("Isla", () =>
            {
                var go = new GameObject("Isla");
                GameObject top = Pieza("Losa", losaPlano, losa, go.transform);
                top.transform.localPosition = new Vector3(0f, -0.03f, 0f);
                Pieza("Cuerpo", islaCuerpo, islaMuro, go.transform);
                Pieza("Raiz", islaRaiz, islaRoca, go.transform);
                // Cuatro braseros de fuego de almas en las diagonales libres, y dos carmesíes flanqueando al Juez.
                Vector3[] spots = { new Vector3(-3.9f, 0f, -3.0f), new Vector3(3.9f, 0f, -3.0f), new Vector3(-4.5f, 0f, 1.9f), new Vector3(4.5f, 0f, 1.9f) };
                for (int i = 0; i < spots.Length; i++) Anidar(pBrasero, go.transform, "Brasero_" + i, spots[i], Vector3.zero, 0.8f);
                Anidar(pBraseroJuez, go.transform, "Brasero_Juez_Izq", new Vector3(-1.25f, 0f, 1.3f), Vector3.zero, 0.7f);
                Anidar(pBraseroJuez, go.transform, "Brasero_Juez_Der", new Vector3(1.25f, 0f, 1.3f), Vector3.zero, 0.7f);
                return go;
            });

            Prefab(RootName, () => Raiz(pIsla, pTorre, pArco, pMuro, pColumnata, pPuente, pCristales, new[] { pRocaA, pRocaB, pRocaC }, pCadena));
            AssetDatabase.SaveAssets();
            _force = false;
        }

        // ------------------------------------------------------------- composición
        private struct Sitio
        {
            public GameObject Prefab; public string Nombre; public Vector3 Pos; public Vector3 Euler; public float Escala;
            public Sitio(GameObject prefab, string nombre, Vector3 pos, Vector3 euler, float escala) { Prefab = prefab; Nombre = nombre; Pos = pos; Euler = euler; Escala = escala; }
        }

        /// <summary>
        /// La composición copia la de la arena de referencia vista desde la cámara de la mesa (55° hacia abajo): la
        /// plataforma en el centro, construcciones cercanas a los lados cuyas cimas quedan a la altura de la losa, un
        /// puente roto que sale hacia abajo a la izquierda, rocas flotantes con cristales y, al fondo y más hondo, la
        /// ciudad en ruinas ya comida por la niebla.
        /// </summary>
        private static GameObject Raiz(GameObject isla, GameObject torre, GameObject arco, GameObject muro, GameObject columnata, GameObject puente, GameObject cristales, GameObject[] rocas, GameObject cadena)
        {
            var root = new GameObject(RootName);
            root.AddComponent<AmbienteAbismo>();
            Anidar(isla, root.transform, "Isla", Vector3.zero, Vector3.zero, 1f);

            Transform cerca = Grupo(root.transform, "Ruinas_Cerca");
            Transform lejos = Grupo(root.transform, "Ruinas_Lejos");
            Transform piedras = Grupo(root.transform, "Rocas");
            Transform cadenas = Grupo(root.transform, "Cadenas");

            var near = new List<Sitio>
            {
                // Izquierda: torre rota junto a la plataforma y el puente que sale hacia el borde inferior.
                new Sitio(torre, "Torre_Izquierda", new Vector3(-8.6f, 0.2f, 2.2f), new Vector3(0f, 25f, 0f), 0.95f),
                new Sitio(puente, "Puente_Izquierdo", new Vector3(-5.0f, -0.12f, -2.6f), new Vector3(0f, 242f, 0f), 0.8f),
                new Sitio(columnata, "Columnata_Izquierda", new Vector3(-7.7f, -2.0f, -1.2f), new Vector3(0f, 74f, 0f), 0.85f),
                // Derecha: puerta apuntada con su muro; más abajo, abismo abierto con rocas.
                new Sitio(arco, "Arco_Derecho", new Vector3(8.7f, -1.0f, 3.0f), new Vector3(0f, -62f, 0f), 0.95f),
                new Sitio(muro, "Muro_Derecho", new Vector3(9.6f, -3.0f, -0.4f), new Vector3(0f, -80f, 0f), 0.85f),
                new Sitio(torre, "Torre_Derecha", new Vector3(11.2f, -2.0f, 6.0f), new Vector3(0f, 110f, 0f), 0.85f),
            };
            foreach (Sitio s in near) Anidar(s.Prefab, cerca, s.Nombre, s.Pos, s.Euler, s.Escala);

            var far = new List<Sitio>
            {
                // La ciudad hundida: sólo se ven cimas, muy por debajo de la losa y ya del color de la bruma.
                new Sitio(torre, "Torre_Lejos_0", new Vector3(-10.5f, -5.5f, 10.5f), new Vector3(0f, 12f, 0f), 1.5f),
                new Sitio(muro, "Muro_Lejos_0", new Vector3(-15f, -8f, 15f), new Vector3(0f, 20f, 0f), 1.9f),
                new Sitio(arco, "Arco_Lejos_0", new Vector3(-7.5f, -9f, 17f), new Vector3(0f, -10f, 0f), 2.0f),
                new Sitio(torre, "Torre_Lejos_1", new Vector3(11.5f, -6.5f, 11.5f), new Vector3(0f, 70f, 0f), 1.6f),
                new Sitio(muro, "Muro_Lejos_1", new Vector3(16f, -9f, 16f), new Vector3(0f, -24f, 0f), 2.0f),
                new Sitio(torre, "Torre_Lejos_2", new Vector3(7f, -10f, 19f), new Vector3(0f, 40f, 0f), 2.1f),
                new Sitio(torre, "Torre_Lejos_3", new Vector3(-17f, -9f, 5f), new Vector3(0f, 80f, 0f), 1.8f),
                new Sitio(arco, "Arco_Lejos_1", new Vector3(18f, -8f, 4f), new Vector3(0f, 80f, 0f), 2.0f),
                new Sitio(torre, "Torre_Lejos_4", new Vector3(-13f, -12f, -4f), new Vector3(0f, 33f, 0f), 1.7f),
                new Sitio(torre, "Torre_Lejos_5", new Vector3(13.5f, -12f, -5f), new Vector3(0f, 57f, 0f), 1.7f),
            };
            foreach (Sitio s in far) Anidar(s.Prefab, lejos, s.Nombre, s.Pos, s.Euler, s.Escala);

            var rocks = new List<Sitio>
            {
                new Sitio(rocas[0], "Roca_Columnata", new Vector3(-7.9f, -2.75f, -1.9f), new Vector3(0f, 30f, 0f), 1.15f),
                new Sitio(rocas[1], "Roca_Izq_Alta", new Vector3(-6.5f, -1.4f, 4.4f), new Vector3(0f, 80f, 0f), 0.8f),
                new Sitio(rocas[2], "Roca_Izq_Suelta", new Vector3(-6.3f, -0.6f, -0.2f), new Vector3(10f, 40f, 0f), 0.55f),
                new Sitio(rocas[0], "Roca_Der_Media", new Vector3(7.2f, -3.6f, 0.9f), new Vector3(0f, 200f, 0f), 0.9f),
                new Sitio(rocas[1], "Roca_Der_Baja", new Vector3(7.6f, -2.2f, -3.9f), new Vector3(0f, 140f, 0f), 1.0f),
                new Sitio(rocas[2], "Roca_Der_Suelta", new Vector3(6.4f, -0.8f, 1.9f), new Vector3(0f, 10f, 14f), 0.6f),
                new Sitio(rocas[2], "Roca_Abajo_Izq", new Vector3(-5.6f, -2.2f, -5.2f), new Vector3(0f, 90f, 0f), 0.8f),
                new Sitio(rocas[1], "Roca_Lejos_Izq", new Vector3(-12f, -5f, 2f), new Vector3(0f, 0f, 0f), 1.6f),
                new Sitio(rocas[0], "Roca_Lejos_Der", new Vector3(12.5f, -6f, 0f), new Vector3(0f, 110f, 0f), 1.7f),
            };
            for (int i = 0; i < rocks.Count; i++)
            {
                Sitio s = rocks[i];
                GameObject rock = Anidar(s.Prefab, piedras, s.Nombre, s.Pos, s.Euler, s.Escala);
                var floating = rock.GetComponent<Flotacion>();
                if (floating != null)
                {
                    var serialized = new SerializedObject(floating);
                    serialized.FindProperty("desfase").floatValue = i * 1.7f;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                // Cristales sobre algunas rocas: el brillo cian que salpica el abismo.
                if (i % 2 == 1 || i == 0)
                {
                    GameObject crystal = Anidar(cristales, rock.transform, "Cristales", new Vector3(0.3f, 0.38f, 0.1f), new Vector3(0f, i * 47f, 0f), 0.75f);
                    crystal.transform.localScale = Vector3.one * (0.75f / Mathf.Max(0.01f, s.Escala));
                }
            }

            // Cadenas: del canto de la isla a las rocas y a las ruinas.
            Cadena(cadena, cadenas, "Cadena_Izq", new Vector3(-4.6f, -0.7f, -3.0f), new Vector3(-7.9f, -2.3f, -1.9f), 0.9f);
            Cadena(cadena, cadenas, "Cadena_Izq_Alta", new Vector3(-5.2f, -0.7f, 2.0f), new Vector3(-7.4f, -0.4f, 1.9f), 0.5f);
            Cadena(cadena, cadenas, "Cadena_Der", new Vector3(4.9f, -0.7f, -2.6f), new Vector3(7.6f, -1.8f, -3.9f), 0.8f);
            Cadena(cadena, cadenas, "Cadena_Der_Alta", new Vector3(5.3f, -0.7f, 1.8f), new Vector3(7.8f, -0.4f, 2.4f), 0.6f);

            // Ambiente vivo (niebla, motas, ojos): prefabs de partículas que hace el constructor de VFX.
            Transform ambiente = Grupo(root.transform, "Ambiente");
            AnidarVfx("Vfx_Niebla_Abismo", ambiente, "Niebla_Abismo", new Vector3(0f, -7.5f, 3f));
            AnidarVfx("Vfx_Motas_Abismo", ambiente, "Motas", new Vector3(0f, -1f, 0f));
            AnidarVfx("Vfx_Ojos", ambiente, "Ojos_Izq", new Vector3(-9.6f, -4.6f, -4.6f));
            AnidarVfx("Vfx_Ojos", ambiente, "Ojos_Der", new Vector3(10.2f, -5.4f, -3.2f));
            AnidarVfx("Vfx_Ojos", ambiente, "Ojos_Fondo", new Vector3(-12.5f, -8f, 8f));
            return root;
        }

        private static Transform Grupo(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject Anidar(GameObject prefab, Transform parent, string name, Vector3 position, Vector3 euler, float scale)
        {
            if (prefab == null) return null;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.localPosition = position;
            instance.transform.localRotation = Quaternion.Euler(euler);
            instance.transform.localScale = Vector3.one * scale;
            return instance;
        }

        private static GameObject AnidarVfx(string prefabName, Transform parent, string name, Vector3 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{VfxPrefabFolder}/{prefabName}.prefab");
            return prefab != null ? Anidar(prefab, parent, name, position, Vector3.zero, 1f) : null;
        }

        private static void Cadena(GameObject prefab, Transform parent, string name, Vector3 from, Vector3 to, float sag)
        {
            GameObject chain = Anidar(prefab, parent, name, from, Vector3.zero, 1f);
            if (chain == null) return;
            var hang = chain.GetComponent<CadenaColgante>();
            if (hang == null || hang.hasta == null) return;
            hang.hasta.position = parent.TransformPoint(to);
            hang.combadura = sag;
            hang.desfase = from.x * 0.7f;
            hang.Tender();
        }

        private static GameObject Pieza(string name, Mesh mesh, Material material, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        private static GameObject PiezaFlotante(string name, Mesh mesh, Material material, float amplitude, float period)
        {
            GameObject go = Pieza(name, mesh, material);
            var floating = go.AddComponent<Flotacion>();
            floating.amplitud = amplitude;
            floating.periodo = period;
            return go;
        }

        /// <summary>Material de la llama de los braseros (lo crea el constructor de VFX; si falta, lo crea aquí): Materials/EfectosCel/M_Cel_LlamaPlana_*.</summary>
        private static Material LlamaPlana(string name)
        {
            string path = $"Assets/DescensoCartas3D/Materials/EfectosCel/M_Cel_LlamaPlana_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                VfxBuilder.CrearMaterialesLlamaPlana();
                material = AssetDatabase.LoadAssetAtPath<Material>(path);
            }
            if (material == null) throw new InvalidOperationException($"Falta el material de la llama de los braseros '{name}' y no se pudo crear.");
            return material;
        }

        // La llama del brasero es un quad unitario con el pivote en el centro de su base (Plano_Llama), que mira a la
        // cámara (MirarCamara), con el shader LlamaPlana: la escala es el ancho y el alto del dibujo. Al girar hacia la
        // cámara gira alrededor de la base, así la base se queda en el cuenco en vez de adelantarse y tapar su frente,
        // como pasaba con el quad centrado. La base se apoya justo encima del disco oscuro del hueco (MallaBrasero, a
        // y = 1.085) y dentro del aro (que llega a 1.1): si quedara debajo, el disco taparía la parte baja del plano,
        // que se inclina hacia atrás, y la llama parecería salir de detrás del cuenco. 1.35 de alto (Francisco pidió un
        // cuarto menos que los 1.8 de antes; la llama ocupa el 80 % y el resto es para las lenguas que se desprenden)
        // y 2.25 de ancho (la proporción 5:3 del prototipo: la llama se inclina y se mece en altos del quad).
        private const float LlamaBaseY = 1.09f, LlamaAlto = 1.35f, LlamaAncho = 2.25f;

        private static Mesh MallaLlamaPlana()
            => Malla("Plano_Llama", m => m.QuadUv(new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 1f, 0f), new Vector3(-0.5f, 1f, 0f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), Vector3.back));

        private static GameObject LlamaDeBrasero(Transform brazier, Material flame)
        {
            // UNA llama dibujada entera por el shader LlamaPlana, en un plano que mira siempre a la cámara.
            GameObject go = Pieza("Llama", MallaLlamaPlana(), flame, brazier);
            go.transform.localPosition = new Vector3(0f, LlamaBaseY, 0f);
            go.transform.localScale = new Vector3(LlamaAncho, LlamaAlto, 1f);
            go.AddComponent<MirarCamara>();
            return go;
        }

        /// <summary>Menú de <see cref="CambiarLlamasDeLosBraseros"/>, con confirmación: rehace el hijo "Llama" de los braseros.</summary>
        [MenuItem("Tools/Descenso al Infierno/Entorno/Rehacer la llama de los braseros (sobrescribe)")]
        public static void CambiarLlamasDeLosBraserosMenu()
        {
            if (!EditorUtility.DisplayDialog("Cambiar las llamas", "Se rehace el hijo \"Llama\" de los prefabs Brasero y Brasero_Juez con la llama plana. Los cambios hechos a mano en ese hijo se pierden.", "Cambiar", "Cancelar")) return;
            CambiarLlamasDeLosBraseros();
        }

        /// <summary>
        /// Pone la llama plana (shader LlamaPlana) en los prefabs de brasero que ya existen: quita el hijo "Llama" que
        /// tengan (la llama de partículas, el plano con LlamaCel o una llama de tubo anterior) y crea uno nuevo con el
        /// material y las medidas actuales. Sólo toca ese hijo, así que se puede repetir tras ajustar las medidas. Crea
        /// los materiales y el quad Plano_Llama si faltan. Sin diálogo, para batch:
        /// <c>-executeMethod DescensoCartas3D.EditorTools.EntornoBuilder.CambiarLlamasDeLosBraseros</c>.
        /// </summary>
        public static void CambiarLlamasDeLosBraseros()
        {
            Material cian = LlamaPlana("Cian_Mundo");
            Material carmesi = LlamaPlana("Sangre_Mundo");
            int cambiados = 0;
            foreach ((string prefab, Material flame) in new[] { ("Brasero", cian), ("Brasero_Juez", carmesi) })
            {
                string path = $"{PrefabFolder}/{prefab}.prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) throw new InvalidOperationException("Falta el prefab " + path);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Transform old = root.transform.Find("Llama");
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                    LlamaDeBrasero(root.transform, flame);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    cambiados++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[EntornoBuilder] Llama plana puesta en {cambiados} prefab(s) de brasero.");
        }

        private static GameObject Brasero(string name, Mesh body, Mesh ring, Material iron, Material gold, Mesh plane, Material halo, Material flame)
        {
            GameObject go = Pieza(name, body, iron);
            Pieza("Aro", ring, gold, go.transform);
            GameObject glow = Pieza("Halo", plane, halo, go.transform);
            glow.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            glow.transform.localScale = Vector3.one * 2.6f;
            glow.AddComponent<MirarCamara>();
            LlamaDeBrasero(go.transform, flame);
            return go;
        }

        // ------------------------------------------------------------------ mallas
        /// <summary>
        /// El suelo es el propio polígono de 16 lados del canto (apotema <see cref="Arte.Losa.Radio"/>, el mismo anillo que
        /// Isla_Cuerpo, que queda un pelo por dentro), en abanico desde el centro y con la normal hacia arriba. Así el
        /// shader Losa no recorta nada y su profundidad y sus normales entran enteras en las texturas de profundidad de la
        /// cámara (de ahí lee ContornoTinta). Las UV valen lo que valían en el cuadrado de antes (u = x / lado + 0.5,
        /// v = z / lado + 0.5): son lineales en x y z, así que el shader saca de ellas las coordenadas polares exactas.
        /// </summary>
        private static void MallaLosa(MallaCel m)
        {
            Vector2[] ring = MallaCel.Poligono(16, Arte.Losa.Radio / Mathf.Cos(Mathf.PI / 16f), 11.25f);
            Vector2 UvDe(Vector2 p) => new Vector2(p.x / Arte.Losa.Lado + 0.5f, p.y / Arte.Losa.Lado + 0.5f);
            for (int i = 0; i < ring.Length; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % ring.Length];
                m.TriUv(Vector3.zero, new Vector3(a.x, 0f, a.y), new Vector3(b.x, 0f, b.y), UvDe(Vector2.zero), UvDe(a), UvDe(b), Vector3.up);
            }
        }

        private static void MallaIslaCuerpo(MallaCel m)
        {
            // Mismo polígono de 16 lados que el canto pintado de la losa, un pelo por dentro.
            float apothem = Arte.Losa.Radio - 0.06f;
            Vector2[] ring = MallaCel.Poligono(16, apothem / Mathf.Cos(Mathf.PI / 16f), 11.25f);
            m.Tronco(ring, Vector3.zero, -0.80f, -0.035f, 1f, 1f, false, true, new Color(0.22f, 0.22f, 0.22f));
            m.Tronco(ring, Vector3.zero, -1.00f, -0.80f, 1.035f, 1.035f);
            m.Tronco(ring, Vector3.zero, -1.30f, -1.00f, 0.975f, 0.975f);
            // Contrafuertes: un diente bajo cada vértice del canto.
            for (int i = 0; i < 16; i++)
            {
                float angle = (11.25f + i * 22.5f) * Mathf.Deg2Rad;
                Vector3 at = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (apothem + 0.02f);
                m.Matriz = Matrix4x4.TRS(at, Quaternion.Euler(0f, -(11.25f + i * 22.5f), 0f), Vector3.one);
                m.Caja(new Vector3(0f, -0.62f, 0f), new Vector3(0.36f, 1.0f, 0.5f));
            }
            m.Matriz = Matrix4x4.identity;
        }

        private static void MallaIslaRaiz(MallaCel m)
        {
            m.Roca(new Vector3(0f, -1.25f, 0f), new Vector3(5.45f, 2.7f, 5.45f), 5, 2, 0.13f, 0f, 2.3f);
            var random = new System.Random(8);
            for (int i = 0; i < 11; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f, radius = 2.2f + (float)random.NextDouble() * 2.6f;
                float length = 1.2f + (float)random.NextDouble() * 2.4f, width = 0.25f + (float)random.NextDouble() * 0.35f;
                var at = new Vector3(Mathf.Cos(angle) * radius, -1.6f - (5.2f - radius) * 0.9f, Mathf.Sin(angle) * radius);
                m.Tronco(MallaCel.Poligono(5, width, i * 31f), at, -length, 0.4f, 0.02f, 1f);
            }
        }

        /// <summary>Torre octogonal rota. El origen está en el adarve (la base del parapeto): se coloca por su cima.</summary>
        private static void MallaTorre(MallaCel m)
        {
            const float radius = 1.5f, height = 11f;
            Vector2[] ring = MallaCel.Poligono(8, radius, 22.5f);
            m.Tronco(ring, Vector3.zero, -height, -height + 1.2f, 1.26f, 1.10f);
            m.Tronco(ring, Vector3.zero, -height + 1.2f, 0f, 1.10f, 1f, false, true, new Color(0.24f, 0.24f, 0.24f));
            m.Tronco(ring, Vector3.zero, -4.1f, -3.8f, 1.14f, 1.14f);
            m.Tronco(ring, Vector3.zero, -0.55f, -0.2f, 1.17f, 1.17f);
            // Parapeto por tramos de altura desigual (la torre está rota por un lado) y almenas en los tramos enteros.
            float[] heights = { 1.25f, 1.25f, 0.8f, 0.3f, 0.55f, 1.25f, 1.05f, 1.25f };
            float apothem = radius * Mathf.Cos(Mathf.PI / 8f), edge = 2f * radius * Mathf.Sin(Mathf.PI / 8f);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f;
                m.Matriz = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, -angle, 0f), Vector3.one) * Matrix4x4.Translate(new Vector3(apothem + 0.02f, 0f, 0f));
                m.Caja(new Vector3(0f, heights[i] * 0.5f, 0f), new Vector3(0.36f, heights[i], edge * 1.12f));
                if (heights[i] > 1f)
                {
                    m.Caja(new Vector3(0f, heights[i] + 0.22f, -edge * 0.3f), new Vector3(0.36f, 0.44f, edge * 0.34f));
                    m.Caja(new Vector3(0f, heights[i] + 0.22f, edge * 0.3f), new Vector3(0.36f, 0.44f, edge * 0.34f));
                }
                // Saeteras oscuras en tres caras.
                if (i % 3 == 0)
                {
                    Color tone = m.Tono;
                    m.Tono = new Color(0.18f, 0.18f, 0.18f);
                    m.Caja(new Vector3(0.16f, -2.3f, 0f), new Vector3(0.12f, 1.15f, 0.32f));
                    m.Caja(new Vector3(0.16f, -6.4f, 0f), new Vector3(0.12f, 1.15f, 0.32f));
                    m.Tono = tone;
                }
            }
            m.Matriz = Matrix4x4.identity;
        }

        /// <summary>Puerta apuntada entre dos pilares, con un trozo de hastial. El origen está en el arranque del arco.</summary>
        private static void MallaArco(MallaCel m)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                m.Caja(new Vector3(side * 1.85f, -4.5f, 0f), new Vector3(1.1f, 9f, 1.1f));
                m.Caja(new Vector3(side * 1.85f, 0.12f, 0f), new Vector3(1.36f, 0.24f, 1.36f));
                m.Caja(new Vector3(side * 1.85f, -3.6f, -0.8f), new Vector3(0.9f, 3.2f, 0.7f));
                m.Caja(new Vector3(side * 1.85f, -5.6f, -1.25f), new Vector3(0.9f, 2.4f, 0.6f));
            }
            m.ArcoApuntado(new Vector3(0f, 0.24f, 0f), 1.3f, 0f, 0.55f, 0.95f, 6);
            // Hastial roto: entero a la izquierda, mordido a la derecha.
            m.Caja(new Vector3(-1.95f, 1.5f, 0f), new Vector3(1.3f, 2.5f, 0.85f));
            m.Caja(new Vector3(-1.2f, 3.1f, 0f), new Vector3(1.4f, 0.9f, 0.85f));
            m.Caja(new Vector3(-0.5f, 3.9f, 0f), new Vector3(0.8f, 0.8f, 0.85f));
            m.Caja(new Vector3(2.0f, 0.95f, 0f), new Vector3(1.2f, 1.4f, 0.85f));
            m.Caja(new Vector3(1.65f, 1.95f, 0f), new Vector3(0.6f, 0.6f, 0.85f));
        }

        /// <summary>Lienzo de muro con tres ventanas apuntadas y la coronación rota. El origen está en el alféizar.</summary>
        private static void MallaMuro(MallaCel m)
        {
            m.Caja(new Vector3(0f, -4f, 0f), new Vector3(7.4f, 8f, 0.8f));
            m.Caja(new Vector3(0f, 0.1f, 0f), new Vector3(7.8f, 0.22f, 1.05f));
            float[] piers = { -3.35f, -1.12f, 1.12f, 3.35f };
            foreach (float x in piers) m.Caja(new Vector3(x, 1.3f, 0f), new Vector3(0.62f, 2.2f, 0.8f));
            float[] windows = { -2.235f, 0f, 2.235f };
            foreach (float x in windows) m.ArcoApuntado(new Vector3(x, 2.4f, 0f), 0.8f, 0f, 0.3f, 0.8f, 5);
            m.Caja(new Vector3(-2.5f, 4.35f, 0f), new Vector3(2.6f, 1.3f, 0.8f));
            m.Caja(new Vector3(-3.2f, 5.4f, 0f), new Vector3(1.1f, 0.9f, 0.8f));
            m.Caja(new Vector3(0.1f, 4.1f, 0f), new Vector3(2.0f, 0.8f, 0.8f));
            m.Caja(new Vector3(3.3f, 3.0f, 0f), new Vector3(0.7f, 1.2f, 0.8f));
            // Contrafuertes hacia el abismo.
            foreach (float x in new[] { -3.5f, 0f, 3.5f }) m.Caja(new Vector3(x, -3.2f, -0.75f), new Vector3(0.8f, 5.6f, 0.8f));
        }

        private static void Columna(MallaCel m, Vector3 at, float height, bool capital)
        {
            if (capital)
                m.Torno(at, new[] { 0.44f, 0.44f, 0.34f, 0.30f, 0.27f, 0.34f, 0.46f, 0.46f }, new[] { 0f, 0.18f, 0.28f, 0.42f, height - 0.42f, height - 0.3f, height - 0.14f, height }, 10);
            else
                m.Torno(at, new[] { 0.44f, 0.44f, 0.34f, 0.30f, 0.28f, 0.17f }, new[] { 0f, 0.18f, 0.28f, 0.42f, height - 0.18f, height }, 10);
        }

        private static void MallaColumnata(MallaCel m)
        {
            m.Caja(new Vector3(0f, -0.25f, 0f), new Vector3(4.3f, 0.5f, 1.7f));
            m.Caja(new Vector3(0f, -0.65f, 0f), new Vector3(4.7f, 0.3f, 2.0f));
            Columna(m, new Vector3(-1.45f, 0f, 0f), 3.5f, true);
            Columna(m, new Vector3(0f, 0f, 0.1f), 2.1f, false);
            Columna(m, new Vector3(1.45f, 0f, -0.05f), 1.0f, false);
            m.Caja(new Vector3(-1.45f, 3.68f, 0f), new Vector3(1.3f, 0.36f, 1.0f));
            // Un tambor caído.
            m.Matriz = Matrix4x4.TRS(new Vector3(0.9f, 0.3f, 0.5f), Quaternion.Euler(0f, 30f, 90f), Vector3.one);
            m.Torno(Vector3.zero, new[] { 0.30f, 0.30f }, new[] { -0.45f, 0.45f }, 10);
            m.Matriz = Matrix4x4.identity;
        }

        /// <summary>Puente roto: sale del origen hacia +Z. Tablero, pretiles almenados, un arco apuntado y su pila.</summary>
        private static void MallaPuente(MallaCel m)
        {
            const float length = 5.2f;
            m.Caja(new Vector3(0f, -0.2f, length * 0.5f), new Vector3(1.8f, 0.4f, length));
            foreach (float side in new[] { -1f, 1f })
            {
                m.Caja(new Vector3(side * 0.82f, 0.22f, length * 0.5f), new Vector3(0.18f, 0.44f, length));
                for (float z = 0.5f; z < length; z += 1.0f) m.Caja(new Vector3(side * 0.82f, 0.56f, z), new Vector3(0.2f, 0.26f, 0.45f));
            }
            // Extremo roto: losas sueltas a distinta altura.
            m.Caja(new Vector3(-0.42f, -0.2f, length + 0.45f), new Vector3(0.95f, 0.4f, 0.9f));
            m.Caja(new Vector3(0.5f, -0.2f, length + 0.2f), new Vector3(0.7f, 0.4f, 0.4f));
            m.Caja(new Vector3(0.1f, -0.75f, length + 1.5f), new Vector3(0.8f, 0.36f, 0.7f));
            // Arco y pila: el arco se construye en XY y se gira para que su luz corra a lo largo del puente.
            m.Caja(new Vector3(0f, -5.4f, 3.9f), new Vector3(1.5f, 10f, 1.2f));
            m.Matriz = Matrix4x4.TRS(new Vector3(0f, -2.0f, 1.9f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            m.ArcoApuntado(Vector3.zero, 1.35f, 0f, 0.45f, 1.5f, 5);
            m.Matriz = Matrix4x4.identity;
            m.Caja(new Vector3(0f, -1.05f, 1.9f), new Vector3(1.5f, 1.3f, 4.0f));
        }

        private static void MallaCristales(MallaCel m)
        {
            Vector3[] at = { new Vector3(0f, 0f, 0f), new Vector3(0.34f, 0f, 0.1f), new Vector3(-0.3f, 0f, 0.16f), new Vector3(0.08f, 0f, -0.3f), new Vector3(-0.2f, 0f, -0.2f) };
            Vector3[] tilt = { new Vector3(4f, 0f, -6f), new Vector3(10f, 0f, -32f), new Vector3(-8f, 0f, 30f), new Vector3(-34f, 0f, -8f), new Vector3(-22f, 0f, 24f) };
            float[] size = { 1.5f, 0.9f, 1.0f, 0.7f, 0.55f };
            for (int i = 0; i < at.Length; i++)
            {
                m.Matriz = Matrix4x4.TRS(at[i], Quaternion.Euler(tilt[i]), Vector3.one * size[i]);
                Vector2[] hex = MallaCel.Poligono(6, 0.15f, i * 17f);
                m.Tronco(hex, Vector3.zero, -0.2f, 0.78f, 0.85f, 1f, true, false);
                m.Tronco(hex, Vector3.zero, 0.78f, 1.08f, 1f, 0.02f, false, true);
            }
            m.Matriz = Matrix4x4.identity;
        }

        private static void MallaBrasero(MallaCel m)
        {
            m.Torno(Vector3.zero, new[] { 0.32f, 0.32f, 0.13f, 0.09f, 0.09f, 0.15f, 0.34f, 0.37f }, new[] { 0f, 0.07f, 0.17f, 0.3f, 0.76f, 0.84f, 0.98f, 1.08f }, 8, 22.5f);
            // El hueco del cuenco: un disco oscuro sobre el borde, donde arde la llama.
            Color tone = m.Tono;
            m.Tono = new Color(0.16f, 0.16f, 0.16f);
            m.Dentro = new Vector3(0f, 0.5f, 0f);
            var hollow = new List<Vector3>();
            foreach (Vector2 p in MallaCel.Poligono(8, 0.31f, 22.5f)) hollow.Add(new Vector3(p.x, 1.085f, p.y));
            m.Cara(hollow);
            m.Tono = tone;
            // Tres garras en el pie.
            for (int i = 0; i < 3; i++)
            {
                m.Matriz = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, i * 120f, 0f), Vector3.one);
                m.Caja(new Vector3(0.3f, 0.06f, 0f), new Vector3(0.26f, 0.12f, 0.12f));
            }
            m.Matriz = Matrix4x4.identity;
        }

        /// <summary>Caja unidad (como el cubo de Unity) con la cara de arriba mapeada entera y los cantos a la cenefa.</summary>
        private static void MallaAltar(MallaCel m)
        {
            const float h = 0.5f;
            m.QuadUv(new Vector3(-h, h, -h), new Vector3(h, h, -h), new Vector3(h, h, h), new Vector3(-h, h, h),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), Vector3.up);
            Vector2 a = new Vector2(0.10f, 0.012f), b = new Vector2(0.90f, 0.012f), c = new Vector2(0.90f, 0.05f), d = new Vector2(0.10f, 0.05f);
            m.QuadUv(new Vector3(-h, -h, -h), new Vector3(h, -h, -h), new Vector3(h, h, -h), new Vector3(-h, h, -h), a, b, c, d, Vector3.back);
            m.QuadUv(new Vector3(h, -h, h), new Vector3(-h, -h, h), new Vector3(-h, h, h), new Vector3(h, h, h), a, b, c, d, Vector3.forward);
            m.QuadUv(new Vector3(-h, -h, h), new Vector3(-h, -h, -h), new Vector3(-h, h, -h), new Vector3(-h, h, h), a, b, c, d, Vector3.left);
            m.QuadUv(new Vector3(h, -h, -h), new Vector3(h, -h, h), new Vector3(h, h, h), new Vector3(h, h, -h), a, b, c, d, Vector3.right);
        }

        /// <summary>Plano de la casilla en el espacio local del prefab (su escala convierte 0.22 en el tamaño real).</summary>
        private static void MallaCasilla(MallaCel m)
        {
            const float h = 0.11f, y = 0.11f;
            m.QuadUv(new Vector3(-h, y, -h), new Vector3(h, y, -h), new Vector3(h, y, h), new Vector3(-h, y, h),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), Vector3.up);
        }

        // -------------------------------------------------------------- utilidades
        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            return color;
        }

        /// <summary>Variación entre rocas (_VariacionPieza de M_Roca): las rocas ya eran sólidas y solo ganan esta propiedad.</summary>
        private const float VariacionRocas = 0.5f;

        private const string SolidosMenu = "Tools/Descenso al Infierno/Entorno/Restablecer el escenario a tonos sólidos (sobrescribe)";

        /// <summary>
        /// Los materiales del escenario en tonos sólidos (DAI-24): nombre, shader y ajuste de sus propiedades. Los usan
        /// <see cref="Construir"/> (crea los que falten) y <see cref="RestablecerEscenarioSolido"/> (rehace los que ya
        /// existen). Los colores de las zonas de Casilla, Pintado, CieloAbismo y CadenaSolida son los valores por
        /// defecto de sus shaders: solo se ajusta aquí lo que no es el valor por defecto.
        /// </summary>
        private static readonly (string nombre, string shader, Action<Material> ajuste)[] MaterialesSolidos =
        {
            // Ruinas: dos tonos como las rocas; el tono claro un poco más alto para que las cimas se lean.
            ("M_Ruina", "Descenso/Entorno/PiedraCel", m => AjustePiedra(m, "4A8F86", "22595A", "22595A", 0f, 1f, 0.6f, true)),
            // Muro de la isla: verde de la losa, dos tonos.
            ("M_Isla_Muro", "Descenso/Entorno/PiedraCel", m => AjustePiedra(m, "6E9F7C", "3F6B57", "3F6B57", 0f, 0.55f, 0.4f, true)),
            // Suelo donde se juega: un solo color sólido, sin anillos, bandas ni losas (decisión de Francisco, 2026-11-19).
            // Mismo shader y mismos tonos que el muro de la isla, así la plataforma se lee como una sola pieza.
            ("M_Losa", "Descenso/Entorno/PiedraCel", m => AjustePiedra(m, "6E9F7C", "3F6B57", "3F6B57", 0f, 0.55f, 0.4f, true)),
            ("M_Altar", "Descenso/Entorno/Pintado", m => { }),
            ("M_Casilla_Pintada", "Descenso/Entorno/Casilla", m => { }),
            ("M_Cadena", "Descenso/Entorno/CadenaSolida", m => m.SetFloat("_ZTest", (float)CompareFunction.LessEqual)),
            ("M_Cielo_Abismo", "Descenso/Entorno/CieloAbismo", m => { }),
        };

        private static Material MaterialSolido(string name)
        {
            foreach (var (nombre, shader, ajuste) in MaterialesSolidos)
                if (nombre == name) return Mat(nombre, shader, ajuste);
            throw new ArgumentException("No es un material sólido del escenario: " + name);
        }

        /// <summary>Menú de <see cref="RestablecerEscenarioSolido"/>, con confirmación.</summary>
        [MenuItem(SolidosMenu)]
        public static void RestablecerEscenarioSolidoMenu()
        {
            if (!EditorUtility.DisplayDialog("Escenario en tonos sólidos", "Los materiales M_Ruina, M_Isla_Muro, M_Losa, M_Altar, M_Casilla_Pintada, M_Cadena y M_Cielo_Abismo vuelven a los valores de sus shaders y a la paleta del constructor, y la malla Losa_Plano se rehace como el polígono del suelo. Los ajustes hechos a mano en esos materiales se pierden. M_Roca, M_Hierro, M_Oro y M_Cristal solo cambian en la variedad por pieza y en \"sin aristas de tinta\".", "Restablecer", "Cancelar")) return;
            RestablecerEscenarioSolido();
        }

        /// <summary>Materiales de PiedraCel que ya existían y solo ganan "sin aristas de tinta" (como las rocas): sus demás valores no se tocan.</summary>
        private static readonly string[] MaterialesSoloSilueta = { "M_Hierro", "M_Oro", "M_Cristal" };

        /// <summary>
        /// Pasa a tonos sólidos (sin texturas) los materiales del escenario que ya existen: los rehace en limpio con los
        /// valores por defecto de su shader y la paleta del constructor, copiándolos sobre el asset existente para
        /// conservar su GUID y su .meta (los prefabs y la escena siguen apuntando al mismo material). A M_Roca solo le
        /// añade la variedad por pieza, y a M_Hierro, M_Oro y M_Cristal les serializa "sin aristas de tinta" = 1: lo
        /// demás de esos cuatro queda como estaba. También rehace en su sitio la malla Losa_Plano (el polígono del suelo,
        /// <see cref="MallaLosa"/>), conservando su GUID: Isla.prefab la sigue referenciando. Sin diálogo, para batch:
        /// <c>-executeMethod DescensoCartas3D.EditorTools.EntornoBuilder.RestablecerEscenarioSolido</c>.
        /// </summary>
        public static void RestablecerEscenarioSolido()
        {
            int rehechos = 0;
            Directory.CreateDirectory(MeshFolder);
            bool forzadoAntes = _force;
            _force = true;
            try { Malla("Losa_Plano", MallaLosa); }
            finally { _force = forzadoAntes; }
            foreach (var (nombre, shaderName, ajuste) in MaterialesSolidos)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{nombre}.mat");
                if (material == null) continue;
                Shader shader = Shader.Find(shaderName);
                if (shader == null) throw new InvalidOperationException("Falta el shader " + shaderName);
                var limpio = new Material(shader);
                try
                {
                    ajuste(limpio);
                    string nombreAsset = material.name;
                    EditorUtility.CopySerialized(limpio, material);
                    material.name = nombreAsset;
                }
                finally
                {
                    Object.DestroyImmediate(limpio);
                }
                EditorUtility.SetDirty(material);
                rehechos++;
            }
            var rocaMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/M_Roca.mat");
            if (rocaMaterial != null)
            {
                rocaMaterial.SetFloat("_VariacionPieza", VariacionRocas);
                EditorUtility.SetDirty(rocaMaterial);
            }
            foreach (string nombre in MaterialesSoloSilueta)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{nombre}.mat");
                if (material == null) continue;
                material.SetFloat(DescensoCartas3D.Entorno.ContornoTinta.PropiedadSinAristas, 1f);
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[EntornoBuilder] {rehechos} material(es) del escenario restablecidos a tonos sólidos; Losa_Plano rehecha como polígono; variedad puesta en M_Roca; solo silueta en hierro, oro y cristal.");
        }

        private static void AjustePiedra(Material m, string light, string mid, string shadow, float rim, float fog, float variacion, bool sinAristasDeTinta)
        {
            m.SetFloat(DescensoCartas3D.Entorno.ContornoTinta.PropiedadSinAristas, sinAristasDeTinta ? 1f : 0f);
            m.SetColor("_ColorLuz", Hex(light));
            m.SetColor("_ColorMedio", Hex(mid));
            m.SetColor("_ColorSombra", Hex(shadow));
            m.SetFloat("_FuerzaCanto", rim);
            m.SetFloat("_Niebla", fog);
            m.SetFloat("_VariacionPieza", variacion);
        }

        /// <summary>Material de PiedraCel en tonos sólidos: tres tonos de la luz cel, canto, niebla y variedad por pieza.</summary>
        /// <param name="sinAristasDeTinta">true: ContornoTinta solo le pinta la silueta, no las aristas entre caras (rocas lisas).</param>
        private static Material Piedra(string name, string light, string mid, string shadow, float rim, float fog, float variacion, bool sinAristasDeTinta = true)
            => Mat(name, "Descenso/Entorno/PiedraCel", m => AjustePiedra(m, light, mid, shadow, rim, fog, variacion, sinAristasDeTinta));

        private static Material Mat(string name, string shaderName, Action<Material> setup)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null && !_force) return existing;
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Falta el shader " + shaderName);
            Material material = existing;
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else material.shader = shader;
            setup?.Invoke(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Mesh Malla(string name, Action<MallaCel> build)
        {
            string path = $"{MeshFolder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null && !_force) return existing;
            var builder = new MallaCel();
            build(builder);
            Mesh mesh = builder.Crear(name);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = name;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        private static GameObject Prefab(string name, Func<GameObject> build)
        {
            string path = $"{PrefabFolder}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !_force) return existing;
            GameObject temp = build();
            try
            {
                return PrefabUtility.SaveAsPrefabAsset(temp, path);
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }

        // ------------------------------------------------------------------ escena
        /// <summary>
        /// Coloca el entorno en MesaAuto la primera vez: instancia el prefab raíz, retira el abismo antiguo, apaga el
        /// modelo de arena viejo, viste al Juez y a las casillas con sus piezas pintadas y pone en la cámara el cielo,
        /// el contorno de tinta y el posproceso. Lo que ya esté puesto no se toca.
        /// </summary>
        public static void InstalarEnMesaAuto()
        {
            Scene scene = EditorSceneManager.OpenScene(BelmontStyleBuilder.MesaScenePath, OpenSceneMode.Single);
            Instalar(scene, _force);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Entorno] Entorno colocado en MesaAuto.");
        }

        public static void Instalar(Scene scene, bool forzar)
        {
            GameObject current = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Abismo_Belmont") Object.DestroyImmediate(root);
                else if (root.name == RootName) current = root;
                else if (root.name == "MapModel")
                    foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled = false;
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RootPrefabPath);
            if (prefab == null) throw new InvalidOperationException("Falta " + RootPrefabPath);
            if (current == null)
            {
                current = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                current.transform.SetAsLastSibling();
            }

            // Cámara: el pozo como cielo, tinta y acabado.
            Camera camera = Camera.main;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.Skybox;
                var sky = camera.GetComponent<Skybox>();
                if (sky == null) sky = camera.gameObject.AddComponent<Skybox>();
                if (sky.material == null || forzar) sky.material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/M_Cielo_Abismo.mat");
                var ink = camera.GetComponent<ContornoTinta>();
                if (ink == null) ink = camera.gameObject.AddComponent<ContornoTinta>();
                ink.AsignarShader(Shader.Find("Hidden/Descenso/ContornoTinta"));
                var post = camera.GetComponent<PostBelmont>();
                if (post == null) post = camera.gameObject.AddComponent<PostBelmont>();
                post.AsignarShader(Shader.Find("Hidden/Descenso/PostBelmont"));
                EditorUtility.SetDirty(ink);
                EditorUtility.SetDirty(post);
            }

            // El altar del Juez.
            var altarMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/M_Altar.mat");
            var altarMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshFolder}/Altar_Caja.asset");
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != "Jefe") continue;
                Transform body = root.transform.Find("Cuerpo");
                if (body != null)
                {
                    var renderer = body.GetComponent<MeshRenderer>();
                    var filter = body.GetComponent<MeshFilter>();
                    if (renderer != null && (renderer.sharedMaterial != altarMaterial || forzar))
                    {
                        renderer.sharedMaterial = altarMaterial;
                        if (filter != null && altarMesh != null) filter.sharedMesh = altarMesh;
                    }
                }
                Transform flames = root.transform.Find("Llamas_Jefe");
                if (flames != null) Object.DestroyImmediate(flames.gameObject);
            }

            VestirCasillas(scene, forzar);
        }

        /// <summary>
        /// La casilla pasa a ser su pieza pintada: malla plana, material Casilla, colores de estado y un halo hijo que
        /// BoardSlot enciende en las casillas especiales. Se hace en el prefab; en la escena sólo se retiran los
        /// ajustes sueltos que taparían al prefab.
        /// </summary>
        private static void VestirCasillas(Scene scene, bool forzar)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/M_Casilla_Pintada.mat");
            var haloMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/M_Casilla_Halo.mat");
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshFolder}/Casilla_Plana.asset");
            var plane = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshFolder}/Plano_Halo.asset");
            if (material == null || mesh == null) return;

            GameObject prefab = PrefabUtility.LoadPrefabContents(SlotPrefabPath);
            try
            {
                var renderer = prefab.GetComponent<MeshRenderer>();
                if (renderer != null && (renderer.sharedMaterial != material || forzar))
                {
                    Vestir(prefab, material, haloMaterial, mesh, plane);
                    PrefabUtility.SaveAsPrefabAsset(prefab, SlotPrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }

            string[] properties = { "normalColor", "validLow", "validHigh", "hoverColor", "specialEffectColor", "emissionIntensity", "cuerpo", "halo" };
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (BoardSlot slot in root.GetComponentsInChildren<BoardSlot>(true))
                {
                    if (!PrefabUtility.IsPartOfPrefabInstance(slot))
                    {
                        var own = slot.GetComponent<MeshRenderer>();
                        if (own != null && (own.sharedMaterial != material || forzar)) Vestir(slot.gameObject, material, haloMaterial, mesh, plane);
                        continue;
                    }
                    var serialized = new SerializedObject(slot);
                    foreach (string property in properties)
                    {
                        SerializedProperty found = serialized.FindProperty(property);
                        if (found != null && found.prefabOverride) PrefabUtility.RevertPropertyOverride(found, InteractionMode.AutomatedAction);
                    }
                    foreach (Component component in new Component[] { slot.GetComponent<MeshRenderer>(), slot.GetComponent<MeshFilter>() })
                        if (component != null && PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RevertObjectOverride(component, InteractionMode.AutomatedAction);
                }
            }
        }

        private static void Vestir(GameObject slotObject, Material material, Material haloMaterial, Mesh mesh, Mesh plane)
        {
            var renderer = slotObject.GetComponent<MeshRenderer>();
            var filter = slotObject.GetComponent<MeshFilter>();
            if (filter != null) filter.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            Transform halo = slotObject.transform.Find("Halo");
            if (halo == null && haloMaterial != null && plane != null)
            {
                var go = new GameObject("Halo");
                go.transform.SetParent(slotObject.transform, false);
                // Tumbado sobre la losa, un poco mayor que la casilla y justo por debajo de ella.
                go.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                go.transform.localScale = new Vector3(0.40f, 0.40f, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = plane;
                var haloRenderer = go.AddComponent<MeshRenderer>();
                haloRenderer.sharedMaterial = haloMaterial;
                haloRenderer.shadowCastingMode = ShadowCastingMode.Off;
                haloRenderer.receiveShadows = false;
                go.SetActive(false);
                halo = go.transform;
            }

            var slot = slotObject.GetComponent<BoardSlot>();
            if (slot == null) return;
            var serialized = new SerializedObject(slot);
            void SetColor(string property, Color color)
            {
                SerializedProperty found = serialized.FindProperty(property);
                if (found != null) found.colorValue = color;
            }
            SetColor("normalColor", new Color(0.05f, 0.26f, 0.27f));
            SetColor("validLow", new Color(0.78f, 0.52f, 0.14f));
            SetColor("validHigh", new Color(1f, 0.87f, 0.42f));
            SetColor("hoverColor", new Color(1f, 0.94f, 0.62f));
            SetColor("specialEffectColor", new Color(0.62f, 0.32f, 0.88f));
            SerializedProperty body = serialized.FindProperty("cuerpo");
            if (body != null) body.objectReferenceValue = renderer;
            SerializedProperty haloProperty = serialized.FindProperty("halo");
            if (haloProperty != null && halo != null) haloProperty.objectReferenceValue = halo.GetComponent<Renderer>();
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
