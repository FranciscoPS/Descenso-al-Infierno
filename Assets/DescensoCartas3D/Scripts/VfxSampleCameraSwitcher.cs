using UnityEngine;

namespace DescensoCartas3D
{
    /// <summary>
    /// Escena VFX_Sample: una sola vista en el Display 1 y las teclas 1-9 (fila de números o teclado numérico) eligen qué
    /// estación se mira. Todas las cámaras de estación dibujan en el Display 1; solo la elegida queda encendida.
    /// H muestra u oculta la ayuda en pantalla.
    /// </summary>
    public class VfxSampleCameraSwitcher : MonoBehaviour
    {
        [System.Serializable]
        public struct Estacion
        {
            public string nombre;
            public Camera camara;
        }

        [Tooltip("En orden de tecla: el primero es el 1, el segundo el 2...")]
        [SerializeField] private Estacion[] estaciones = new Estacion[0];
        [Tooltip("Estación que se ve al empezar (0 = tecla 1).")]
        [SerializeField] private int inicial;
        [SerializeField] private bool mostrarAyuda = true;

        private int actual = -1;
        private GUIStyle estilo;

        private void Start()
        {
            Elegir(inicial);
        }

        private void Update()
        {
            for (int i = 0; i < estaciones.Length && i < 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                    Elegir(i);
            }
            if (Input.GetKeyDown(KeyCode.H))
                mostrarAyuda = !mostrarAyuda;
        }

        public void Elegir(int indice)
        {
            if (indice < 0 || indice >= estaciones.Length)
                return;
            actual = indice;
            for (int i = 0; i < estaciones.Length; i++)
            {
                Camera cam = estaciones[i].camara;
                if (cam == null)
                    continue;
                cam.targetDisplay = 0;
                cam.enabled = i == indice;
            }
        }

        private void OnGUI()
        {
            if (!mostrarAyuda || actual < 0)
                return;
            if (estilo == null)
                estilo = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true };
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < estaciones.Length; i++)
            {
                string item = (i + 1) + " " + estaciones[i].nombre;
                sb.Append(i == actual ? "<b><color=#FFE08A>" + item + "</color></b>" : item);
                sb.Append("    ");
            }
            sb.Append("H oculta");
            var rect = new Rect(12, Screen.height - 30, Screen.width - 24, 24);
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "<.*?>", ""), estilo);
            GUI.color = Color.white;
            GUI.Label(rect, sb.ToString(), estilo);
        }
    }
}
