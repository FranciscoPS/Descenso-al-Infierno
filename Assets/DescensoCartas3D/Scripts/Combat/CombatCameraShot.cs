using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// A camera shot ("plano") placed by hand: this object's position and rotation are where the
    /// game camera goes, and <see cref="FieldOfView"/> its vertical field of view. Move it in the
    /// scene (or in Carta.prefab, for the close shot of each hero) and the game uses exactly that;
    /// the inspector shows what it frames at 16:9 with the HUD bands. Nothing here runs a
    /// framing at play time: <see cref="CombatCameraDirector"/> only travels between shots.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatCameraShot : MonoBehaviour
    {
        /// <summary>Reference resolution of the HUD reserves (1600 × 900, as the rest of the UI).</summary>
        public const float ReferenceWidth = 1600f;
        public const float ReferenceHeight = 900f;
        /// <summary>Phase banner and log at the top of the screen, in reference pixels.</summary>
        public const float TopReservePx = 112f;
        /// <summary>Item hand and title card at the bottom of the screen, in reference pixels.</summary>
        public const float BottomReservePx = 220f;

        [Tooltip("Campo de visión vertical en grados (la Main Camera usa 36).")]
        [SerializeField, Range(10f, 90f)] private float fieldOfView = 36f;
        [Tooltip("Segundos que tarda la cámara en llegar a este plano desde donde esté.")]
        [SerializeField, Range(0f, 4f)] private float blendIn = 0.7f;
        [Tooltip("Color del gizmo en la Scene view.")]
        [SerializeField] private Color gizmoColor = new Color(1f, 0.78f, 0.25f, 1f);

        public float FieldOfView => fieldOfView;
        public float BlendIn => blendIn;

        /// <summary>The shot as an orbit around the point of the table at <paramref name="tableHeight"/> it looks at.</summary>
        public CameraOrbitPose ToOrbit(float tableHeight, float fallbackDistance)
            => CameraOrbitPose.FromTransform(transform.position, transform.rotation, fieldOfView, tableHeight, fallbackDistance);

        /// <summary>
        /// The shot carried by <paramref name="owner"/> (a card) as if the owner stood at
        /// <paramref name="restPosition"/> / <paramref name="restRotation"/>: hops, shakes and lunges
        /// of the card do not move the camera, only where the card rests.
        /// </summary>
        public CameraOrbitPose ToOrbitFrom(Transform owner, Vector3 restPosition, Quaternion restRotation, float tableHeight, float fallbackDistance)
        {
            if (owner == null) return ToOrbit(tableHeight, fallbackDistance);
            Quaternion inverse = Quaternion.Inverse(owner.rotation);
            Vector3 localPosition = inverse * (transform.position - owner.position);
            Quaternion localRotation = inverse * transform.rotation;
            return CameraOrbitPose.FromTransform(
                restPosition + restRotation * localPosition, restRotation * localRotation, fieldOfView, tableHeight, fallbackDistance);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 0.55f);
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(new Vector3(0f, 0f, -0.18f), new Vector3(0.36f, 0.24f, 0.36f));
            Gizmos.DrawFrustum(Vector3.zero, fieldOfView, 0.55f, 0.05f, ReferenceWidth / ReferenceHeight);
            Gizmos.matrix = Matrix4x4.identity;
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 forward = transform.forward;
            float reach = 12f;
            if (forward.y < -1e-3f) reach = Mathf.Clamp(-transform.position.y / forward.y, 0.5f, 60f);
            Gizmos.color = gizmoColor;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawFrustum(Vector3.zero, fieldOfView, reach, 0.3f, ReferenceWidth / ReferenceHeight);
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.DrawLine(transform.position, transform.position + forward * reach);
            Gizmos.DrawWireSphere(transform.position + forward * reach, 0.12f);
        }
    }
}
