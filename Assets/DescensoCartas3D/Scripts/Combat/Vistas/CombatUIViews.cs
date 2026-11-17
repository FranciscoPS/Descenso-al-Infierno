using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Where the combat UI comes from. Every panel is a prefab under Resources/UI whose root carries a
    /// "vista" component with the references to its parts: position, size, fonts, colours and sprites are
    /// edited in that prefab (or in its instance under the CombatUI canvas of the scene) and the code only
    /// writes values into it. Nothing here builds or restyles a panel.
    /// </summary>
    public static class CombatUIViews
    {
        public const string ResourceFolder = "UI/";

        /// <summary>
        /// The single instance of a panel: the one already placed under <paramref name="parent"/> (the scene keeps
        /// an instance of each prefab so the HUD can be laid out by hand), or a new instance of the Resources prefab.
        /// </summary>
        public static T Resolve<T>(Transform parent, string prefabName) where T : Component
        {
            if (parent != null)
            {
                T existing = parent.GetComponentInChildren<T>(true);
                if (existing != null) return existing;
            }
            return Spawn<T>(parent, prefabName);
        }

        /// <summary>A new instance of a Resources/UI prefab (cards, floating values).</summary>
        public static T Spawn<T>(Transform parent, string prefabName) where T : Component
        {
            T prefab = Resources.Load<T>(ResourceFolder + prefabName);
            if (prefab == null)
            {
                Debug.LogError($"[UI] Falta el prefab Resources/{ResourceFolder}{prefabName} ({typeof(T).Name}). " +
                               "Ejecuta Tools/Descenso al Infierno/UI/Crear prefabs de UI que falten.");
                return null;
            }
            T instance = Object.Instantiate(prefab, parent, false);
            instance.name = prefabName;
            return instance;
        }

        /// <summary>Clone of a template that lives (inactive) inside a panel prefab.</summary>
        public static T Clone<T>(T template, string name) where T : Component
        {
            if (template == null) return null;
            T instance = Object.Instantiate(template, template.transform.parent, false);
            instance.name = name;
            instance.gameObject.SetActive(true);
            return instance;
        }
    }
}
