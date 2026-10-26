using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Convierte las mallas de humo que genera Tools/VfxGraphGen (sabana_mesh.py → out/*.json) en assets de malla.
    /// El JSON trae cuatro juegos de UV que lee SG_SabanaHumo: uv0 = (s, v) a lo largo y a lo ancho de las hebras,
    /// uv1 = (t de la fuente a la punta, ancho), uv2 = dirección transversal, uv3 = (distancia a la punta, distancia a la fuente).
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
            public float[] uv0;
            public float[] uv1;
            public float[] uv2;
            public float[] uv3;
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
            foreach (string path in Directory.GetFiles(SourceDir, "*.json"))
            {
                Mesh mesh = Import(path);
                Debug.Log("[Humo] Malla importada: " + mesh.name + " (" + mesh.vertexCount + " vértices)", mesh);
            }
            AssetDatabase.SaveAssets();
        }

        public static Mesh Import(string jsonPath)
        {
            MeshData data = JsonUtility.FromJson<MeshData>(File.ReadAllText(jsonPath));
            int count = data.vertices.Length / 3;
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var uv0 = new Vector2[count];
            var uv1 = new Vector2[count];
            var uv2 = new Vector2[count];
            var uv3 = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                vertices[i] = new Vector3(data.vertices[3 * i], data.vertices[3 * i + 1], data.vertices[3 * i + 2]);
                normals[i] = Vector3.back;   // la tela mira a la cámara
                uv0[i] = new Vector2(data.uv0[2 * i], data.uv0[2 * i + 1]);
                uv1[i] = new Vector2(data.uv1[2 * i], data.uv1[2 * i + 1]);
                uv2[i] = new Vector2(data.uv2[2 * i], data.uv2[2 * i + 1]);
                uv3[i] = new Vector2(data.uv3[2 * i], data.uv3[2 * i + 1]);
            }

            Directory.CreateDirectory(TargetDir);
            string assetPath = TargetDir + "/" + data.name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            bool create = mesh == null;
            if (create) mesh = new Mesh();
            else mesh.Clear();
            mesh.name = data.name;
            mesh.indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetUVs(2, uv2);
            mesh.SetUVs(3, uv3);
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
