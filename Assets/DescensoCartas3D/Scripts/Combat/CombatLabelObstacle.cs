using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Marks a HUD element the floating combat values must not cover (READY, the card counter, the pause button,
    /// the combat log...). Add it to any element in the scene or in a prefab: <see cref="CombatFeedbackVfx"/> keeps
    /// the values off every active one.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class CombatLabelObstacle : MonoBehaviour
    {
        private static readonly List<RectTransform> ActiveList = new List<RectTransform>();

        /// <summary>The marked elements that are active right now.</summary>
        public static IReadOnlyList<RectTransform> Active => ActiveList;

        private void OnEnable() => ActiveList.Add((RectTransform)transform);

        private void OnDisable() => ActiveList.Remove((RectTransform)transform);
    }
}
