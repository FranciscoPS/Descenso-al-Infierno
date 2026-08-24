using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEngine;

namespace DescensoCartas3D.EditorTools
{
    public static class CombatCatalogAssetBuilder
    {
        private const string ResourcesFolder = "Assets/DescensoCartas3D/Resources";
        private const string CombatDataFolder = ResourcesFolder + "/CombatData";
        private const string AssetPath = CombatDataFolder + "/DefaultCombatCatalog.asset";

        [MenuItem("Tools/Descenso al Infierno/Crear catálogo de combate por defecto")]
        public static void BuildFromMenu()
        {
            Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static CombatCatalog Build()
        {
            EnsureFolder("Assets/DescensoCartas3D", "Resources");
            EnsureFolder(ResourcesFolder, "CombatData");

            CombatCatalog catalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>(AssetPath);
            if (catalog != null) return catalog;

            catalog = ScriptableObject.CreateInstance<CombatCatalog>();
            catalog.ConfigureDefaults();
            AssetDatabase.CreateAsset(catalog, AssetPath);
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        private static void EnsureFolder(string parent, string name)
        {
            string path = parent + "/" + name;
            if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
