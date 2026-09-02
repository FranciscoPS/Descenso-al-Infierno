using UnityEngine;

namespace DescensoCartas3D
{
    internal static class BoardPointerHitService
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[32];

        private static int _cachedFrame = -1;
        private static int _cachedCameraId;
        private static Vector2 _cachedPointerPosition;
        private static float _cachedDistance;
        private static int _cachedMask;
        private static Card3D _cachedCard;
        private static BoardSlot _cachedSlot;

        public static void Reset()
        {
            _cachedFrame = -1;
            _cachedCameraId = 0;
            _cachedPointerPosition = default;
            _cachedDistance = 0f;
            _cachedMask = 0;
            _cachedCard = null;
            _cachedSlot = null;
        }

        public static void Invalidate()
        {
            _cachedFrame = -1;
        }

        public static void Query(
            Camera camera,
            Vector2 pointerPosition,
            float maxDistance,
            int layerMask,
            out Card3D card,
            out BoardSlot slot)
        {
            int frame = Time.frameCount;
            int cameraId = camera != null ? camera.GetInstanceID() : 0;
            if (_cachedFrame == frame
                && _cachedCameraId == cameraId
                && _cachedPointerPosition == pointerPosition
                && Mathf.Approximately(_cachedDistance, maxDistance)
                && _cachedMask == layerMask)
            {
                card = _cachedCard;
                slot = _cachedSlot;
                return;
            }

            _cachedFrame = frame;
            _cachedCameraId = cameraId;
            _cachedPointerPosition = pointerPosition;
            _cachedDistance = maxDistance;
            _cachedMask = layerMask;
            _cachedCard = null;
            _cachedSlot = null;

            if (camera != null)
            {
                Ray ray = camera.ScreenPointToRay(pointerPosition);
                PhysicsQuerySync.BeforeQuery();
                int hitCount = Physics.RaycastNonAlloc(
                    ray,
                    Hits,
                    maxDistance,
                    layerMask,
                    QueryTriggerInteraction.Ignore);
                RuntimePerformanceCounters.RecordRaycast(hitCount);
                float closestDistance = float.PositiveInfinity;

                for (int i = 0; i < hitCount; i++)
                {
                    RaycastHit hit = Hits[i];
                    Card3D hitCard = hit.collider.GetComponentInParent<Card3D>();
                    BoardSlot hitSlot = hitCard != null
                        ? hitCard.Slot
                        : hit.collider.GetComponentInParent<BoardSlot>();
                    if (hitCard == null && hitSlot == null || hit.distance >= closestDistance) continue;

                    closestDistance = hit.distance;
                    _cachedCard = hitCard;
                    _cachedSlot = hitSlot;
                }
            }

            card = _cachedCard;
            slot = _cachedSlot;
        }
    }
}
