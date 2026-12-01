using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatDiceView : MonoBehaviour
    {
        private PhysicalDiceArena _arena;
        private Camera _camera;
        private RenderTexture _texture;
        private RawImage _image;
        private Material _bodyMaterial;
        private Material _trayMaterial;
        private Material _labelMaterial;
        private Material _haloMaterial;
        private Material _shadowMaterial;
        private Font _font;
        private readonly List<GameObject> _halos = new List<GameObject>();
        private readonly List<Renderer> _shadows = new List<Renderer>();
        private MaterialPropertyBlock _shadowProperties;
        private Action<IReadOnlyList<int>> _onSettled;
        private Color _color;
        private float _accumulator;
        private float _flashRemaining;
        private float _flashDuration = 1f;
        private bool _rolling;
        private bool _renderDirty;
        private Vector3 _resultCameraPosition;
        private float _resultCameraSize;

        public event Action PresentationChanged;
        public bool IsBusy => _rolling || _flashRemaining > 0f;
        public bool HasFailed { get; private set; }

        /// <summary>
        /// Throws the dice of <paramref name="spec"/> as <paramref name="plan"/> says: its seed launches them and,
        /// when it brings faces (fair dice, DAI-39), the tray is built so the dice come to rest on them.
        /// </summary>
        public void Begin(DiceSpec spec, Color color, DiceThrowPlan plan, Action<IReadOnlyList<int>> onSettled)
        {
            Clear();
            HasFailed = false;
            try
            {
                _arena = plan.TargetFaces != null
                    ? PhysicalDiceArena.CreateForFaces(spec, plan.Seed, plan.TargetFaces)
                    : new PhysicalDiceArena(spec, plan.Seed);
                _onSettled = onSettled;
                _color = color;
                BuildView();
                _rolling = true;
                enabled = true;
            }
            catch (Exception exception)
            {
                Clear();
                HasFailed = true;
                Debug.LogException(exception, this);
            }
        }

        private void Update()
        {
            if (_arena == null) return;
            if (IsBusy) PerformanceFrameBudget.RequestFullRate();
            if (_rolling)
            {
                // Fixed steps also work while timeScale is zero; cap catch-up after a stall.
                // Same physics, played faster: the steps and the faces that come up do not change.
                _accumulator += Mathf.Min(Time.unscaledDeltaTime, 0.1f) * CombatPacing.DiceSpeed;
                while (_accumulator >= PhysicalDiceArena.StepSeconds && !_arena.IsComplete && !_arena.HasFailed)
                {
                    _arena.Step();
                    _accumulator -= PhysicalDiceArena.StepSeconds;
                }
                _renderDirty = true;
                UpdateContactShadows();
                if (_arena.HasFailed)
                {
                    _rolling = false;
                    HasFailed = true;
                    PresentationChanged?.Invoke();
                }
                else if (_arena.IsComplete)
                {
                    _rolling = false;
                    _flashDuration = CombatPacing.DiceGlow;
                    _flashRemaining = _flashDuration;
                    FrameResult();
                    for (int i = 0; i < _halos.Count; i++)
                    {
                        _halos[i].transform.position = new Vector3(_arena.Bodies[i].position.x, 0.012f,
                            _arena.Bodies[i].position.z);
                        _halos[i].SetActive(true);
                    }
                    // AC-5: a throw that did not repeat its scout is recorded, and the physical result stands.
                    if (_arena.PlannedFaces != null && !_arena.PlannedFaces.SequenceEqual(_arena.Values))
                        Debug.LogWarning($"[DadosJustos] {_arena.Values.Count}d{_arena.Geometry.Faces.Count}: el mazo repartió "
                            + $"{string.Join(", ", _arena.PlannedFaces)} y los dados cayeron en {string.Join(", ", _arena.Values)}; "
                            + "vale el resultado físico.", this);
                    _onSettled?.Invoke(_arena.Values);
                    _onSettled = null;
                }
            }
            else if (_flashRemaining > 0f)
            {
                _flashRemaining = Mathf.Max(0f, _flashRemaining - Time.unscaledDeltaTime);
                // Three luminous pulses over the configured glow time. No postprocessing required.
                float glowProgress = 1f - _flashRemaining / Mathf.Max(0.01f, _flashDuration);
                float wave = 0.5f + 0.5f * Mathf.Cos(glowProgress * Mathf.PI * 6f);
                float intensity = _flashRemaining > 0f ? 0.25f + wave * 0.75f : 0f;
                _bodyMaterial.SetFloat("_Glow", intensity);
                _haloMaterial.SetColor("_Color", _color * (intensity * 1.8f));
                float blend = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
                _camera.transform.position = Vector3.Lerp(_camera.transform.position, _resultCameraPosition, blend);
                _camera.orthographicSize = Mathf.Lerp(_camera.orthographicSize, _resultCameraSize, blend);
                _renderDirty = true;
                if (_flashRemaining <= 0f)
                {
                    foreach (GameObject halo in _halos) halo.SetActive(false);
                    PresentationChanged?.Invoke();
                }
            }

            if (_renderDirty && _camera != null && isActiveAndEnabled)
            {
                _camera.Render();
                _renderDirty = false;
            }
        }

        private void BuildView()
        {
            // MaterialPropertyBlock allocates native state and must be created on Unity's main thread.
            if (_shadowProperties == null) _shadowProperties = new MaterialPropertyBlock();
            _image = GetComponent<RawImage>();
            if (_image == null) _image = gameObject.AddComponent<RawImage>();
            _image.raycastTarget = false;
            _image.color = Color.white;
            _texture = new RenderTexture(1056, 504, 24) { name = "CombatDicePreview", antiAliasing = 2 };
            _texture.Create();
            _image.texture = _texture;

            _bodyMaterial = NewMaterial("Dice/DiceSurface");
            _bodyMaterial.SetColor("_Color", _color);
            _trayMaterial = NewMaterial("Dice/DiceSurface");
            _trayMaterial.SetColor("_Color", new Color(0.065f, 0.09f, 0.11f));
            _trayMaterial.SetFloat("_Gloss", 0.02f);
            _haloMaterial = NewMaterial("Dice/DiceHalo");
            _haloMaterial.SetColor("_Color", Color.clear);
            _shadowMaterial = NewMaterial("Dice/DiceContact");
            _labelMaterial = NewMaterial("Dice/DiceLabel");
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _font.RequestCharactersInTexture("0123456789.", 64, FontStyle.Bold);
            _labelMaterial.mainTexture = _font.material.mainTexture;
            Font.textureRebuilt += OnFontTextureRebuilt;

            foreach (BoxCollider box in _arena.Tray)
            {
                box.GetComponent<Renderer>().sharedMaterial = _trayMaterial;
                // Keep the collision rail, but don't let it hide a result near the viewer.
                if (box.name == "FrontRail") box.GetComponent<Renderer>().enabled = false;
            }

            for (int i = 0; i < _arena.Bodies.Count; i++)
            {
                Rigidbody body = _arena.Bodies[i];
                body.gameObject.AddComponent<MeshFilter>().sharedMesh = _arena.Mesh;
                body.gameObject.AddComponent<MeshRenderer>().sharedMaterial = _bodyMaterial;
                // Fair dice turn the numbers, never the die: the labels hang from a pivot turned by a symmetry of the solid.
                var labels = new GameObject("Labels") { layer = 2 };
                labels.transform.SetParent(body.transform, false);
                labels.transform.localRotation = _arena.LabelRotations[i];
                foreach (DiceGeometry.Face face in _arena.Geometry.Faces)
                {
                    var label = new GameObject($"Face_{face.Value}") { layer = 2 };
                    label.transform.SetParent(labels.transform, false);
                    label.transform.localPosition = face.Center + face.Normal * 0.008f;
                    label.transform.localRotation = Quaternion.LookRotation(-face.Normal, face.Up);
                    var text = label.AddComponent<TextMesh>();
                    text.font = _font;
                    text.fontSize = 64;
                    text.fontStyle = FontStyle.Bold;
                    text.characterSize = _arena.Geometry.Faces.Count == 10 ? 0.065f : 0.078f;
                    text.anchor = TextAnchor.MiddleCenter;
                    text.alignment = TextAlignment.Center;
                    text.color = new Color(1f, 0.97f, 0.88f);
                    text.text = face.Value == 6 || face.Value == 9 ? $"{face.Value}." : face.Value.ToString();
                    label.GetComponent<MeshRenderer>().sharedMaterial = _labelMaterial;
                }
                GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                halo.name = "ResultGlow";
                halo.layer = 2;
                halo.GetComponent<Collider>().enabled = false;
                Destroy(halo.GetComponent<Collider>());
                halo.transform.SetParent(_arena.Root.transform, false);
                halo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                halo.transform.localScale = Vector3.one * 2.5f;
                halo.GetComponent<Renderer>().sharedMaterial = _haloMaterial;
                halo.SetActive(false);
                _halos.Add(halo);

                GameObject shadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
                shadow.name = "ContactShadow";
                shadow.layer = 2;
                shadow.GetComponent<Collider>().enabled = false;
                Destroy(shadow.GetComponent<Collider>());
                shadow.transform.SetParent(_arena.Root.transform, false);
                shadow.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                Renderer shadowRenderer = shadow.GetComponent<Renderer>();
                shadowRenderer.sharedMaterial = _shadowMaterial;
                _shadows.Add(shadowRenderer);
            }

            var cameraObject = new GameObject("DiceCamera") { layer = 2 };
            cameraObject.transform.SetParent(_arena.Root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 12f, -3.2f);
            cameraObject.transform.LookAt(PhysicalDiceArena.Origin);
            _camera = cameraObject.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.orthographic = true;
            _camera.aspect = 1056f / 504f;
            _camera.orthographicSize = Mathf.Max(_arena.Size.y * 0.5f + 0.65f,
                (_arena.Size.x * 0.5f + 0.45f) / _camera.aspect);
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 25f;
            _camera.cullingMask = 1 << 2;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            _camera.allowHDR = false;
            _camera.useOcclusionCulling = false;
            _camera.targetTexture = _texture;
            _renderDirty = true;
            UpdateContactShadows();
        }

        private void UpdateContactShadows()
        {
            for (int i = 0; i < _shadows.Count; i++)
            {
                Vector3 position = _arena.Bodies[i].position;
                float height = Mathf.Max(0f, position.y - 0.45f);
                Transform shadow = _shadows[i].transform;
                shadow.position = new Vector3(position.x, 0.006f, position.z);
                shadow.localScale = Vector3.one * (1.45f + height * 0.32f);
                _shadowProperties.SetColor("_Color", new Color(0f, 0f, 0f,
                    Mathf.Lerp(0.55f, 0.12f, Mathf.Clamp01(height / 2.5f))));
                _shadows[i].SetPropertyBlock(_shadowProperties);
            }
        }

        private void FrameResult()
        {
            Vector3 min = _arena.Bodies[0].position;
            Vector3 max = min;
            foreach (Rigidbody body in _arena.Bodies)
            {
                min = Vector3.Min(min, body.position);
                max = Vector3.Max(max, body.position);
            }
            Vector3 center = (min + max) * 0.5f;
            _resultCameraPosition = new Vector3(center.x, 12f, center.z - 3.2f);
            _resultCameraSize = Mathf.Max(1.55f, (max.z - min.z) * 0.5f + 1.3f,
                ((max.x - min.x) * 0.5f + 1.3f) / _camera.aspect);
        }

        private static Material NewMaterial(string resource)
        {
            Shader shader = Resources.Load<Shader>(resource);
            if (shader == null) throw new InvalidOperationException($"Falta el shader Resources/{resource}.");
            return new Material(shader) { hideFlags = HideFlags.DontSave };
        }

        private void OnFontTextureRebuilt(Font font)
        {
            if (font != _font || _labelMaterial == null) return;
            _labelMaterial.mainTexture = font.material.mainTexture;
            _renderDirty = true;
        }

        public void Clear()
        {
            Font.textureRebuilt -= OnFontTextureRebuilt;
            _rolling = false;
            _flashRemaining = 0f;
            _accumulator = 0f;
            _onSettled = null;
            _arena?.Dispose();
            _arena = null;
            _camera = null;
            _halos.Clear();
            _shadows.Clear();
            if (_image != null) _image.texture = null;
            if (_texture != null) { _texture.Release(); Destroy(_texture); }
            if (_bodyMaterial != null) Destroy(_bodyMaterial);
            if (_trayMaterial != null) Destroy(_trayMaterial);
            if (_labelMaterial != null) Destroy(_labelMaterial);
            if (_haloMaterial != null) Destroy(_haloMaterial);
            if (_shadowMaterial != null) Destroy(_shadowMaterial);
            _texture = null;
            _bodyMaterial = _trayMaterial = _labelMaterial = _haloMaterial = _shadowMaterial = null;
        }

        private void OnDisable()
        {
            // Preserve the throw across a temporary UI/controller disable.
            if (_arena != null) _arena.Root.SetActive(false);
        }

        private void OnEnable()
        {
            if (_arena != null) _arena.Root.SetActive(true);
            _renderDirty = true;
        }

        private void OnDestroy() => Clear();
    }
}
