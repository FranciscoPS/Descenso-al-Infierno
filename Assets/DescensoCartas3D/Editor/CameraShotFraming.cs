using System.Collections.Generic;
using DescensoCartas3D.Combat;
using UnityEngine;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Editor-only framing math for the camera shots: where a camera with a given orientation and
    /// field of view has to stand so a set of points fills the part of a 16:9 screen the HUD leaves
    /// free. The shot builder uses it to propose a first pose, which is written into the scene and
    /// edited by hand from then on; nothing calls it at play time.
    /// </summary>
    public static class CameraShotFraming
    {
        public const float Aspect = CombatCameraShot.ReferenceWidth / CombatCameraShot.ReferenceHeight;

        /// <summary>The free area between the HUD bands, in normalized device coordinates (−1..1).</summary>
        public static Rect SafeArea(float sideMargin = 0.015f)
        {
            float bottom = -1f + 2f * CombatCameraShot.BottomReservePx / CombatCameraShot.ReferenceHeight;
            float top = 1f - 2f * CombatCameraShot.TopReservePx / CombatCameraShot.ReferenceHeight;
            return Rect.MinMaxRect(-1f + 2f * sideMargin, bottom, 1f - 2f * sideMargin, top);
        }

        /// <summary>
        /// Camera position that frames <paramref name="points"/> inside <paramref name="safe"/> when
        /// looking with <paramref name="rotation"/> and vertical field of view <paramref name="fieldOfView"/>:
        /// as close as the tighter axis allows, centred in the free area.
        /// </summary>
        public static Vector3 Fit(IReadOnlyList<Vector3> points, Quaternion rotation, float fieldOfView, float aspect, Rect safe)
        {
            Vector3 forward = rotation * Vector3.forward;
            Vector3 up = rotation * Vector3.up;
            Vector3 right = rotation * Vector3.right;
            float tanV = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * aspect;
            Vector3 look = Centroid(points);
            float distance = 20f;
            for (int iteration = 0; iteration < 40; iteration++)
            {
                Vector3 position = look - forward * distance;
                Measure(points, position, forward, up, right, tanH, tanV, out float minX, out float maxX, out float minY, out float maxY);
                float scale = Mathf.Max((maxX - minX) / safe.width, (maxY - minY) / safe.height);
                distance *= Mathf.Clamp(scale, 0.25f, 4f);
                float centreX = (minX + maxX) * 0.5f;
                float centreY = (minY + maxY) * 0.5f;
                look += right * ((centreX - safe.center.x) * distance * tanH) + up * ((centreY - safe.center.y) * distance * tanV);
            }

            // Perspective makes the estimate slightly optimistic for points at different depths: back off until all fit.
            for (int guard = 0; guard < 200; guard++)
            {
                Vector3 position = look - forward * distance;
                Measure(points, position, forward, up, right, tanH, tanV, out float minX, out float maxX, out float minY, out float maxY);
                if (minX >= safe.xMin - 1e-3f && maxX <= safe.xMax + 1e-3f && minY >= safe.yMin - 1e-3f && maxY <= safe.yMax + 1e-3f) break;
                distance *= 1.005f;
            }
            return look - forward * distance;
        }

        /// <summary>Projected extents of <paramref name="points"/> in normalized device coordinates.</summary>
        public static void Measure(IReadOnlyList<Vector3> points, Vector3 position, Vector3 forward, Vector3 up, Vector3 right,
            float tanH, float tanV, out float minX, out float maxX, out float minY, out float maxY)
        {
            minX = minY = float.PositiveInfinity;
            maxX = maxY = float.NegativeInfinity;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 v = points[i] - position;
                float z = Mathf.Max(0.01f, Vector3.Dot(v, forward));
                float x = Vector3.Dot(v, right) / (z * tanH);
                float y = Vector3.Dot(v, up) / (z * tanV);
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }

        public static Vector3 Centroid(IReadOnlyList<Vector3> points)
        {
            if (points.Count == 0) return Vector3.zero;
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < points.Count; i++) sum += points[i];
            return sum / points.Count;
        }

        /// <summary>The eight corners of the renderers under <paramref name="root"/>.</summary>
        public static void AddRendererCorners(List<Vector3> points, GameObject root)
        {
            if (root == null) return;
            bool any = false;
            Bounds bounds = default;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer is ParticleSystemRenderer) continue;
                if (!any) { bounds = renderer.bounds; any = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            if (!any) return;
            for (int corner = 0; corner < 8; corner++)
                points.Add(bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f)));
        }

        /// <summary>The four corners of a slot's top face, from its body renderer or its transform.</summary>
        public static void AddSlotCorners(List<Vector3> points, BoardSlot slot, float halfSize = 0.4f)
        {
            Renderer body = slot.GetComponentInChildren<Renderer>();
            Vector3 centre = slot.transform.position;
            Vector3 extents = new Vector3(halfSize, 0f, halfSize);
            float top = centre.y;
            if (body != null)
            {
                centre = body.bounds.center;
                extents = body.bounds.extents;
                top = body.bounds.max.y;
            }
            points.Add(new Vector3(centre.x - extents.x, top, centre.z - extents.z));
            points.Add(new Vector3(centre.x + extents.x, top, centre.z - extents.z));
            points.Add(new Vector3(centre.x - extents.x, top, centre.z + extents.z));
            points.Add(new Vector3(centre.x + extents.x, top, centre.z + extents.z));
        }

        /// <summary>
        /// Corners of what a card carries above the board (its own body and the status plate),
        /// relative to the card's position, so they can be added at every slot a card may stand on.
        /// </summary>
        public static List<Vector3> CardFootprint(Transform card)
        {
            var offsets = new List<Vector3>();
            if (card == null) return offsets;
            var points = new List<Vector3>();
            AddRendererCorners(points, card.gameObject);
            var corners = new Vector3[4];
            foreach (RectTransform rect in card.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect.GetComponent<Canvas>() == null) continue;
                rect.GetWorldCorners(corners);
                points.AddRange(corners);
            }
            for (int i = 0; i < points.Count; i++) offsets.Add(points[i] - card.position);
            return offsets;
        }

        public static void AddOffsets(List<Vector3> points, Vector3 origin, List<Vector3> offsets)
        {
            for (int i = 0; i < offsets.Count; i++) points.Add(origin + offsets[i]);
        }
    }
}
