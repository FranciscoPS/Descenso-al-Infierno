using UnityEngine;

namespace DescensoCartas3D
{
    public enum CardInteractionMode
    {
        Preparation,
        Locked,
        CombatMove
    }

    public interface ICardInteractionPolicy
    {
        CardInteractionMode Mode { get; }
        bool CanSelect(Card3D card);
        bool CanPlace(Card3D card, BoardSlot origin, BoardSlot destination);
        bool CanReturnToHand(Card3D card, BoardSlot origin);
    }

    public sealed class PreparationCardInteractionPolicy : ICardInteractionPolicy
    {
        public CardInteractionMode Mode => CardInteractionMode.Preparation;

        private readonly BoardManager3D _board;
        private readonly int _maximumCards;

        public PreparationCardInteractionPolicy(BoardManager3D board, int maximumCards)
        {
            _board = board;
            _maximumCards = Mathf.Max(1, maximumCards);
        }

        public bool CanSelect(Card3D card)
        {
            if (card == null || _board == null) return card != null;
            bool alreadyCounted = card.Slot != null
                                  && card.Slot.Board == _board
                                  && card.Slot.Occupant == card;
            return alreadyCounted || _board.CountOccupied() < _maximumCards;
        }

        public bool CanPlace(Card3D card, BoardSlot origin, BoardSlot destination)
        {
            if (card == null || destination == null || !destination.CanAccept(card)) return false;
            if (_board == null) return true;
            bool alreadyCounted = origin != null
                                  && origin.Board == _board
                                  && origin.Occupant == card;
            return alreadyCounted || _board.CountOccupied() < _maximumCards;
        }

        public bool CanReturnToHand(Card3D card, BoardSlot origin) => card != null;
    }

    public sealed class LockedCardInteractionPolicy : ICardInteractionPolicy
    {
        public static LockedCardInteractionPolicy Instance { get; } = new LockedCardInteractionPolicy();

        public CardInteractionMode Mode => CardInteractionMode.Locked;

        private LockedCardInteractionPolicy()
        {
        }

        public bool CanSelect(Card3D card) => false;

        public bool CanPlace(Card3D card, BoardSlot origin, BoardSlot destination) => false;

        public bool CanReturnToHand(Card3D card, BoardSlot origin) => false;
    }

    public sealed class CombatMoveCardInteractionPolicy : ICardInteractionPolicy
    {
        public Card3D AuthorizedCard { get; }
        public BoardSlot Origin { get; }
        public CardInteractionMode Mode => CardInteractionMode.CombatMove;

        public CombatMoveCardInteractionPolicy(Card3D authorizedCard)
        {
            AuthorizedCard = authorizedCard;
            Origin = authorizedCard != null ? authorizedCard.Slot : null;
        }

        public bool CanSelect(Card3D card)
            => card != null
               && card == AuthorizedCard
               && Origin != null
               && AuthorizedCard.Slot == Origin
               && Origin.Occupant == AuthorizedCard;

        public bool CanPlace(Card3D card, BoardSlot origin, BoardSlot destination)
            => CanSelect(card)
               && origin == Origin
               && destination != null
               && destination != Origin
               && destination.CanAccept(card);

        public bool CanReturnToHand(Card3D card, BoardSlot origin) => false;
    }
}
