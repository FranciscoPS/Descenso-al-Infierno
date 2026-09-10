using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Two text channels that make the state of the fight legible at a glance:
    /// a large centred announcement (turn, round, phase, fallen, outcome) and a
    /// smaller caption strip under the phase banner (who does what to whom, with the
    /// numbers). Both hold long enough to be read and show a shrinking timer line.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatAnnouncementUI : MonoBehaviour
    {
        private const float EnterDuration = 0.36f;
        private const float ExitDuration = 0.32f;
        private const float CaptionEnter = 0.22f;
        private const float CaptionExit = 0.28f;

        private RectTransform _root;
        private RectTransform _bandRoot;
        private CanvasGroup _bandGroup;
        private RectTransform _bandBack;
        private Image _bandTop;
        private Image _bandBottom;
        private RawImage _bandGlow;
        private VfxShaderImage _sunburst;
        private RectTransform _sunburstHost;
        private Text _title;
        private Text _subtitle;
        private RectTransform _captionRoot;
        private CanvasGroup _captionGroup;
        private Image _captionBar;
        private Image _captionTimer;
        private Text _captionTitle;
        private Text _captionDetail;

        private float _announceStart = -100f;
        private float _announceDuration;
        private bool _announceActive;
        private bool _announceSunburst;
        private Color _announceColor;
        private float _captionStart = -100f;
        private float _captionDuration;
        private bool _captionActive;
        private float _sunburstAngle;

        public bool IsAnnouncing => _announceActive;
        public bool IsBusy => _announceActive || _captionActive;

        public static CombatAnnouncementUI Create(Canvas canvas)
        {
            var rootObject = new GameObject("CombatAnnouncements", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(CombatAnnouncementUI));
            rootObject.transform.SetParent(canvas.transform, false);
            CombatAnnouncementUI ui = rootObject.GetComponent<CombatAnnouncementUI>();
            ui._root = (RectTransform)rootObject.transform;
            Stretch(ui._root);
            Canvas overlay = rootObject.GetComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingOrder = 118;
            CanvasGroup group = rootObject.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            ui.Build();
            return ui;
        }

        public void Announce(string title, string subtitle, Color color, float duration, bool sunburst = true)
        {
            if (_root == null || string.IsNullOrWhiteSpace(title)) return;
            _title.text = title;
            _title.color = color;
            _subtitle.text = subtitle ?? string.Empty;
            _subtitle.gameObject.SetActive(!string.IsNullOrWhiteSpace(subtitle));
            _bandTop.color = color;
            _bandBottom.color = color;
            _bandGlow.color = new Color(color.r, color.g, color.b, 0.55f);
            _announceColor = color;
            _announceSunburst = sunburst;
            _announceStart = Time.unscaledTime;
            _announceDuration = Mathf.Max(EnterDuration + ExitDuration + 0.2f, duration);
            _announceActive = true;
            _bandRoot.gameObject.SetActive(true);
            EnsureSunburst();
            PerformanceFrameBudget.RequestFullRate(_announceDuration + 0.1f);
            ApplyAnnouncement(Time.unscaledTime);
        }

        public void Caption(string title, string detail, Color color, float duration)
        {
            if (_root == null || string.IsNullOrWhiteSpace(title)) return;
            _captionTitle.text = title;
            _captionTitle.color = color;
            _captionDetail.text = detail ?? string.Empty;
            _captionBar.color = color;
            _captionTimer.color = new Color(color.r, color.g, color.b, 0.9f);
            _captionStart = Time.unscaledTime;
            _captionDuration = Mathf.Max(CaptionEnter + CaptionExit + 0.2f, duration);
            _captionActive = true;
            _captionRoot.gameObject.SetActive(true);
            PerformanceFrameBudget.RequestFullRate(_captionDuration + 0.1f);
            ApplyCaption(Time.unscaledTime);
        }

        public void Clear()
        {
            _announceActive = false;
            _captionActive = false;
            if (_bandRoot != null) _bandRoot.gameObject.SetActive(false);
            if (_captionRoot != null) _captionRoot.gameObject.SetActive(false);
            if (_sunburst != null)
            {
                CombatVfxLibrary.Release(_sunburst);
                _sunburst = null;
            }
        }

        private void Update()
        {
            if (!_announceActive && !_captionActive) return;
            PerformanceFrameBudget.RequestFullRate();
            float now = Time.unscaledTime;
            if (_announceActive) ApplyAnnouncement(now);
            if (_captionActive) ApplyCaption(now);
        }

        private void OnDisable() => Clear();

        private void OnDestroy()
        {
            Clear();
        }

        private void ApplyAnnouncement(float now)
        {
            float elapsed = now - _announceStart;
            if (elapsed >= _announceDuration)
            {
                _announceActive = false;
                _bandRoot.gameObject.SetActive(false);
                if (_sunburst != null)
                {
                    CombatVfxLibrary.Release(_sunburst);
                    _sunburst = null;
                }
                return;
            }

            float enter = Mathf.Clamp01(elapsed / EnterDuration);
            float exit = Mathf.Clamp01((elapsed - (_announceDuration - ExitDuration)) / ExitDuration);
            float open = BackOut(enter);
            float alpha = Mathf.Min(Mathf.Clamp01(enter * 1.6f), 1f - Smooth(exit));
            _bandGroup.alpha = alpha;
            _bandBack.localScale = new Vector3(Mathf.Max(0.001f, open), 1f - 0.35f * Smooth(exit), 1f);
            float titleScale = 1f + 0.12f * (1f - Smooth(enter)) + 0.08f * Smooth(exit);
            _title.rectTransform.localScale = Vector3.one * titleScale;
            _title.rectTransform.anchoredPosition = new Vector2(0f, 20f + 14f * (1f - Smooth(enter)));
            _subtitle.rectTransform.anchoredPosition = new Vector2(0f, -22f - 10f * (1f - Smooth(Mathf.Clamp01(enter * 1.2f - 0.2f))));
            float lineWidth = Mathf.Lerp(0f, 1f, Smooth(Mathf.Clamp01(enter * 1.3f - 0.15f)));
            _bandTop.rectTransform.localScale = new Vector3(lineWidth, 1f, 1f);
            _bandBottom.rectTransform.localScale = new Vector3(lineWidth, 1f, 1f);
            _bandGlow.rectTransform.localScale = new Vector3(0.6f + 0.6f * open, 1f, 1f);

            if (_sunburst != null)
            {
                _sunburstAngle += Time.unscaledDeltaTime * 0.45f;
                float burstAlpha = _announceSunburst ? alpha * 0.42f : 0f;
                _sunburst.Material.SetColor("_RayColor", new Color(_announceColor.r, _announceColor.g, _announceColor.b, burstAlpha));
                _sunburst.Material.SetFloat("_Angle", _sunburstAngle);
                _sunburst.Material.SetFloat("_Fade", 1f);
                _sunburst.Rect.localScale = Vector3.one * (0.85f + 0.25f * open + 0.05f * Mathf.Sin(elapsed * 3f));
            }
        }

        private void ApplyCaption(float now)
        {
            float elapsed = now - _captionStart;
            if (elapsed >= _captionDuration)
            {
                _captionActive = false;
                _captionRoot.gameObject.SetActive(false);
                return;
            }
            float enter = Mathf.Clamp01(elapsed / CaptionEnter);
            float exit = Mathf.Clamp01((elapsed - (_captionDuration - CaptionExit)) / CaptionExit);
            float alpha = Mathf.Min(Mathf.Clamp01(enter * 1.5f), 1f - Smooth(exit));
            _captionGroup.alpha = alpha;
            _captionRoot.anchoredPosition = new Vector2(0f, -126f + 12f * (1f - BackOut(enter)) - 8f * Smooth(exit));
            _captionRoot.localScale = Vector3.one * (1f + 0.04f * (1f - Smooth(enter)));
            float remaining = 1f - Mathf.Clamp01(elapsed / _captionDuration);
            _captionTimer.rectTransform.localScale = new Vector3(remaining, 1f, 1f);
        }

        private void EnsureSunburst()
        {
            if (_sunburst != null && _sunburst.InUse) return;
            _sunburst = CombatVfxLibrary.Acquire(VfxShader.Sunburst, _sunburstHost);
            if (_sunburst == null) return;
            _sunburst.Rect.sizeDelta = new Vector2(820f, 820f);
            _sunburst.Rect.anchoredPosition = Vector2.zero;
            _sunburst.Material.SetFloat("_RaySegments", 16f);
            _sunburst.Material.SetFloat("_RaySharpness", 3.2f);
            _sunburst.Material.SetFloat("_CoreIntensity", 0.35f);
            _sunburst.Material.SetFloat("_HoleRadius", 0f);
            _sunburst.Material.SetColor("_RayColor", Color.clear);
        }

        private void Build()
        {
            // ---- large announcement -------------------------------------------------
            _sunburstHost = CreateRect("SunburstHost", _root, new Vector2(10f, 10f), new Vector2(0f, 130f));
            _bandRoot = CreateRect("Announcement", _root, new Vector2(1180f, 128f), new Vector2(0f, 130f));
            _bandGroup = _bandRoot.gameObject.AddComponent<CanvasGroup>();
            _bandGroup.blocksRaycasts = false;

            var glowObject = new GameObject("Glow", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            glowObject.transform.SetParent(_bandRoot, false);
            _bandGlow = glowObject.GetComponent<RawImage>();
            _bandGlow.texture = CombatVfxLibrary.Dot;
            _bandGlow.material = CombatVfxLibrary.MaterialFor(VfxTexture.Dot, true);
            _bandGlow.raycastTarget = false;
            Center(_bandGlow.rectTransform, new Vector2(1500f, 240f), Vector2.zero);

            _bandBack = CreatePanel("Band", _bandRoot, new Vector2(1180f, 118f), Vector2.zero, new Color(0.03f, 0.015f, 0.03f, 0.88f));
            _bandTop = CreatePanel("TopLine", _bandRoot, new Vector2(1180f, 3f), new Vector2(0f, 59f), Color.white).GetComponent<Image>();
            _bandBottom = CreatePanel("BottomLine", _bandRoot, new Vector2(1180f, 3f), new Vector2(0f, -59f), Color.white).GetComponent<Image>();

            _title = CombatUIFactory.CreateText("Title", _bandRoot, string.Empty);
            _title.fontSize = 52;
            _title.fontStyle = FontStyle.Bold;
            _title.alignment = TextAnchor.MiddleCenter;
            _title.horizontalOverflow = HorizontalWrapMode.Overflow;
            _title.verticalOverflow = VerticalWrapMode.Overflow;
            _title.supportRichText = false;
            _title.resizeTextForBestFit = true;
            _title.resizeTextMinSize = 30;
            _title.resizeTextMaxSize = 52;
            Center(_title.rectTransform, new Vector2(1120f, 64f), new Vector2(0f, 20f));
            AddOutline(_title.gameObject, 3f);

            _subtitle = CombatUIFactory.CreateText("Subtitle", _bandRoot, string.Empty);
            _subtitle.fontSize = 22;
            _subtitle.alignment = TextAnchor.MiddleCenter;
            _subtitle.horizontalOverflow = HorizontalWrapMode.Overflow;
            _subtitle.verticalOverflow = VerticalWrapMode.Overflow;
            _subtitle.supportRichText = false;
            _subtitle.color = new Color(0.95f, 0.92f, 0.86f, 1f);
            Center(_subtitle.rectTransform, new Vector2(1120f, 34f), new Vector2(0f, -22f));
            AddOutline(_subtitle.gameObject, 2f);
            _bandRoot.gameObject.SetActive(false);

            // ---- caption strip ------------------------------------------------------
            var captionObject = new GameObject("Caption", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            captionObject.transform.SetParent(_root, false);
            _captionRoot = (RectTransform)captionObject.transform;
            _captionRoot.anchorMin = _captionRoot.anchorMax = new Vector2(0.5f, 1f);
            _captionRoot.pivot = new Vector2(0.5f, 1f);
            _captionRoot.anchoredPosition = new Vector2(0f, -126f);
            _captionRoot.sizeDelta = new Vector2(920f, 84f);
            Image captionBack = captionObject.GetComponent<Image>();
            captionBack.color = new Color(0.03f, 0.015f, 0.03f, 0.92f);
            captionBack.raycastTarget = false;
            _captionGroup = captionObject.GetComponent<CanvasGroup>();
            _captionGroup.blocksRaycasts = false;

            _captionBar = CreatePanel("Bar", _captionRoot, Vector2.zero, Vector2.zero, Color.white).GetComponent<Image>();
            RectTransform bar = _captionBar.rectTransform;
            bar.anchorMin = new Vector2(0f, 0f);
            bar.anchorMax = new Vector2(0f, 1f);
            bar.pivot = new Vector2(0f, 0.5f);
            bar.sizeDelta = new Vector2(7f, 0f);
            bar.anchoredPosition = Vector2.zero;

            _captionTimer = CreatePanel("Timer", _captionRoot, Vector2.zero, Vector2.zero, Color.white).GetComponent<Image>();
            RectTransform timer = _captionTimer.rectTransform;
            timer.anchorMin = new Vector2(0f, 0f);
            timer.anchorMax = new Vector2(1f, 0f);
            timer.pivot = new Vector2(0f, 0f);
            timer.sizeDelta = new Vector2(0f, 3f);
            timer.anchoredPosition = Vector2.zero;

            _captionTitle = CombatUIFactory.CreateText("Title", _captionRoot, string.Empty);
            _captionTitle.fontSize = 26;
            _captionTitle.fontStyle = FontStyle.Bold;
            _captionTitle.alignment = TextAnchor.MiddleCenter;
            _captionTitle.supportRichText = false;
            _captionTitle.resizeTextForBestFit = true;
            _captionTitle.resizeTextMinSize = 17;
            _captionTitle.resizeTextMaxSize = 26;
            SetTextRect(_captionTitle.rectTransform, new Vector2(20f, 38f), new Vector2(-16f, -6f));
            AddOutline(_captionTitle.gameObject, 2f);

            _captionDetail = CombatUIFactory.CreateText("Detail", _captionRoot, string.Empty);
            _captionDetail.fontSize = 18;
            _captionDetail.alignment = TextAnchor.MiddleCenter;
            _captionDetail.supportRichText = false;
            _captionDetail.resizeTextForBestFit = true;
            _captionDetail.resizeTextMinSize = 13;
            _captionDetail.resizeTextMaxSize = 18;
            _captionDetail.color = new Color(0.94f, 0.91f, 0.88f);
            SetTextRect(_captionDetail.rectTransform, new Vector2(20f, 8f), new Vector2(-16f, -44f));
            _captionRoot.gameObject.SetActive(false);
        }

        private static void AddOutline(GameObject target, float distance)
        {
            Outline outline = target.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.01f, 0.02f, 0.95f);
            outline.effectDistance = new Vector2(distance, -distance);
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 size, Vector2 position)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            Center(rect, size, position);
            return rect;
        }

        private static RectTransform CreatePanel(string name, Transform parent, Vector2 size, Vector2 position, Color color)
        {
            RectTransform rect = CreateRect(name, parent, size, position);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static void Center(RectTransform rect, Vector2 size, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void SetTextRect(RectTransform rect, Vector2 minimum, Vector2 maximum)
        {
            Stretch(rect);
            rect.offsetMin = minimum;
            rect.offsetMax = maximum;
        }

        private static float Smooth(float value) => value * value * (3f - 2f * value);

        private static float BackOut(float value)
        {
            const float overshoot = 1.5f;
            float t = value - 1f;
            return 1f + t * t * ((overshoot + 1f) * t + overshoot);
        }
    }
}
