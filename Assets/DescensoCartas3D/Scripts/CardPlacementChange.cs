namespace DescensoCartas3D
{
    public readonly struct CardPlacementChange
    {
        public Card3D Card { get; }
        public BoardSlot Origin { get; }
        public BoardSlot Destination { get; }
        public bool IsPlacement => ReferenceEquals(Origin, null) && !ReferenceEquals(Destination, null);
        public bool IsMove => !ReferenceEquals(Origin, null)
                              && !ReferenceEquals(Destination, null)
                              && !ReferenceEquals(Origin, Destination);
        public bool IsRemoval => !ReferenceEquals(Origin, null) && ReferenceEquals(Destination, null);

        public CardPlacementChange(Card3D card, BoardSlot origin, BoardSlot destination)
        {
            Card = card;
            Origin = origin;
            Destination = destination;
        }
    }
}
