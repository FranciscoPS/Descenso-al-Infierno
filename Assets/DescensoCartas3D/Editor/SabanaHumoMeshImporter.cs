using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Convierte las mallas de humo que genera Tools/VfxGraphGen (sabana_mesh.py, ramas_mesh.py y tubos_mesh.py → out/*.json)
    /// en assets de malla. Las mallas planas miran a la cámara; los tubos traen sus normales.
    /// El JSON trae cuatro juegos de UV que lee SG_SabanaHumo: uv0 = (s, v) a lo largo y a lo ancho de las hebras, más
    /// (desvío del v de la textura, multiplicador de flujo) en el prototipo de ramas, uv1 = (t de la fuente a la punta, ancho,
    /// v de la sábana; en los tubos, la vuelta del medio tubo achatado), uv2 = dirección transversal (y en los tubos, su
    /// posición en la pantalla de referencia), uv3 = (distancia a la punta, distancia a la fuente) y, solo en los tubos,
    /// color de vértice = (normal del tronco, sombra de los tubos de adelante); el target Built-in de Shader Graph no lee uv4.
    /// Solo corre en el editor: la escena guarda la malla resultante y no se calcula nada al jugar.
    /// </summary>
    public static class SabanaHumoMeshImporter
    {
        private const string SourceDir = "Tools/VfxGraphGen/out";
        private const string TargetDir = "Assets/DescensoCartas3D/3D Models";
        // La onda de vértices mueve la tela hasta ~1 unidad: límites más amplios para que no desaparezca al borde de la cámara.
        private const float BoundsPadding = 2f;

        [System.Serializable]
        private class MeshData
        {
            public string name;
            public float[] vertices;
            public float[] normals;     // solo las mallas 3D (tubos); las planas miran a la cámara
            public float[] uv0;
            public float[] uv1;
            public float[] uv2;
            public float[] uv3;
            public float[] colors;      // solo los tubos: (normal del tronco x 0,5 + 0,5, sombra de los tubos de adelante)
            public int[] triangles;
        }

        [MenuItem("Tools/Descenso al Infierno/VFX/Importar mallas de humo")]
        public static void ImportAll()
        {
            if (!Directory.Exists(SourceDir))
            {
                Debug.LogWarning("[Humo] No existe " + SourceDir + ". Corre Tools/VfxGraphGen/build_sabana.py primero.");
                return;
            }
            var imported = new System.Collections.Generic.List<string>();
            foreach (string path in Directory.GetFiles(SourceDir, "*.json"))
            {
                Mesh mesh = Import(path);
                imported.Add(AssetDatabase.GetAssetPath(mesh));
                Debug.Log("[Humo] Malla importada: " + mesh.name + " (" + mesh.vertexCount + " vértices)", mesh);
            }
            AssetDatabase.SaveAssets();
            // recargar desde disco: si cambió el formato de vértice (canales nuevos o quitados), la malla que quedó en memoria
            // puede no dibujarse con los shaders que leen esos canales hasta recargarla
            foreach (string assetPath in imported)
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        public static Mesh Import(string jsonPath)
        {
            MeshData data = JsonUtility.FromJson<MeshData>(File.ReadAllText(jsonPath));
            int count = data.vertices.Length / 3;
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var uv0 = new Vector4[count];
            int uv0Size = data.uv0.Length / count;   // 4 = (s, v, desvío del v de la textura, flujo); 2 = (s, v) con desvío 0 y flujo 1
            var uv1 = new Vector3[count];
            int uv1Size = data.uv1.Length / count;   // 3 = (t, ancho, v de la sábana); 2 en mallas viejas
            var uv2 = new Vector4[count];
            int uv2Size = data.uv2.Length / count;   // 4 en los tubos (dirección + posición en pantalla), 2 en el resto
            var uv3 = new Vector2[count];
            bool hasColors = data.colors != null && data.colors.Length == 4 * count;
            var colors = hasColors ? new Color[count] : null;
            for (int i = 0; i < count; i++)
            {
                vertices[i] = new Vector3(data.vertices[3 * i], data.vertices[3 * i + 1], data.vertices[3 * i + 2]);
                normals[i] = data.normals != null && data.normals.Length == data.vertices.Length
                    ? new Vector3(data.normals[3 * i], data.normals[3 * i + 1], data.normals[3 * i + 2])
                    : Vector3.back;   // la tela mira a la cámara
                uv0[i] = uv0Size >= 4
                    ? new Vector4(data.uv0[4 * i], data.uv0[4 * i + 1], data.uv0[4 * i + 2], data.uv0[4 * i + 3])
                    : new Vector4(data.uv0[2 * i], data.uv0[2 * i + 1], 0f, 1f);
                uv1[i] = new Vector3(data.uv1[uv1Size * i], data.uv1[uv1Size * i + 1], uv1Size > 2 ? data.uv1[uv1Size * i + 2] : uv0[i].y);
                uv2[i] = uv2Size >= 4
                    ? new Vector4(data.uv2[4 * i], data.uv2[4 * i + 1], data.uv2[4 * i + 2], data.uv2[4 * i + 3])
                    : new Vector4(data.uv2[2 * i], data.uv2[2 * i + 1], 0f, 0f);
                uv3[i] = new Vector2(data.uv3[2 * i], data.uv3[2 * i + 1]);
                if (hasColors) colors[i] = new Color(data.colors[4 * i], data.colors[4 * i + 1], data.colors[4 * i + 2], data.colors[4 * i + 3]);
            }

            Directory.CreateDirectory(TargetDir);
            string assetPath = TargetDir + "/" + data.name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            bool create = mesh == null;
            if (create) mesh = new Mesh();
            else mesh.Clear(false);   // sin conservar el formato de vértice: no quedan canales de una importación anterior
            mesh.name = data.name;
            mesh.indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetUVs(2, uv2);
            mesh.SetUVs(3, uv3);
            if (hasColors) mesh.SetColors(colors);
            mesh.SetTriangles(data.triangles, 0);
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(BoundsPadding);
            mesh.bounds = bounds;
            if (create) AssetDatabase.CreateAsset(mesh, assetPath);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
