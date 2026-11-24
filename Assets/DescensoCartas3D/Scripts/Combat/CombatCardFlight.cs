using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// A copy of a board card that flies between its place on the table and a rectangle of the interface, turning on
    /// its own vertical axis on the way: the hero the player opens travels to the big card of the detail panel, and back
    /// to the table when the panel is closed. Only the card's look is copied (its model and its illustration, with the
    /// glow they had), never scripts, colliders or the plate. The card on the table is hidden while its copy flies and
    /// shown again when the copy is gone. At the front the card faces the camera squarely and fits inside the rectangle,
    /// so the panel's own card can take its place; that rectangle is the one drawn in the panel prefab, so moving it
    /// there moves where the card lands. Timing, turns and arc come from whoever launches it (values on
    /// <see cref="CombatActionMenuUI"/> in the scene).
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class CombatCardFlight : MonoBehaviour
    {
        private static readonly Vector3[] Corners = new Vector3[4];

        private Card3D _card;
        private Camera _camera;
        private RectTransform _landing;
        private bool _toScreen;
        private float _duration;
        private int _turns;
        private float _arc;
        private float _startedAt;

        private Vector3 _boardPosition;
        private Quaternion _boardRotation;
        private Vector3 _boardScale;
        // In the card's own space: the side the illustration faces, the illustration's up and right, the middle of what
        // is drawn and its width (along right) and height (along up).
        private Vector3 _faceLocal;
        private Vector3 _upLocal;
        private Vector3 _rightLocal;
        private Vector3 _centerLocal;
        private Vector2 _sizeLocal;

        private readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
        private readonly List<Canvas> _hiddenCanvases = new List<Canvas>();

        /// <summary>The card on the table this copy stands for.</summary>
        public Card3D Card => _card;

        /// <summary>True once the copy is where it was going (at the front it then stays there, following the camera).</summary>
        public bool Arrived => Time.unscaledTime - _startedAt >= _duration;

        /// <summary>
        /// Starts a flight from the card's place to <paramref name="landing"/> (<paramref name="toScreen"/>) or from
        /// <paramref name="landing"/> back to the card's place. Returns null when it cannot fly (no camera, an
        /// orthographic one, or nothing to copy); the card is then left as it was.
        /// </summary>
        public static CombatCardFlight Launch(Card3D card, Camera camera, RectTransform landing, bool toScreen, float seconds, int turns, float arc)
        {
            if (card == null || camera == null || landing == null || camera.orthographic) return null;
            var root = new GameObject("CartaEnVuelo");
            var flight = root.AddComponent<CombatCardFlight>();
            if (flight.Build(card, camera, landing, toScreen, seconds, turns, arc)) return flight;
            Destroy(root);
            return null;
        }

        /// <summary>Ends the flight wherever it is: the copy goes away and the card on the table shows again.</summary>
        public void Finish()
        {
            Restore();
            if (this != null) Destroy(gameObject);
        }

        private bool Build(Card3D card, Camera camera, RectTransform landing, bool toScreen, float seconds, int turns, float arc)
        {
            _card = card;
            _camera = camera;
            _landing = landing;
            _toScreen = toScreen;
            _duration = Mathf.Max(0.01f, seconds);
            _turns = Mathf.Max(0, turns);
            _arc = Mathf.Max(0f, arc);
            _startedAt = Time.unscaledTime;

            Transform cardRoot = card.transform;
            _boardPosition = cardRoot.position;
            _boardRotation = cardRoot.rotation;
            _boardScale = cardRoot.lossyScale;
            transform.SetPositionAndRotation(_boardPosition, _boardRotation);
            transform.localScale = _boardScale;
            gameObject.layer = card.gameObject.layer;

            for (int i = 0; i < cardRoot.childCount; i++)
            {
                Transform child = cardRoot.GetChild(i);
                if (!IsLook(child)) continue;
                GameObject copy = Instantiate(child.gameObject, transform, false);
                copy.name = child.name;
                foreach (Collider collider in copy.GetComponentsInChildren<Collider>(true)) Destroy(collider);
                CopyLook(child, copy.transform);
            }

            if (transform.childCount == 0 || !Measure()) return false;
            Hide(cardRoot);
            Step();
            return true;
        }

        /// <summary>What draws the card itself: meshes and sprites, without interface, scripts or particles.</summary>
        private static bool IsLook(Transform child)
        {
            if (!child.gameObject.activeInHierarchy) return false;
            if (child.GetComponentInChildren<Canvas>(true) != null) return false;
            if (child.GetComponentInChildren<MonoBehaviour>(true) != null) return false;
            if (child.GetComponentInChildren<ParticleSystem>(true) != null) return false;
            return child.GetComponentInChildren<MeshRenderer>() != null || child.GetComponentInChildren<SpriteRenderer>() != null;
        }

        /// <summary>The glow the card had on the table (property blocks are not copied with the object).</summary>
        private static void CopyLook(Transform original, Transform copy)
        {
            Renderer[] from = original.GetComponentsInChildren<Renderer>(true);
            Renderer[] to = copy.GetComponentsInChildren<Renderer>(true);
            if (from.Length != to.Length) return;
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < to.Length; i++)
            {
                to[i].forceRenderingOff = false;
                if (!from[i].HasPropertyBlock()) continue;
                from[i].GetPropertyBlock(block);
                to[i].SetPropertyBlock(block);
            }
        }

        /// <summary>The card's extent and orientation in its own space, from what the copy draws.</summary>
        private bool Measure()
        {
            bool any = false;
            var bounds = new Bounds();
            SpriteRenderer illustration = null;
            foreach (Renderer drawn in GetComponentsInChildren<Renderer>())
            {
                Bounds local;
                if (drawn is SpriteRenderer sprite && sprite.sprite != null)
                {
                    local = sprite.sprite.bounds;
                    if (illustration == null) illustration = sprite;
                }
                else if (drawn.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
                {
                    local = filter.sharedMesh.bounds;
                }
                else
                {
                    continue;
                }

                Vector3 min = local.min;
                Vector3 max = local.max;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3((corner & 1) == 0 ? min.x : max.x, (corner & 2) == 0 ? min.y : max.y, (corner & 4) == 0 ? min.z : max.z);
                    Vector3 inCard = transform.InverseTransformPoint(drawn.transform.TransformPoint(point));
                    if (!any) bounds = new Bounds(inCard, Vector3.zero);
                    else bounds.Encapsulate(inCard);
                    any = true;
                }
            }
            if (!any) return false;

            if (illustration != null)
            {
                // A sprite is seen the right way round from the side its forward points away from.
                _faceLocal = transform.InverseTransformDirection(-illustration.transform.forward).normalized;
                _upLocal = transform.InverseTransformDirection(illustration.transform.up).normalized;
            }
            else
            {
                // No illustration: the thinnest side faces the camera, the longest one is up.
                Vector3 size = bounds.size;
                Vector3 thin = size.x <= size.y && size.x <= size.z ? Vector3.right : size.y <= size.z ? Vector3.up : Vector3.forward;
                Vector3 towardCamera = transform.InverseTransformDirection(-_camera.transform.forward);
                _faceLocal = Vector3.Dot(thin, towardCamera) >= 0f ? thin : -thin;
                Vector3 longest = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
                if (longest == thin) longest = thin == Vector3.up ? Vector3.forward : Vector3.up;
                Vector3 screenUp = transform.InverseTransformDirection(_camera.transform.up);
                _upLocal = Vector3.Dot(longest, screenUp) >= 0f ? longest : -longest;
            }

            _rightLocal = Vector3.Cross(_upLocal, _faceLocal).normalized;
            _centerLocal = bounds.center;
            Vector3 extents = bounds.extents;
            _sizeLocal = new Vector2(Extent(extents, _rightLocal), Extent(extents, _upLocal));
            return _sizeLocal.x > 0f && _sizeLocal.y > 0f;
        }

        private static float Extent(Vector3 extents, Vector3 axis)
            => 2f * (Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y + Mathf.Abs(axis.z) * extents.z);

        private void Hide(Transform cardRoot)
        {
            foreach (Renderer drawn in cardRoot.GetComponentsInChildren<Renderer>())
            {
                if (drawn.forceRenderingOff) continue;
                drawn.forceRenderingOff = true;
                _hiddenRenderers.Add(drawn);
            }
            foreach (Canvas plate in cardRoot.GetComponentsInChildren<Canvas>())
            {
                if (!plate.enabled) continue;
                plate.enabled = false;
                _hiddenCanvases.Add(plate);
            }
        }

        private void Restore()
        {
            for (int i = 0; i < _hiddenRenderers.Count; i++)
                if (_hiddenRenderers[i] != null) _hiddenRenderers[i].forceRenderingOff = false;
            _hiddenRenderers.Clear();
            for (int i = 0; i < _hiddenCanvases.Count; i++)
                if (_hiddenCanvases[i] != null) _hiddenCanvases[i].enabled = true;
            _hiddenCanvases.Clear();
        }

        private void OnDestroy() => Restore();

        private void LateUpdate()
        {
            if (_camera == null)
            {
                Finish();
                return;
            }
            Step();
        }

        private void Step()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - _startedAt) / _duration);
            // Towards the screen it leaves the table quickly and settles in front; back home it eases out and in.
            float eased = _toScreen ? 1f - Cube(1f - t) : (t < 0.5f ? 4f * t * t * t : 1f - Cube(-2f * t + 2f) * 0.5f);
            float front = _toScreen ? eased : 1f - eased;

            Vector3 boardCenter = _boardPosition + _boardRotation * Vector3.Scale(_boardScale, _centerLocal);
            if (!TryFrontPose(out Vector3 frontCenter, out Quaternion frontRotation, out Vector3 frontScale))
            {
                frontCenter = boardCenter;
                frontRotation = _boardRotation;
                frontScale = _boardScale;
            }

            // The middle of the card travels in a straight line on screen (bowed up by the arc) and grows evenly: its
            // screen point and the inverse of its depth go linearly, so it never leaves the view and does not swell at
            // the last moment. The card turns around that middle.
            Vector3 boardScreen = _camera.WorldToScreenPoint(boardCenter);
            Vector3 frontScreen = _camera.WorldToScreenPoint(frontCenter);
            Vector3 center = frontCenter;
            if (boardScreen.z > 0.01f && frontScreen.z > 0.01f)
            {
                Vector2 onScreen = Vector2.LerpUnclamped(boardScreen, frontScreen, front)
                                   + Vector2.up * (Mathf.Sin(front * Mathf.PI) * _arc * _camera.pixelHeight);
                float depth = 1f / Mathf.LerpUnclamped(1f / boardScreen.z, 1f / frontScreen.z, front);
                center = _camera.ScreenToWorldPoint(new Vector3(onScreen.x, onScreen.y, depth));
            }
            else
            {
                center = Vector3.LerpUnclamped(boardCenter, frontCenter, front);
            }
            // Whole turns on its own vertical axis, unwinding as it arrives: it leaves and lands face up.
            Quaternion rotation = Quaternion.SlerpUnclamped(_boardRotation, frontRotation, front)
                                  * Quaternion.AngleAxis(360f * _turns * (1f - front), _upLocal);
            Vector3 scale = Vector3.LerpUnclamped(_boardScale, frontScale, front);
            transform.SetPositionAndRotation(center - rotation * Vector3.Scale(scale, _centerLocal), rotation);
            transform.localScale = scale;
        }

        private static float Cube(float value) => value * value * value;

        /// <summary>
        /// Where the card stands at the front: square to the camera, illustration upright, as large as fits inside the
        /// landing rectangle and centred on it (<paramref name="center"/> is where its middle goes). Kept a little beyond
        /// the near plane by growing it and moving it back.
        /// </summary>
        private bool TryFrontPose(out Vector3 center, out Quaternion rotation, out Vector3 scale)
        {
            center = default;
            rotation = default;
            scale = default;
            if (_landing == null) return false;

            Canvas canvas = _landing.GetComponentInParent<Canvas>();
            Canvas root = canvas != null ? canvas.rootCanvas : null;
            Camera uiCamera = root == null || root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            _landing.GetWorldCorners(Corners);
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector2 point = RectTransformUtility.WorldToScreenPoint(uiCamera, Corners[i]);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            Vector2 size = max - min;
            if (size.x < 1f || size.y < 1f) return false;

            float pixelsPerUnitAtDepthOne = _camera.pixelHeight / (2f * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad));
            float width = Vector3.Scale(_rightLocal * _sizeLocal.x, _boardScale).magnitude;
            float height = Vector3.Scale(_upLocal * _sizeLocal.y, _boardScale).magnitude;
            float depth = Mathf.Max(width * pixelsPerUnitAtDepthOne / size.x, height * pixelsPerUnitAtDepthOne / size.y);
            float grow = 1f;
            float nearest = _camera.nearClipPlane + Mathf.Max(width, height);
            if (depth < nearest)
            {
                grow = nearest / depth;
                depth = nearest;
            }

            Vector2 middle = (min + max) * 0.5f;
            center = _camera.ScreenToWorldPoint(new Vector3(middle.x, middle.y, depth));
            Transform view = _camera.transform;
            rotation = Quaternion.LookRotation(-view.forward, view.up) * Quaternion.Inverse(Quaternion.LookRotation(_faceLocal, _upLocal));
            scale = _boardScale * grow;
            return true;
        }
    }
}
