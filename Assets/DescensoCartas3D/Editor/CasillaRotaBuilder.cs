using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Crea la casilla rota que ve el jugador cuando un mazo del Juez la golpea (DAI-28): la malla hundida, su material y el hijo
    /// <c>Rota</c> de <c>Casilla.prefab</c>. Solo crea lo que falta: lo que ya existe se edita en el Inspector y no se toca. Las
    /// grietas son huecos de verdad entre trozos con volumen, sin texturas ni dibujos (DAI-24). El mazo lo hace
    /// <see cref="VfxVolumenBuilder.RehacerMartillo"/>.
    /// Batch: <c>-executeMethod DescensoCartas3D.EditorTools.CasillaRotaBuilder.Crear</c>.
    /// </summary>
    public static class CasillaRotaBuilder
    {
        private const string Raiz = "Assets/DescensoCartas3D/";
        private const string RutaCasilla = Raiz + "Prefabs/Casilla.prefab";
        private const string RutaMaterial = Raiz + "Materials/Entorno/M_Casilla_Rota.mat";
        private const string CarpetaMallas = Raiz + "Models/Generated/Entorno/";
        // Medio lado de la casilla en metros: 0,11 de la malla Casilla_Plana por la escala de la raíz del prefab (3,7 y 4,3).
        private const float MedioX = 0.407f, MedioZ = 0.473f;
        private const float Fondo = 0.021f;

        /// <summary>Crea los assets que falten y engancha la casilla rota en la entera.</summary>
        public static void Crear()
        {
            Enganchar(Malla("Casilla_Rota", Hundida), MaterialRoto());
            AssetDatabase.SaveAssets();
            Debug.Log("[CasillaRotaBuilder] Casilla rota lista");
        }

        // ------------------------------------------------------------------ mallas
        private static Mesh Malla(string nombre, Action<MallaCel> construir)
        {
            string ruta = CarpetaMallas + nombre + ".asset";
            var existente = AssetDatabase.LoadAssetAtPath<Mesh>(ruta);
            if (existente != null) return existente;
            var m = new MallaCel();
            construir(m);
            Mesh malla = m.Crear(nombre);
            AssetDatabase.CreateAsset(malla, ruta);
            return malla;
        }

        /// <summary>El centro falta, donde cayó el mazo, y los trozos de alrededor se vencen hacia el hueco.</summary>
        private static void Hundida(MallaCel m)
        {
            var azar = new System.Random(41);
            Suelo(m);
            List<Trozo> trozos = Trozos(azar, 11, 0.03f);
            trozos.Sort((a, b) => a.Centro.sqrMagnitude.CompareTo(b.Centro.sqrMagnitude));
            for (int i = 1; i < trozos.Count; i++)
                Losa(m, trozos[i], 0.034f + trozos[i].Centro.magnitude * 0.1f, trozos[i].Centro.normalized * 0.2f, Entre(azar, 0.8f, 1f));
        }

        private struct Trozo
        {
            public List<Vector2> Borde;
            public Vector2 Centro;
        }

        private static float Entre(System.Random azar, float min, float max) => min + (float)azar.NextDouble() * (max - min);

        /// <summary>El fondo oscuro que se ve por las grietas, del tamaño de la casilla.</summary>
        private static void Suelo(MallaCel m)
        {
            m.Tono = new Color(0.1f, 0.1f, 0.1f, 1f);
            m.Dentro = new Vector3(0f, -1f, 0f);
            m.Quad(new Vector3(-MedioX, Fondo, -MedioZ), new Vector3(MedioX, Fondo, -MedioZ), new Vector3(MedioX, Fondo, MedioZ), new Vector3(-MedioX, Fondo, MedioZ));
        }

        /// <summary>Reparte la casilla en celdas de Voronoi y separa cada una de sus vecinas <paramref name="grieta"/> metros.</summary>
        private static List<Trozo> Trozos(System.Random azar, int cuantos, float grieta)
        {
            var semillas = new List<Vector2>();
            for (int intento = 0; semillas.Count < cuantos && intento < 2000; intento++)
            {
                var p = new Vector2(Entre(azar, -MedioX, MedioX), Entre(azar, -MedioZ, MedioZ));
                if (semillas.TrueForAll(s => (s - p).magnitude > 0.17f)) semillas.Add(p);
            }

            var trozos = new List<Trozo>();
            foreach (Vector2 s in semillas)
            {
                var borde = new List<Vector2>
                {
                    new Vector2(-MedioX, -MedioZ), new Vector2(MedioX, -MedioZ), new Vector2(MedioX, MedioZ), new Vector2(-MedioX, MedioZ)
                };
                foreach (Vector2 otra in semillas)
                {
                    if (otra == s) continue;
                    Vector2 hacia = (otra - s).normalized;
                    borde = Cortar(borde, hacia, Vector2.Dot((s + otra) * 0.5f, hacia) - grieta * 0.5f);
                }
                if (borde.Count < 3) continue;
                Vector2 centro = Vector2.zero;
                foreach (Vector2 p in borde) centro += p;
                trozos.Add(new Trozo { Borde = borde, Centro = centro / borde.Count });
            }
            return trozos;
        }

        /// <summary>La parte del polígono convexo con p · normal menor o igual que <paramref name="limite"/>.</summary>
        private static List<Vector2> Cortar(List<Vector2> poligono, Vector2 normal, float limite)
        {
            var dentro = new List<Vector2>();
            for (int i = 0; i < poligono.Count; i++)
            {
                Vector2 a = poligono[i], b = poligono[(i + 1) % poligono.Count];
                float da = Vector2.Dot(a, normal) - limite, db = Vector2.Dot(b, normal) - limite;
                if (da <= 0f) dentro.Add(a);
                if (da * db < 0f) dentro.Add(Vector2.Lerp(a, b, da / (da - db)));
            }
            return dentro;
        }

        /// <summary>Un trozo de losa: un prisma con la cara de arriba inclinada, que nunca se mete bajo el fondo.</summary>
        private static void Losa(MallaCel m, Trozo t, float alto, Vector2 inclinacion, float tono)
        {
            m.Tono = new Color(tono, tono, tono, 1f);
            m.Dentro = new Vector3(t.Centro.x, alto * 0.5f, t.Centro.y);
            int n = t.Borde.Count;
            var arriba = new Vector3[n];
            var abajo = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 p = t.Borde[i];
                abajo[i] = new Vector3(p.x, 0f, p.y);
                arriba[i] = new Vector3(p.x, Mathf.Max(Fondo + 0.006f, alto + Vector2.Dot(p - t.Centro, inclinacion)), p.y);
            }
            m.Cara(arriba);
            for (int i = 0; i < n; i++) m.Quad(abajo[i], abajo[(i + 1) % n], arriba[(i + 1) % n], arriba[i]);
        }

        // ------------------------------------------------------------------ material y prefabs
        private static Material MaterialRoto()
        {
            var existente = AssetDatabase.LoadAssetAtPath<Material>(RutaMaterial);
            if (existente != null) return existente;
            var losa = AssetDatabase.LoadAssetAtPath<Material>(Raiz + "Materials/Entorno/M_Losa.mat");
            var material = new Material(losa) { name = "M_Casilla_Rota" };
            material.SetColor("_ColorLuz", new Color(0.2f, 0.36f, 0.35f));
            material.SetColor("_ColorMedio", new Color(0.09f, 0.2f, 0.21f));
            material.SetColor("_ColorSombra", new Color(0.09f, 0.2f, 0.21f));
            AssetDatabase.CreateAsset(material, RutaMaterial);
            return material;
        }

        private static GameObject Pieza(string nombre, Mesh malla, Material material, Transform padre)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            go.AddComponent<MeshFilter>().sharedMesh = malla;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        /// <summary>Añade a la casilla el hijo <c>Rota</c> (apagado) y su referencia, si falta.</summary>
        private static void Enganchar(Mesh malla, Material material)
        {
            GameObject casilla = PrefabUtility.LoadPrefabContents(RutaCasilla);
            try
            {
                var so = new SerializedObject(casilla.GetComponent<BoardSlot>());
                SerializedProperty rota = so.FindProperty("rota");
                if (rota.objectReferenceValue != null) return;
                GameObject pieza = Pieza("Rota", malla, material, casilla.transform);
                // La malla está en metros: se deshace la escala de la raíz, que no es uniforme.
                Vector3 escala = casilla.transform.localScale;
                pieza.transform.localScale = new Vector3(1f / escala.x, 1f / escala.y, 1f / escala.z);
                pieza.SetActive(false);
                rota.objectReferenceValue = pieza;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(casilla, RutaCasilla);
            }
            finally { PrefabUtility.UnloadPrefabContents(casilla); }
        }
    }
}
