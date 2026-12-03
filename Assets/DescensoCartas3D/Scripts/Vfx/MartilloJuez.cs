using UnityEngine;

namespace DescensoCartas3D.Vfx
{
    /// <summary>
    /// One of the Judge's gavels (DAI-28). It appears on the centre of a slot, tilts up, waits and drops on it at once; every
    /// slot that breaks has its own. It has no clock: the combat presentation asks for its pose at each instant
    /// (<see cref="Posar"/>), so the tile breaks and the camera shakes in the very frame the gavel lands. How long each part
    /// lasts comes from the combat pacing; the pieces, the tilt and the rebound are edited in the prefab, whose origin is the
    /// centre of the slot, with the striking face on it and the handle along +X.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MartilloJuez : MonoBehaviour
    {
        /// <summary>How long each part of a blow lasts, in seconds.</summary>
        public struct Ritmo
        {
            public float Aparece, Sube, Espera, Cae, Reposa, Sale;
            /// <summary>From the moment it starts to appear until it hits the slot.</summary>
            public float Golpe => Aparece + Sube + Espera + Cae;
            /// <summary>From the moment it starts to appear until it is gone.</summary>
            public float Total => Golpe + Reposa + Sale;
        }

        /// <summary>Where the gavel is at one instant of its blow.</summary>
        public struct Pose
        {
            /// <summary>Degrees the head is tilted up. 0: its face is flat on the slot.</summary>
            public float Angulo;
            /// <summary>Metres the whole gavel is above the slot.</summary>
            public float Alto;
            /// <summary>Its size, 1 being its own. 0: it is not there.</summary>
            public float Tamano;
        }

        [Header("Piezas del prefab")]
        [Tooltip("Todo el mazo. Crece y se encoge desde el centro de la casilla, que es el origen del prefab.")]
        [SerializeField] private Transform cuerpo;
        [Tooltip("La punta del mango. El mazo gira aquí, como en la mano de quien lo golpea.")]
        [SerializeField] private Transform pivote;
        [Tooltip("La sombra sobre la casilla: dice dónde va a caer. Se quita con el golpe.")]
        [SerializeField] private Transform sombra;

        [Header("Gesto")]
        [Tooltip("Metros sobre el origen de la casilla a los que pega la cara del mazo (lo alto de la losa).")]
        [SerializeField, Min(0f)] private float alturaGolpe = 0.03f;
        [Tooltip("Grados que se inclina hacia arriba.")]
        [SerializeField, Range(10f, 85f)] private float inclinacion = 56f;
        [Tooltip("Metros que además se levanta mientras se inclina.")]
        [SerializeField, Min(0f)] private float alzado = 0.2f;
        [Tooltip("Grados que todavía se echa atrás, muy despacio, mientras espera arriba.")]
        [SerializeField, Min(0f)] private float tension = 4f;
        [Tooltip("Grados que rebota después del golpe. Nunca se mete en la casilla.")]
        [SerializeField, Min(0f)] private float rebote = 7f;
        [Tooltip("Cuánto se pasa de su tamaño al aparecer (0,1 = un 10 %).")]
        [SerializeField, Range(0f, 0.4f)] private float brinco = 0.1f;
        [Tooltip("Cuántos grados puede girar el mango hacia el Juez desde la horizontal de la cámara. De lado se lee como un mazo; de punta, como un barril.")]
        [SerializeField, Range(0f, 90f)] private float giroMaximo = 20f;

        /// <summary>The pose <paramref name="t"/> seconds after it starts to appear.</summary>
        public Pose En(float t, Ritmo ritmo)
        {
            var pose = new Pose { Tamano = 1f };
            if (t < ritmo.Aparece)
            {
                // Grows past its size and settles back.
                float k = Mathf.Clamp01(t / ritmo.Aparece);
                pose.Tamano = k < 0.6f
                    ? (1f + brinco) * Mathf.Sin(k / 0.6f * Mathf.PI * 0.5f)
                    : Mathf.SmoothStep(1f + brinco, 1f, (k - 0.6f) / 0.4f);
                return pose;
            }
            t -= ritmo.Aparece;
            if (t < ritmo.Sube)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / ritmo.Sube);
                pose.Angulo = inclinacion * k;
                pose.Alto = alzado * k;
                return pose;
            }
            t -= ritmo.Sube;
            if (t < ritmo.Espera)
            {
                pose.Angulo = inclinacion + tension * t / ritmo.Espera;
                pose.Alto = alzado;
                return pose;
            }
            t -= ritmo.Espera;
            if (t < ritmo.Cae)
            {
                // Slow for an instant and then all at once.
                float k = t / ritmo.Cae;
                k = 1f - k * k * k;
                pose.Angulo = (inclinacion + tension) * k;
                pose.Alto = alzado * k;
                return pose;
            }
            t -= ritmo.Cae;
            if (t < ritmo.Reposa)
            {
                // One short rebound in the first half of the rest; the second half it lies still on the broken tile.
                float k = Mathf.Clamp01(2f * t / ritmo.Reposa);
                pose.Angulo = rebote * 4f * k * (1f - k);
                return pose;
            }
            t -= ritmo.Reposa;
            float gone = ritmo.Sale > 0f ? Mathf.Clamp01(t / ritmo.Sale) : 1f;
            pose.Tamano = 1f - gone * gone;
            return pose;
        }

        /// <summary>Puts the gavel over <paramref name="casilla"/> as it is <paramref name="t"/> seconds after it starts to appear.</summary>
        public void Posar(Vector3 casilla, float t, Ritmo ritmo)
        {
            transform.position = casilla + Vector3.up * alturaGolpe;
            Pose pose = En(t, ritmo);
            cuerpo.localPosition = Vector3.up * pose.Alto;
            cuerpo.localScale = Vector3.one * pose.Tamano;
            pivote.localRotation = Quaternion.Euler(0f, 0f, -pose.Angulo);
            if (sombra != null) sombra.localScale = Vector3.one * (t < ritmo.Golpe ? pose.Tamano : 0f);
        }

        /// <summary>
        /// How to turn a gavel over <paramref name="casilla"/>: the handle goes to the Judge's side, almost across the screen
        /// (<paramref name="derecha"/> is the camera's right), so it always reads as a gavel seen from its side.
        /// </summary>
        public Quaternion Giro(Vector3 casilla, Vector3 juez, Vector3 derecha)
        {
            Vector3 lado = EnLaMesa(derecha, Vector3.right);
            Vector3 alJuez = juez - casilla;
            alJuez.y = 0f;
            // A slot in the Judge's own column has no side of its own: to the right.
            if (Vector3.Dot(alJuez, lado) < -0.05f) lado = -lado;
            float grados = alJuez.sqrMagnitude > 1e-4f ? Mathf.Clamp(Vector3.SignedAngle(lado, alJuez, Vector3.up), -giroMaximo, giroMaximo) : 0f;
            Vector3 mango = Quaternion.AngleAxis(grados, Vector3.up) * lado;
            return Quaternion.Euler(0f, -Mathf.Atan2(mango.z, mango.x) * Mathf.Rad2Deg, 0f);
        }

        /// <summary>
        /// The order of the blows, as a comparison of two slots: from the edges of the board towards the Judge's column. The
        /// handles point to him, so each gavel is gone before its neighbour on that side comes down. Within a column the slot
        /// nearer to the camera goes first: a gavel still up there would hide the blow on the slot behind it.
        /// </summary>
        public static int DeFueraADentro(Vector3 a, Vector3 b, Vector3 juez, Vector3 derecha)
        {
            Vector3 lado = EnLaMesa(derecha, Vector3.right);
            // In centimetres: two slots of mirrored columns are as far from the Judge, whatever the rounding says.
            int columnaA = Mathf.RoundToInt(Vector3.Dot(a - juez, lado) * 100f), columnaB = Mathf.RoundToInt(Vector3.Dot(b - juez, lado) * 100f);
            int orden = Mathf.Abs(columnaB).CompareTo(Mathf.Abs(columnaA));
            if (orden == 0) orden = columnaA.CompareTo(columnaB);
            return orden != 0 ? orden : Vector3.Dot(a - b, Vector3.Cross(lado, Vector3.up)).CompareTo(0f);
        }

        private static Vector3 EnLaMesa(Vector3 direccion, Vector3 siNoHay)
        {
            direccion.y = 0f;
            return direccion.sqrMagnitude > 1e-6f ? direccion.normalized : siNoHay;
        }
    }
}
