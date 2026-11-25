using DescensoCartas3D.Vfx;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Las cadenas del Juez sobre el botón Mover del detalle mientras el héroe está encadenado: el mismo prefab que
    /// encadena su carta en la mesa (<see cref="VfxCadenas"/>), dibujado en vivo por una cámara propia en una textura que
    /// esta imagen muestra encima del botón. Al abrir el detalle las cadenas se atan; mientras sigue abierto, el candado se
    /// mece y la cerradura late. La imagen cubre el botón y un margen alrededor, donde se clavan las estacas.
    /// El tamaño y la resolución se editan aquí; el aspecto de las cadenas, en su prefab.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RawImage))]
    public sealed class CombatCadenasBotonView : MonoBehaviour
    {
        [Tooltip("Las cadenas que se dibujan (Vol_Cadenas). Vacío = las del candado del catálogo de efectos.")]
        public VfxCadenas cadenas;
        [Tooltip("El botón que se encadena: las cadenas cruzan su rectángulo de esquina a esquina.")]
        public RectTransform boton;
        [Tooltip("Alto de la textura en píxeles (el ancho sale de la proporción de la imagen).")]
        [Min(32)] public int resolucion = 220;
        [Tooltip("Alto del botón en la escena privada, en unidades de mundo: decide lo gruesos que se ven los eslabones (más alto = eslabones más finos; la carta mide 0,9).")]
        [Min(0.05f)] public float altoBotonEnMundo = 0.8f;
        [Tooltip("Grados que el candado se levanta hacia la cámara (0 = de cara, tumbado sobre el botón).")]
        [Range(0f, 80f)] public float inclinacionCandado = 0f;
        [Tooltip("Capa en la que vive la escena privada: la cámara del botón sólo dibuja esa capa.")]
        [Range(8, 31)] public int capa = 31;

        private static readonly Vector3 Lejos = new Vector3(-1000f, -500f, -1000f);
        private const string CatalogoRuta = "Vfx/CatalogoVfx";

        private RawImage _imagen;
        private RenderTexture _textura;
        private Camera _camara;
        private Transform _escena;
        private VfxCadenas _instancia;
        private bool _mostrando;

        private void Awake()
        {
            _imagen = GetComponent<RawImage>();
            _imagen.raycastTarget = false;
            if (!_mostrando) _imagen.enabled = false;
        }

        /// <summary>Encadena el botón (o lo suelta). Al pasar de suelto a encadenado, las cadenas se atan con su animación.</summary>
        public void Mostrar(bool encadenado)
        {
            if (_imagen == null) _imagen = GetComponent<RawImage>();
            if (!encadenado)
            {
                Ocultar();
                return;
            }
            if (_mostrando) return;
            if (!Preparar()) return;
            _mostrando = true;
            _camara.enabled = true;
            _imagen.texture = _textura;
            _imagen.enabled = true;
            _instancia.gameObject.SetActive(true);
            _instancia.Atar(false);
        }

        private void Ocultar()
        {
            _mostrando = false;
            if (_imagen != null) _imagen.enabled = false;
            if (_camara != null) _camara.enabled = false;
            if (_instancia != null) _instancia.gameObject.SetActive(false);
        }

        private void OnDisable() => Ocultar();

        private void OnDestroy()
        {
            if (_escena != null) Destroy(_escena.gameObject);
            if (_textura != null)
            {
                _textura.Release();
                Destroy(_textura);
            }
        }

        /// <summary>
        /// Crea (una vez) la escena privada: las cadenas medidas al botón, una cámara ortogonal que las mira desde arriba y
        /// la textura con la proporción de esta imagen. Lejos de la mesa y en su propia capa, nada más entra en la toma.
        /// </summary>
        private bool Preparar()
        {
            var rect = (RectTransform)transform;
            Vector2 tamImagen = rect.rect.size;
            Vector2 tamBoton = boton != null ? boton.rect.size : tamImagen * 0.8f;
            if (tamImagen.x < 1f || tamImagen.y < 1f || tamBoton.y < 1f) return false;

            if (_escena == null)
            {
                VfxCadenas prefab = cadenas != null ? cadenas : CadenasDelCatalogo();
                if (prefab == null) return false;
                _escena = new GameObject("Cadenas_BotonMover").transform;
                _escena.position = Lejos;
                _instancia = Instantiate(prefab, _escena, false);
                _instancia.transform.localPosition = Vector3.zero;
                _instancia.transform.localRotation = Quaternion.identity;
                Capa(_instancia.transform, capa);

                var camaraGo = new GameObject("Camara");
                camaraGo.transform.SetParent(_escena, false);
                _camara = camaraGo.AddComponent<Camera>();
                _camara.orthographic = true;
                _camara.clearFlags = CameraClearFlags.SolidColor;
                _camara.backgroundColor = new Color(0f, 0f, 0f, 0f);
                _camara.cullingMask = 1 << capa;
                _camara.nearClipPlane = 0.05f;
                _camara.farClipPlane = 4f;
                _camara.allowHDR = false;
                _camara.allowMSAA = true;
                _camara.useOcclusionCulling = false;
                _camara.enabled = false;
                // Mira hacia abajo con +Z arriba: el plano de las cadenas se ve como el botón (X a la derecha, Z arriba).
                camaraGo.transform.localPosition = Vector3.up * 2f;
                camaraGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            // Medidas en el mundo de la escena privada: el botón mide altoBotonEnMundo de alto; la imagen, lo que le toque.
            float porPixel = altoBotonEnMundo / tamBoton.y;
            Vector2 imagenMundo = tamImagen * porPixel;
            Vector2 botonMundo = tamBoton * porPixel;
            float margenLibre = Mathf.Min(imagenMundo.x - botonMundo.x, imagenMundo.y - botonMundo.y) * 0.5f;
            _instancia.tamano = botonMundo;
            _instancia.centro = Vector2.zero;
            _instancia.margen = Mathf.Max(0f, margenLibre * 0.75f);
            _instancia.alturaEstacas = 0f;
            _instancia.inclinacion = inclinacionCandado;
            // Visto desde arriba, el candado tumbado queda centrado sobre el cruce (en la mesa cuelga hacia delante).
            float largo = _instancia.largoCandado * (_instancia.candado != null ? _instancia.candado.localScale.y : 1f);
            _instancia.adelantoCandado = largo * 0.5f;
            _instancia.Rehacer();
            _camara.orthographicSize = imagenMundo.y * 0.5f;

            int alto = resolucion;
            int ancho = Mathf.Max(8, Mathf.RoundToInt(resolucion * tamImagen.x / tamImagen.y));
            if (_textura == null || _textura.width != ancho || _textura.height != alto)
            {
                if (_textura != null)
                {
                    _textura.Release();
                    Destroy(_textura);
                }
                _textura = new RenderTexture(ancho, alto, 16, RenderTextureFormat.ARGB32) { name = "Cadenas_BotonMover", antiAliasing = 4 };
                _textura.Create();
                _camara.targetTexture = _textura;
            }
            return true;
        }

        private static VfxCadenas CadenasDelCatalogo()
        {
            var catalogo = Resources.Load<VfxCatalogo>(CatalogoRuta);
            return catalogo != null && catalogo.candado != null ? catalogo.candado.GetComponent<VfxCadenas>() : null;
        }

        private static void Capa(Transform raiz, int capa)
        {
            raiz.gameObject.layer = capa;
            foreach (Transform hijo in raiz) Capa(hijo, capa);
        }
    }
}
