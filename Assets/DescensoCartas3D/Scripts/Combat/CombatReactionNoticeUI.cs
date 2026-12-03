using System.Linq;
using System.Text;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// The notice of the reaction to the Judge's hit (DAI-37): whether an item of the hand still improves the hit and, in one
    /// line per hero hit, how he ends up; with an item in use, or the pointer on a card that helps, how he ends up with it. The
    /// panel and every text are the prefab Resources/UI/AvisoObjeto (<see cref="CombatReactionNoticeView"/>) and the numbers come
    /// computed from <see cref="BossReaction"/>: the code only writes them. It sleeps until the hit waits for the player
    /// (<see cref="CombatController.IsReactionPaused"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatReactionNoticeUI : MonoBehaviour
    {
        public const string PrefabName = "AvisoObjeto";

        [SerializeField] private CombatController controller;
        [SerializeField] private CombatItemHandUI hand;
        [SerializeField] private Canvas canvas;
        [Tooltip("Vista del aviso. Vacío = se usa la instancia del canvas CombatUI o se instancia Resources/UI/AvisoObjeto.")]
        [SerializeField] private CombatReactionNoticeView view;

        private readonly StringBuilder _lines = new StringBuilder(256);
        private RectTransform _panel;
        private float _textMargin;
        private CombatController _boundController;
        private BossReaction _shownReaction;
        private int _shownRevision;
        private CombatItemKind? _shownItem;

        /// <summary>The notice is on screen right now.</summary>
        public bool IsShowing => _panel != null && _panel.gameObject.activeSelf;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            if (hand == null) hand = GetComponent<CombatItemHandUI>();
            EnsureView();
            Bind();
            Refresh();
        }

        /// <summary>
        /// While the notice is open it looks every frame: a pooled card that is switched off never sends its pointer exit, and a
        /// controller disabled with the hit waiting raises no event.
        /// </summary>
        private void Update() => Refresh();

        private void OnDisable() => Hide();

        private void OnDestroy() => Unbind();

        /// <summary>Sets the combat the notice follows and the hand whose card under the pointer it explains.</summary>
        public void Configure(CombatController combatController, CombatItemHandUI itemHand)
        {
            controller = combatController;
            hand = itemHand;
            if (!Application.isPlaying) return;
            EnsureView();
            Bind();
            Refresh();
        }

        internal void Hide()
        {
            if (IsShowing) _panel.gameObject.SetActive(false);
        }

        /// <summary>The line of one hero: the hit as it stands or, with an item in view, the hit with that item.</summary>
        internal static string ComposeLine(CombatReactionNoticeView view, BossHitPreview hit, BossReactionOption item)
        {
            // What an item does to the roll reaches every hero hit, so its preview is right also for the ones who cannot receive it.
            BossHitPreview shown = item != null ? item.PreviewFor(hit.Hero) : hit;
            bool receives = item == null || !item.NeedsHero || item.Candidates.Contains(hit.Hero);

            string blow = item != null && shown.Damage != hit.Damage
                ? view.golpeConObjeto.Replace("{antes}", hit.Damage.ToString()).Replace("{despues}", shown.Damage.ToString())
                : view.golpe.Replace("{valor}", shown.Damage.ToString());

            // Only one of several can take it: each line says how he ends up if it is him.
            bool ifChosen = item != null && item.NeedsHero && receives && item.Candidates.Count > 1;

            string result = view.cae;
            if (!shown.Falls)
            {
                result = (ifChosen ? view.siLoEliges : view.queda).Replace("{valor}", shown.HealthAfter.ToString());
                // The preview heals whoever it looks at: a hero who cannot receive the item is never promised its heal.
                int heal = receives ? shown.HealAfterImpact : hit.HealAfterImpact;
                if (heal > 0) result += view.cura.Replace("{valor}", heal.ToString());
            }

            Color color = shown.Falls ? view.colorCae : item != null ? view.colorConObjeto : view.colorQueda;
            return view.linea
                .Replace("{heroe}", hit.Hero.DisplayName.ToUpperInvariant())
                .Replace("{golpe}", blow)
                .Replace("{resultado}", $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{result}</color>");
        }

        /// <summary>
        /// One line per hero hit (<see cref="ComposeLine"/>), with the notice's own texts and colours: the window that confirms the
        /// item says the same. Empty when there is no notice.
        /// </summary>
        internal string ComposeLines(BossReaction reaction, BossReactionOption item)
        {
            _lines.Clear();
            for (int i = 0; view != null && i < reaction.Hits.Count; i++)
            {
                if (i > 0) _lines.Append('\n');
                _lines.Append(ComposeLine(view, reaction.Hits[i], item));
            }
            return _lines.ToString();
        }

        private void Bind()
        {
            if (_boundController == controller) return;
            Unbind();
            if (controller == null) return;
            _boundController = controller;
            _boundController.ViewStateChanged += Refresh;
        }

        private void Unbind()
        {
            if (_boundController != null) _boundController.ViewStateChanged -= Refresh;
            _boundController = null;
        }

        private void Refresh()
        {
            BossReaction reaction = _panel != null && controller != null && controller.IsReactionPaused
                ? controller.Session.Reaction
                : null;
            if (reaction == null)
            {
                Hide();
                enabled = false;
                return;
            }

            enabled = true;
            if (!IsShowing)
            {
                PlaceAfterHand();
                // Opened before writing: the text only measures itself well inside an active canvas.
                _panel.gameObject.SetActive(true);
                _shownReaction = null;
            }

            CombatItemKind? item = hand != null ? hand.ReactionItemInView : null;
            if (_shownReaction == reaction && _shownRevision == reaction.Revision && _shownItem == item) return;
            _shownReaction = reaction;
            _shownRevision = reaction.Revision;
            _shownItem = item;
            Write(reaction, item.HasValue ? reaction.GetOption(item.Value) : null);
        }

        private void Write(BossReaction reaction, BossReactionOption item)
        {
            view.titleText.text = reaction.AnyItemHelps ? view.tituloConObjetos : view.tituloSinObjetos;
            view.linesText.text = ComposeLines(reaction, item);
            // The width is the prefab's; the height follows the lines, so more heroes or a longer text still fit.
            _panel.sizeDelta = new Vector2(_panel.sizeDelta.x, view.linesText.preferredHeight + _textMargin);
        }

        /// <summary>Right above the hand in the canvas: a lifted card never covers the notice, and every window still does.</summary>
        private void PlaceAfterHand()
        {
            RectTransform handRoot = hand != null ? hand.Root : null;
            if (handRoot == null || handRoot.parent != _panel.parent) return;
            int index = handRoot.GetSiblingIndex();
            // Coming from below the hand, taking the panel out moves the hand one place down.
            _panel.SetSiblingIndex(_panel.GetSiblingIndex() < index ? index : index + 1);
        }

        /// <summary>Find the authored notice (scene instance or Resources prefab). Nothing is built here.</summary>
        private void EnsureView()
        {
            if (_panel != null) return;
            if (canvas == null) canvas = CombatUIFactory.FindOrCreateCanvas();
            if (view == null) view = CombatUIViews.Resolve<CombatReactionNoticeView>(canvas.transform, PrefabName);
            if (view == null) return;
            if (view.titleText == null || view.linesText == null)
            {
                // A prefab with a part missing: no notice, instead of its sample text on screen all game.
                view.gameObject.SetActive(false);
                return;
            }
            _panel = (RectTransform)view.transform;
            // Read before anything is written: from then on the height follows the text.
            _textMargin = Mathf.Max(0f, _panel.rect.height - view.linesText.rectTransform.rect.height);
            Hide();
        }
    }
}
