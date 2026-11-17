using System.IO;
using DescensoCartas3D.Arte;
using UnityEditor;
using UnityEngine;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Las texturas pintadas por código (losa, casilla, altar, sillería, roca, cadena, atlas de efectos) como PNG del
    /// proyecto. "Pintar las que falten" nunca toca una textura que ya exista: si retocas un PNG a mano, se queda.
    /// "Repintar todas" sí las sobrescribe con lo que pinta el código de Editor/Arte.
    /// </summary>
    public static class ArteGenerado
    {
        public const string Carpeta = "Assets/DescensoCartas3D/Art/Generado";

        [MenuItem("Tools/Descenso al Infierno/Arte/Pintar las texturas que falten")]
        public static void PintarFaltantes() => Pintar(false);

        [MenuItem("Tools/Descenso al Infierno/Arte/Repintar todas las texturas (sobrescribe)")]
        public static void RepintarTodas()
        {
            if (!EditorUtility.DisplayDialog("Repintar texturas", "Se sobrescriben todas las texturas de Art/Generado con lo que pinta el código. Los retoques hechos a mano sobre esos PNG se pierden.", "Repintar", "Cancelar")) return;
            Pintar(true);
        }

        public static void Pintar(bool overwrite)
        {
            int count = Catalogo.Generar(Carpeta, null, name => Debug.Log("[Arte] pintada " + name), overwrite);
            AssetDatabase.Refresh();
            foreach (Catalogo.Entrada entrada in Catalogo.Entradas()) Configurar(entrada);
            if (count > 0) Debug.Log($"[Arte] {count} texturas escritas en {Carpeta}.");
        }

        public static Texture2D Textura(string nombre)
        {
            foreach (Catalogo.Entrada entrada in Catalogo.Entradas())
                if (entrada.Nombre == nombre) return AssetDatabase.LoadAssetAtPath<Texture2D>(Ruta(entrada));
            return null;
        }

        private static string Ruta(Catalogo.Entrada entrada) => $"{Carpeta}/{entrada.Carpeta}/{entrada.Nombre}.png";

        private static void Configurar(Catalogo.Entrada entrada)
        {
            string path = Ruta(entrada);
            if (!File.Exists(path)) return;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            bool tile = entrada.Nombre == "T_Sillares" || entrada.Nombre == "T_Roca" || entrada.Nombre == "T_Ruido";
            bool data = tile || entrada.Nombre == "T_Vfx_Atlas" || entrada.Nombre == "T_Losa_Emision";
            bool changed = false;
            void Set<T>(T current, T wanted, System.Action<T> apply) where T : System.IEquatable<T>
            {
                if (current.Equals(wanted)) return;
                apply(wanted);
                changed = true;
            }
            Set((int)importer.textureType, (int)TextureImporterType.Default, v => importer.textureType = (TextureImporterType)v);
            Set(importer.sRGBTexture, !data, v => importer.sRGBTexture = v);
            Set(importer.alphaIsTransparency, false, v => importer.alphaIsTransparency = v);
            Set(importer.mipmapEnabled, true, v => importer.mipmapEnabled = v);
            Set((int)importer.textureCompression, (int)TextureImporterCompression.Uncompressed, v => importer.textureCompression = (TextureImporterCompression)v);
            Set(importer.maxTextureSize, 2048, v => importer.maxTextureSize = v);
            Set(importer.anisoLevel, entrada.Nombre == "T_Vfx_Atlas" ? 1 : 8, v => importer.anisoLevel = v);
            Set((int)importer.filterMode, (int)FilterMode.Trilinear, v => importer.filterMode = (FilterMode)v);
            if (entrada.Nombre == "T_Cadena" || entrada.Nombre == "T_Guion")
            {
                Set((int)importer.wrapModeU, (int)TextureWrapMode.Repeat, v => importer.wrapModeU = (TextureWrapMode)v);
                Set((int)importer.wrapModeV, (int)TextureWrapMode.Clamp, v => importer.wrapModeV = (TextureWrapMode)v);
            }
            else Set((int)importer.wrapMode, (int)(tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp), v => importer.wrapMode = (TextureWrapMode)v);
            if (changed) importer.SaveAndReimport();
        }
    }
}
