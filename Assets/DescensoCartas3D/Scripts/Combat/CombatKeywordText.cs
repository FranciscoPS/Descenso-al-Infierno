using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// A description with keywords the player can hover. Give it the plain text with <see cref="SetText"/>:
    /// the keywords ("adyacentes", "detrás", "frente") blink in red so they read as interactive, and with the
    /// pointer over one the keyword tooltip shows its drawing. The hover test lays the plain text out with the
    /// component's own settings: colour tags do not move a glyph, so the boxes match what is drawn.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Text))]
    public sealed class CombatKeywordText : MonoBehaviour
    {
        [Tooltip("Color de las palabras clave en su punto más vivo.")]
        [SerializeField] private Color keywordColor = new Color(1f, 0.32f, 0.27f, 1f);
        [Tooltip("Color al que bajan en cada parpadeo.")]
        [SerializeField] private Color keywordDim = new Color(0.55f, 0.1f, 0.12f, 1f);
        [Tooltip("Parpadeos por segundo.")]
        [SerializeField, Range(0.2f, 4f)] private float blinkRate = 1.4f;
        [Tooltip("Mostrar el dibujo al pasar el cursor por una palabra clave.")]
        [SerializeField] private bool showTooltip = true;

        private readonly List<CombatKeywordMatch> _matches = new List<CombatKeywordMatch>(3);
        private readonly TextGenerator _layout = new TextGenerator();
        private Text _text;
        private Canvas _canvas;
        private string _plain = string.Empty;
        private Vector2 _layoutSize = new Vector2(-1f, -1f);
        private bool _layoutValid;
        private bool _tooltipShown;
        private float _nextColourUpdate;

        public bool HasKeywords => _matches.Count > 0;

        private void Awake()
        {
            _text = GetComponent<Text>();
        }

        private void OnDisable()
        {
            if (_tooltipShown) CombatKeywordTooltipUI.Hide();
            _tooltipShown = false;
        }

        /// <summary>Show <paramref name="plain"/> (no rich text) with its keywords highlighted.</summary>
        public void SetText(string plain)
        {
            if (_text == null) _text = GetComponent<Text>();
            _plain = plain ?? string.Empty;
            CombatKeywords.Find(_plain, _matches);
            _layoutValid = false;
            _text.supportRichText = true;
            _text.text = CombatKeywords.Highlight(_plain, _matches, keywordColor);
            _nextColourUpdate = 0f;
        }

        private void Update()
        {
            if (_matches.Count == 0)
            {
                if (_tooltipShown) HideTooltip();
                return;
            }

            float now = Time.unscaledTime;
            if (now >= _nextColourUpdate)
            {
                // Cosine blink, rebuilt a few times per second: enough to read as a pulse, cheap for a short text.
                _nextColourUpdate = now + 0.05f;
                float wave = 0.5f + 0.5f * Mathf.Cos(now * blinkRate * Mathf.PI * 2f);
                _text.text = CombatKeywords.Highlight(_plain, _matches, Color.Lerp(keywordDim, keywordColor, wave));
            }
            PerformanceFrameBudget.RequestFullRate(0.1f);

            if (!showTooltip) return;
            CombatKeyword hovered = HitTest(Input.mousePosition);
            if (hovered == CombatKeyword.None)
            {
                if (_tooltipShown) HideTooltip();
                return;
            }
            if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
            CombatKeywordTooltipUI.Show(hovered, Input.mousePosition, _canvas);
            _tooltipShown = true;
        }

        private void HideTooltip()
        {
            CombatKeywordTooltipUI.Hide();
            _tooltipShown = false;
        }

        /// <summary>The keyword under a screen point, or <see cref="CombatKeyword.None"/>.</summary>
        public CombatKeyword HitTest(Vector2 screenPoint)
        {
            if (_text == null || _matches.Count == 0) return CombatKeyword.None;
            if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
            Canvas root = _canvas != null ? _canvas.rootCanvas : null;
            Camera camera = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            RectTransform rect = _text.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, camera, out Vector2 local)) return CombatKeyword.None;
            if (!rect.rect.Contains(local)) return CombatKeyword.None;

            Vector2 size = rect.rect.size;
            if (!_layoutValid || size != _layoutSize)
            {
                TextGenerationSettings settings = _text.GetGenerationSettings(size);
                settings.richText = false;
                _layout.Populate(_plain, settings);
                _layoutSize = size;
                _layoutValid = true;
            }

            float unitsPerPixel = 1f / Mathf.Max(0.0001f, _text.pixelsPerUnit);
            IList<UICharInfo> characters = _layout.characters;
            IList<UILineInfo> lines = _layout.lines;
            for (int m = 0; m < _matches.Count; m++)
            {
                CombatKeywordMatch match = _matches[m];
                for (int i = match.Start; i < match.End && i < characters.Count; i++)
                {
                    UILineInfo line = LineOf(lines, i);
                    float left = characters[i].cursorPos.x * unitsPerPixel;
                    float width = Mathf.Max(characters[i].charWidth * unitsPerPixel, 1f);
                    float top = line.topY * unitsPerPixel;
                    float height = line.height * unitsPerPixel;
                    if (local.x >= left && local.x <= left + width && local.y <= top && local.y >= top - height)
                        return match.Keyword;
                }
            }
            return CombatKeyword.None;
        }

        private static UILineInfo LineOf(IList<UILineInfo> lines, int characterIndex)
        {
            UILineInfo found = lines.Count > 0 ? lines[0] : default;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].startCharIdx > characterIndex) break;
                found = lines[i];
            }
            return found;
        }
    }
}
