using System;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Frames the play area (every board slot plus the boss) so it fills the screen for the
    /// current aspect ratio, leaving a strip at the top for the phase banner and log and a
    /// strip at the bottom for the item hand and the title card. The camera looks down at
    /// <see cref="pitch"/> degrees with a narrow field of view, the framing used by digital
    /// card games: rows stay readable, far cards are barely smaller than near ones and the
    /// board is the largest thing on screen. Re-frames when the window aspect changes.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-60)] // pose the camera before the shake captures its base pose
    public sealed class CombatCameraRig : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private BoardManager3D board;
        [SerializeField] private Transform boss;
        [Tooltip("Inclinación de la cámara sobre la mesa. 45–60° mantiene las filas separadas y las cartas legibles.")]
        [SerializeField, Range(30f, 75f)] private float pitch = 55f;
        [Tooltip("Campo de visión vertical. Bajo = menos deformación de perspectiva, las cartas lejanas casi del mismo tamaño.")]
        [SerializeField, Range(20f, 60f)] private float fieldOfView = 36f;
        [Tooltip("Alto reservado arriba para el banner de fase y el registro, en píxeles de la UI de referencia (1600 × 900).")]
        [SerializeField, Min(0f)] private float topReserve = 112f;
        [Tooltip("Alto reservado abajo para la mano de objetos y la tarjeta de título, en píxeles de la UI de referencia (1600 × 900).")]
        [SerializeField, Min(0f)] private float bottomReserve = 220f;
        [SerializeField, Range(0f, 0.2f)] private float sideMargin = 0.015f;
        [Tooltip("Altura sobre la mesa que también debe caber (placas de nombre y vida).")]
        [SerializeField, Min(0f)] private float verticalPadding = 0.7f;
        [Tooltip("Margen alrededor de cada casilla y del jefe, en unidades de mundo.")]
        [SerializeField, Min(0f)] private float worldPadding = 0.3f;

        private int _lastWidth;
        private int _lastHeight;

        /// <summary>Raised after the camera moves so billboards can re-orient themselves.</summary>
        public static event Action CameraFramed;

        private void Start()
        {
            Frame();
        }

        private void Update()
        {
            if (Screen.width != _lastWidth || Screen.height != _lastHeight) Frame();
        }

        public void Frame()
        {
            Camera camera = targetCamera != null ? targetCamera : Camera.main;
            if (camera == null || camera.orthographic) return;
            if (!TryComputeBounds(out Bounds bounds)) return;

            CombatCameraShake shake = camera.GetComponent<CombatCameraShake>();
            if (shake != null) shake.Stop();

            Quaternion rotation = Quaternion.Euler(pitch, 0f, 0f);
            Vector3 forward = rotation * Vector3.forward;
            Vector3 up = rotation * Vector3.up;
            Vector3 right = Vector3.right;
            float tanV = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * Mathf.Max(0.1f, camera.aspect);

            // The UI canvas scales with sqrt(width/1600 · height/900) (match 0.5), so the strips
            // the HUD really occupies are converted from reference pixels for this window.
            float uiScale = Mathf.Sqrt(Mathf.Max(0.01f, Screen.width / 1600f * (Screen.height / 900f)));
            float topMargin = Mathf.Clamp(topReserve * uiScale / Mathf.Max(1f, Screen.height), 0f, 0.4f);
            float bottomMargin = Mathf.Clamp(bottomReserve * uiScale / Mathf.Max(1f, Screen.height), 0f, 0.45f);
            float ndcTop = 1f - 2f * topMargin;
            float ndcBottom = -1f + 2f * bottomMargin;
            float ndcLeft = -1f + 2f * sideMargin;
            float ndcRight = 1f - 2f * sideMargin;
            float availableWidth = Mathf.Max(0.1f, ndcRight - ndcLeft);
            float availableHeight = Mathf.Max(0.1f, ndcTop - ndcBottom);
            float targetX = (ndcLeft + ndcRight) * 0.5f;
            float targetY = (ndcTop + ndcBottom) * 0.5f;

            Vector3 look = bounds.center;
            float distance = 20f;
            for (int iteration = 0; iteration < 8; iteration++)
            {
                Vector3 position = look - forward * distance;
                float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
                float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 world = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                        (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                    Vector3 v = world - position;
                    float z = Mathf.Max(0.01f, Vector3.Dot(v, forward));
                    float x = Vector3.Dot(v, right) / (z * tanH);
                    float y = Vector3.Dot(v, up) / (z * tanV);
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
                float scale = Mathf.Max((maxX - minX) / availableWidth, (maxY - minY) / availableHeight);
                distance *= Mathf.Clamp(scale, 0.25f, 4f);
                float centreX = (minX + maxX) * 0.5f;
                float centreY = (minY + maxY) * 0.5f;
                look += right * ((centreX - targetX) * distance * tanH) + up * ((centreY - targetY) * distance * tanV);
            }

            camera.fieldOfView = fieldOfView;
            camera.transform.SetPositionAndRotation(look - forward * distance, rotation);
            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            CameraFramed?.Invoke();
        }

        private bool TryComputeBounds(out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            if (board == null) board = FindAnyObjectByType<BoardManager3D>();
            if (board != null)
            {
                for (int i = 0; i < board.Slots.Count; i++)
                {
                    BoardSlot slot = board.Slots[i];
                    if (slot == null) continue;
                    Encapsulate(ref bounds, ref any, new Bounds(slot.transform.position, new Vector3(1f, 0f, 1f) + Vector3.one * (worldPadding * 2f)));
                }
            }
            if (boss == null)
            {
                GameObject found = GameObject.Find("Jefe");
                if (found == null) found = GameObject.Find("Boss");
                if (found != null) boss = found.transform;
            }
            if (boss != null)
            {
                Renderer renderer = boss.GetComponentInChildren<Renderer>();
                Bounds bossBounds = renderer != null ? renderer.bounds : new Bounds(boss.position, new Vector3(1.6f, 0.2f, 2.2f));
                bossBounds.Expand(worldPadding * 2f);
                Encapsulate(ref bounds, ref any, bossBounds);
            }
            if (!any) return false;
            float top = Mathf.Max(bounds.max.y, verticalPadding);
            bounds.SetMinMax(new Vector3(bounds.min.x, Mathf.Min(0f, bounds.min.y), bounds.min.z), new Vector3(bounds.max.x, top, bounds.max.z));
            return true;
        }

        private static void Encapsulate(ref Bounds bounds, ref bool any, Bounds other)
        {
            if (!any)
            {
                bounds = other;
                any = true;
            }
            else bounds.Encapsulate(other);
        }
    }
}
