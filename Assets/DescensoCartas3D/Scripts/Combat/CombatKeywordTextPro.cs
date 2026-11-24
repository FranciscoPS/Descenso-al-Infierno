using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// <see cref="CombatKeywordText"/> for TextMeshPro labels, such as the ability on the character selection
    /// cards. The keywords ("adyacentes", "detrás", "frente") blink in red and the pointer over one shows the
    /// keyword drawing. Each keyword is written as a TMP link, so TMP itself says which one is under the
    /// pointer. With <see cref="abilityOfCard"/> set, the label shows that hero's ability as the combat
    /// describes it (from the combat catalog), so both screens always say the same thing.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class CombatKeywordTextPro : MonoBehaviour
    {
        private const string CatalogResource = "CombatData/DefaultCombatCatalog";

        [Tooltip("Carta del héroe (Carta_1, Carta_2...) cuya habilidad se muestra, tal como la describe el combate. Vacío: se usa el texto escrito en la etiqueta.")]
        [SerializeField] private string abilityOfCard;
        [Tooltip("Color de las palabras clave en su punto más vivo.")]
        [SerializeField] private Color keywordColor = new Color(1f, 0.32f, 0.27f, 1f);
        [Tooltip("Color al que bajan en cada parpadeo.")]
        [SerializeField] private Color keywordDim = new Color(0.55f, 0.1f, 0.12f, 1f);
        [Tooltip("Parpadeos por segundo.")]
        [SerializeField, Range(0.2f, 4f)] private float blinkRate = 1.4f;
        [Tooltip("Mostrar el dibujo al pasar el cursor por una palabra clave.")]
        [SerializeField] private bool showTooltip = true;

        private static CombatCatalog _catalog;

        private readonly List<CombatKeywordMatch> _matches = new List<CombatKeywordMatch>(3);
        private TMP_Text _text;
        private Canvas _canvas;
        private string _plain;
        private bool _tooltipShown;
        private float _nextColourUpdate;

        private void Awake()
        {
            _text = GetComponent<TMP_Text>();
            string ability = AbilityDescription(abilityOfCard);
            SetText(ability ?? _text.text);
        }

        private void OnDisable()
        {
            if (_tooltipShown) CombatKeywordTooltipUI.Hide();
            _tooltipShown = false;
        }

        /// <summary>Show <paramref name="plain"/> (no rich text) with its keywords highlighted.</summary>
        public void SetText(string plain)
        {
            if (_text == null) _text = GetComponent<TMP_Text>();
            _plain = plain ?? string.Empty;
            CombatKeywords.Find(_plain, _matches);
            _text.richText = true;
            _text.text = CombatKeywords.Highlight(_plain, _matches, keywordColor, true);
            _nextColourUpdate = 0f;
        }

        private static string AbilityDescription(string cardKey)
        {
            if (string.IsNullOrWhiteSpace(cardKey)) return null;
            if (_catalog == null) _catalog = Resources.Load<CombatCatalog>(CatalogResource);
            HeroDefinition hero = _catalog != null ? _catalog.ResolveHero(cardKey) : null;
            if (hero?.Ability == null)
            {
                Debug.LogWarning($"[UI] El catálogo de combate no tiene la carta '{cardKey}'; se deja el texto de la etiqueta.");
                return null;
            }
            return hero.Ability.Description;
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
                _nextColourUpdate = now + 0.05f;
                float wave = 0.5f + 0.5f * Mathf.Cos(now * blinkRate * Mathf.PI * 2f);
                _text.text = CombatKeywords.Highlight(_plain, _matches, Color.Lerp(keywordDim, keywordColor, wave), true);
            }
            PerformanceFrameBudget.RequestFullRate(0.1f);

            if (!showTooltip) return;
            CombatKeyword hovered = HitTest(Input.mousePosition);
            if (hovered == CombatKeyword.None)
            {
                if (_tooltipShown) HideTooltip();
                return;
            }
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
            int link = TMP_TextUtilities.FindIntersectingLink(_text, screenPoint, camera);
            if (link < 0 || link >= _text.textInfo.linkCount) return CombatKeyword.None;
            return CombatKeywords.FromLinkId(_text.textInfo.linkInfo[link].GetLinkID());
        }
    }
}
