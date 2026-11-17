using UnityEngine;

namespace DescensoCartas3D.Entorno
{
    /// <summary>
    /// Tiende una cadena (LineRenderer con la textura de eslabones en mosaico) entre dos puntos con su combadura, y la
    /// mece al jugar. Mueve los dos extremos en la escena o cambia la combadura y la cadena se rehace al momento.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(LineRenderer))]
    public sealed class CadenaColgante : MonoBehaviour
    {
        [Tooltip("Extremo final de la cadena (el inicial es este objeto).")]
        public Transform hasta;
        [Tooltip("Cuánto cuelga el centro (unidades de mundo).")]
        public float combadura = 1.2f;
        [Range(2, 48)] public int segmentos = 18;
        [Tooltip("Vaivén lateral al jugar.")]
        public float vaiven = 0.12f;
        [Min(0.1f)] public float periodo = 5f;
        public float desfase;

        private LineRenderer _line;

        private void OnEnable() => Tender();
        private void OnValidate() => Tender();

        private void Update()
        {
            if (Application.isPlaying || transform.hasChanged || (hasta != null && hasta.hasChanged)) Tender();
        }

        public void Tender()
        {
            if (_line == null) _line = GetComponent<LineRenderer>();
            if (_line == null || hasta == null) return;
            Vector3 a = transform.position, b = hasta.position;
            Vector3 side = Vector3.Cross(b - a, Vector3.up);
            side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.right;
            float sway = Application.isPlaying ? Mathf.Sin(Time.time * (Mathf.PI * 2f / periodo) + desfase) * vaiven : 0f;
            _line.useWorldSpace = true;
            _line.positionCount = segmentos + 1;
            for (int i = 0; i <= segmentos; i++)
            {
                float t = i / (float)segmentos;
                float belly = 4f * t * (1f - t);
                _line.SetPosition(i, Vector3.Lerp(a, b, t) + Vector3.down * (combadura * belly) + side * (sway * belly));
            }
        }
    }
}
