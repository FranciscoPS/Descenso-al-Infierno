using DescensoCartas3D.Vfx;
using UnityEngine;
using UnityEngine.Rendering;

namespace DescensoCartas3D
{
    public class BoardSlot : MonoBehaviour
    {
        public enum Highlight { Normal, Valid, Hover }

        [Header("Colores")]
        [SerializeField] private Color normalColor = new Color(0.18f, 0.19f, 0.26f);
        [SerializeField] private Color validLow = new Color(0.5f, 0.5f, 0.55f);
        [SerializeField] private Color validHigh = new Color(1f, 1f, 1f);
        [SerializeField] private Color hoverColor = new Color(0.95f, 0.85f, 0.25f);
        [SerializeField] private Color specialEffectColor = new Color(0.55f, 0.25f, 0.9f);

        [Header("Brillo (emisión fija sobre el material PBR)")]
        [Tooltip("Intensidad de emisión constante (sin animar) para que el tinte de color no se pierda bajo el material con textura.")]
        [SerializeField, Range(0f, 1.5f)] private float emissionIntensity = 0.35f;

        [Header("Halo de casillas especiales (vfx por fuera de la casilla)")]
        [Tooltip("Cuánto más grande que la casilla es el halo (múltiplo del tamaño de la casilla). Solo para el halo creado al jugar; el del prefab conserva su tamaño.")]
        [SerializeField, Min(1f)] private float auraScale = 1.5f;
        [Tooltip("Opacidad mínima y máxima del halo durante el latido. Todas las casillas especiales laten sincronizadas (mismo reloj, sin desfase).")]
        [SerializeField, Range(0f, 1f)] private float auraAlphaLow = 0.1f;
        [SerializeField, Range(0f, 1f)] private float auraAlphaHigh = 0.75f;

        [Header("Latido de las casillas especiales")]
        [Tooltip("Segundos de un latido completo (sube y baja): muy lento, solo para que se note que la casilla es especial.")]
        [SerializeField, Min(0.5f)] private float latidoSegundos = 4.5f;
        [Tooltip("Brillo de la casilla en lo más bajo y en lo más alto del latido (multiplica la emisión). Mientras se resalta para colocar una carta manda ese resaltado.")]
        [SerializeField, Min(0f)] private float latidoBrilloMin = 1f;
        [SerializeField, Min(0f)] private float latidoBrilloMax = 1.9f;
        [Tooltip("Cuánto crece el halo en lo alto del latido (1 = no crece).")]
        [SerializeField, Min(1f)] private float latidoCrecimiento = 1.08f;
        [Tooltip("Con una carta en el aire, la casilla especial conserva su color y solo late su brillo: de su color a su color por este valor (1 = no late).")]
        [SerializeField, Min(1f)] private float especialValidaBrillo = 1.25f;

        [Header("Piezas del prefab")]
        [Tooltip("Renderer de la casilla (el que recibe el color de estado). Vacío = el primero que se encuentre.")]
        [SerializeField] private Renderer cuerpo;
        [Tooltip("Halo de las casillas especiales: un hijo del prefab con su propio material. Vacío = se crea uno al jugar.")]
        [SerializeField] private Renderer halo;

        [Header("Casilla rota (DAI-28)")]
        [Tooltip("La casilla agrietada: un hijo apagado del prefab que sustituye al cuerpo cuando el fuego del Juez la rompe.")]
        [SerializeField] private GameObject rota;
        [Tooltip("Prefab del fuego que arde encima antes de que aparezca rota. Vacío = se rompe sin fuego.")]
        [SerializeField] private FuegoCasilla fuego;

        [Header("Colocación")]
        [SerializeField, Min(0f)] private float restHeight = 0.06f;

        [Header("Rejilla (valores de escena)")]
        [Tooltip("Sección a la que pertenece esta casilla. Vacío = casilla libre: existe en la escena pero se oculta al jugar.")]
        [SerializeField] private BoardSection section;
        [Tooltip("Coordenada local dentro de la sección: x a lo ancho, y en profundidad (0 = fila más cercana al jefe).")]
        [SerializeField] private Vector2Int gridPosition;

        public bool IsOccupied => Occupant != null;
        public Card3D Occupant { get; private set; }
        public Vector3 PlacePoint => transform.position + Vector3.up * restHeight;
        public Quaternion PlaceRotation => transform.rotation;
        public BoardManager3D Board { get; private set; }
        public BoardSection Section => section;
        public Vector2Int GridPosition => gridPosition;
        public bool HasGridPosition => _initialized || section != null;
        public bool HasSpecialEffect { get; private set; }
        public Color ActiveSpecialEffectColor { get; private set; }
        /// <summary>The Judge's fire broke this slot (DAI-28): no card stands here again in this combat. A rule, set at once.</summary>
        public bool IsBroken { get; private set; }
        /// <summary>The broken tile is already on screen (the fire has been shown).</summary>
        public bool LooksBroken { get; private set; }

        private Renderer _renderer;
        private MaterialPropertyBlock _propertyBlock;
        private Highlight _state;
        private bool _supportsBaseColor;
        private bool _supportsColor;
        private bool _supportsEmission;
        private bool _initialized;

        private Transform _aura;
        private Renderer _auraRenderer;
        private MaterialPropertyBlock _auraBlock;
        private bool _auraUsesTint;
        private Vector3 _auraBaseScale = Vector3.one;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
        private static Material _sharedAuraMaterial;
        private static Texture2D _sharedAuraGradient;

        private void Awake()
        {
            _renderer = cuerpo;
            Renderer[] renderers = _renderer == null ? GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i] != halo
                    && (rota == null || !renderers[i].transform.IsChildOf(rota.transform)) && renderers[i].gameObject.name != "SpecialEffectBorder")
                {
                    _renderer = renderers[i];
                    break;
                }
            }
            if (halo != null) halo.gameObject.SetActive(false);
            if (rota != null) rota.SetActive(false);
            _propertyBlock = new MaterialPropertyBlock();
            if (_renderer != null)
            {
                Transform legacyBorder = _renderer.transform.Find("SpecialEffectBorder");
                if (legacyBorder != null) Destroy(legacyBorder.gameObject);
            }
            if (!HasSpecialEffect) ActiveSpecialEffectColor = specialEffectColor;

            if (_renderer != null)
            {
                _renderer.GetPropertyBlock(_propertyBlock);
                Material material = _renderer.sharedMaterial;
                _supportsBaseColor = material != null && material.HasProperty(BaseColorId);
                _supportsColor = material != null && material.HasProperty(ColorId);
                _supportsEmission = material != null && material.HasProperty(EmissionColorId);
                // El material compartido puede volver a importarse con la keyword de emisión
                // apagada (el Standard shader la desactiva si _EmissionColor queda en negro en el
                // asset). La forzamos en tiempo de ejecución para no depender de eso.
                if (_supportsEmission && !material.IsKeywordEnabled("_EMISSION"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                ApplyCurrentHighlight();
            }
        }

        private void Update()
        {
            if (!HasSpecialEffect)
            {
                if (_aura != null && _aura.gameObject.activeSelf) _aura.gameObject.SetActive(false);
                return;
            }
            UpdateAuraPulse();
        }

        private void OnEnable()
        {
            if (Board != null) Board.OnSlotAvailabilityChanged(this);
        }

        private void OnDisable()
        {
            if (Board != null) Board.OnSlotAvailabilityChanged(this);
        }

        private void OnDestroy()
        {
            BoardManager3D owner = Board;
            Board = null;
            if (owner != null) owner.Unregister(this);
        }

        private void OnValidate() => restHeight = Mathf.Max(0f, restHeight);

        /// <summary>Runtime assignment (legacy generated boards). Scene-placed slots carry these values serialized.</summary>
        public void Initialize(BoardSection newSection, Vector2Int newGridPosition)
        {
            BoardSection previousSection = section;
            Vector2Int previousPosition = gridPosition;
            bool previouslyHadGridPosition = HasGridPosition;
            section = newSection;
            gridPosition = newGridPosition;
            _initialized = true;
            if (Board != null)
                Board.OnSlotCoordinatesChanged(this, previousSection, previousPosition, previouslyHadGridPosition);
        }

        public bool CanAccept(Card3D card)
            => card != null && isActiveAndEnabled && !IsBroken && (Occupant == null || Occupant == card);

        internal void SetOccupant(Card3D card) => Occupant = card;

        /// <summary>
        /// Breaks the slot until the scene is loaded again (DAI-28). Only the rule changes here: the tile keeps its look until
        /// <see cref="Ignite"/> and <see cref="ShowBroken"/>.
        /// </summary>
        internal void Break()
        {
            if (IsBroken) return;
            IsBroken = true;
            if (Board != null) Board.OnSlotAvailabilityChanged(this);
        }

        /// <summary>Lights the fire over a broken slot, which stops glowing as a special one.</summary>
        internal void Ignite(float burn, float dissolve)
        {
            if (!IsBroken || LooksBroken) return;
            ClearSpecialEffect();
            if (fuego != null) Instantiate(fuego, PlacePoint, Quaternion.identity, transform.parent).Arder(burn, dissolve);
        }

        /// <summary>The cracked tile takes the place of the slot: still, with no glow, pulse or highlight. Does nothing on a whole slot.</summary>
        internal void ShowBroken()
        {
            if (!IsBroken || LooksBroken) return;
            LooksBroken = true;
            _state = Highlight.Normal;
            ClearSpecialEffect();
            if (rota == null) return;
            // The same tile laid in four ways (turned, mirrored), so neighbours do not show the same cracks. It never moves.
            int lay = gridPosition.x + gridPosition.y * 3;
            Transform tile = rota.transform;
            if ((lay & 2) != 0) tile.localRotation *= Quaternion.Euler(0f, 180f, 0f);
            if ((lay & 1) != 0) tile.localScale = Vector3.Scale(tile.localScale, new Vector3(-1f, 1f, 1f));
            rota.SetActive(true);
            if (_renderer != null) _renderer.enabled = false;
        }

        internal bool Attach(BoardManager3D owner)
        {
            if (Board != null && Board != owner) return false;
            Board = owner;
            return true;
        }

        internal void Detach(BoardManager3D owner)
        {
            if (Board == owner) Board = null;
        }

        public void SetHighlight(Highlight state)
        {
            if (_state == state || (IsBroken && state != Highlight.Normal)) return;

            _state = state;
            ApplyCurrentHighlight();
        }

        public void SetSpecialEffect(bool active)
        {
            if (active) SetSpecialEffectColor(specialEffectColor);
            else ClearSpecialEffect();
        }

        public void SetSpecialEffect(Color? color)
        {
            if (color.HasValue) SetSpecialEffectColor(color.Value);
            else ClearSpecialEffect();
        }

        public void SetSpecialEffectColor(Color color)
        {
            if (IsBroken) return;
            ActiveSpecialEffectColor = color;
            HasSpecialEffect = true;
            EnsureAura();
            ApplyCurrentHighlight();
        }

        public void ClearSpecialEffect()
        {
            HasSpecialEffect = false;
            if (_aura != null) _aura.gameObject.SetActive(false);
            ApplyCurrentHighlight();
        }

        private void ApplyCurrentHighlight()
        {
            switch (_state)
            {
                case Highlight.Valid:
                    {
                        Color c = ResolveValidColor(0.5f);
                        Apply(c, c * emissionIntensity);
                        break;
                    }
                case Highlight.Hover:
                    {
                        Color c = HasSpecialEffect
                            ? Color.Lerp(ActiveSpecialEffectColor, hoverColor, 0.36f)
                            : hoverColor;
                        Apply(c, c * emissionIntensity);
                        break;
                    }
                default:
                    {
                        Color c = HasSpecialEffect ? ActiveSpecialEffectColor : normalColor;
                        Apply(c, HasSpecialEffect ? c * emissionIntensity : Color.black);
                        break;
                    }
            }
        }

        internal void UpdatePulse(float blend)
        {
            if (_state != Highlight.Valid) return;
            Color c = ResolveValidColor(blend);
            Apply(c, c * emissionIntensity);
        }

        private Color ResolveValidColor(float blend)
        {
            if (!HasSpecialEffect) return Color.Lerp(validLow, validHigh, blend);
            // A special slot keeps its hue: mixing in the gold or white of a valid slot made them all look alike.
            Color c = ActiveSpecialEffectColor * Mathf.Lerp(1f, especialValidaBrillo, blend);
            c.a = ActiveSpecialEffectColor.a;
            return c;
        }

        private void Apply(Color albedo, Color emission)
        {
            if (_renderer == null || (!_supportsBaseColor && !_supportsColor && !_supportsEmission)) return;
            if (_supportsBaseColor) _propertyBlock.SetColor(BaseColorId, albedo);
            if (_supportsColor) _propertyBlock.SetColor(ColorId, albedo);
            if (_supportsEmission) _propertyBlock.SetColor(EmissionColorId, emission);
            _renderer.SetPropertyBlock(_propertyBlock);
        }

        /// <summary>Halo plano por fuera de la casilla (no toca su material) que late en brillo,
        /// no en tamaño, para marcar casillas especiales sin resultar llamativo. Todas las casillas
        /// leen el mismo reloj (Time.time) así laten sincronizadas entre sí.</summary>
        private void EnsureAura()
        {
            if (_aura != null)
            {
                _aura.gameObject.SetActive(true);
                return;
            }

            // El halo del prefab manda: su tamaño, su material y su forma se editan en el Inspector.
            if (halo != null)
            {
                _aura = halo.transform;
                _auraBaseScale = _aura.localScale;
                _auraRenderer = halo;
                _auraUsesTint = halo.sharedMaterial != null && halo.sharedMaterial.HasProperty(TintColorId);
                _auraBlock = new MaterialPropertyBlock();
                _aura.gameObject.SetActive(true);
                return;
            }

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = "SpecialAura";
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.identity;

            BoxCollider box = GetComponent<BoxCollider>();
            float footprintX = box != null ? box.size.x : 0.23f;
            float footprintZ = box != null ? box.size.z : 0.23f;
            float centerY = box != null ? box.center.y : 0f;
            float halfHeight = box != null ? box.size.y * 0.5f : 0.14f;
            go.transform.localPosition = new Vector3(0f, centerY - halfHeight, 0f);
            // El primitivo Plane mide 10x10 unidades en escala 1.
            go.transform.localScale = new Vector3(footprintX * auraScale / 10f, 1f, footprintZ * auraScale / 10f);
            _auraBaseScale = go.transform.localScale;

            _auraRenderer = go.GetComponent<MeshRenderer>();
            _auraRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _auraRenderer.receiveShadows = false;
            _auraRenderer.lightProbeUsage = LightProbeUsage.Off;
            _auraRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Material auraMaterial = GetSharedAuraMaterial();
            if (auraMaterial == null)
            {
                Destroy(go);
                return;
            }
            _auraRenderer.sharedMaterial = auraMaterial;
            _auraUsesTint = auraMaterial.HasProperty(TintColorId);
            _auraBlock = new MaterialPropertyBlock();

            _aura = go.transform;
        }

        /// <summary>
        /// El latido lento de una casilla especial: la casilla y su halo respiran juntos (brillo, opacidad y un poco de
        /// tamaño del halo). Todas leen el mismo reloj, así laten a la vez en todo el tablero.
        /// </summary>
        private void UpdateAuraPulse()
        {
            float wave = LatidoEn(Time.time, latidoSegundos);
            if (_state == Highlight.Normal)
            {
                Color body = ActiveSpecialEffectColor;
                Apply(body, body * (emissionIntensity * Mathf.Lerp(latidoBrilloMin, latidoBrilloMax, wave)));
            }

            if (_aura == null || _auraRenderer == null) return;
            if (!_aura.gameObject.activeSelf) _aura.gameObject.SetActive(true);
            Color c = ActiveSpecialEffectColor;
            c.a = Mathf.Lerp(auraAlphaLow, auraAlphaHigh, wave);
            _auraBlock.SetColor(_auraUsesTint ? TintColorId : ColorId, c);
            _auraRenderer.SetPropertyBlock(_auraBlock);
            _aura.localScale = _auraBaseScale * Mathf.Lerp(1f, latidoCrecimiento, wave);
        }

        /// <summary>
        /// Fase del latido (0 = apagado, 1 = lo más alto) en el instante <paramref name="time"/>: sube y baja con una curva
        /// suave que se detiene un momento arriba y abajo, como una respiración, una vez cada <paramref name="period"/> segundos.
        /// </summary>
        internal static float LatidoEn(float time, float period)
        {
            float cycle = Mathf.Repeat(time / Mathf.Max(0.01f, period), 1f);
            float wave = 0.5f - 0.5f * Mathf.Cos(cycle * Mathf.PI * 2f);
            return wave * wave * (3f - 2f * wave);
        }

        private static Material GetSharedAuraMaterial()
        {
            if (_sharedAuraMaterial != null) return _sharedAuraMaterial;

            Shader shader = Shader.Find("Particles/Additive")
                ?? Shader.Find("Legacy Shaders/Particles/Additive")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Diffuse");
            if (shader == null) return null;
            _sharedAuraMaterial = new Material(shader) { name = "BoardSlotAuraMat" };
            if (_sharedAuraMaterial.HasProperty("_MainTex"))
                _sharedAuraMaterial.mainTexture = GetSharedAuraGradient();
            return _sharedAuraMaterial;
        }

        private static Texture2D GetSharedAuraGradient()
        {
            if (_sharedAuraGradient != null) return _sharedAuraGradient;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "BoardSlotAuraGradient"
            };
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float maxDist = center.magnitude;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center) / maxDist;
                    float a = Mathf.Clamp01(1f - d);
                    a *= a;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _sharedAuraGradient = tex;
            return tex;
        }
    }
}
