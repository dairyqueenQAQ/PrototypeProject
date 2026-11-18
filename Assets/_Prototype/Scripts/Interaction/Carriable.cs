namespace Prototype
{
    /// <summary>Something the player can pick up and carry above their head (the small fish, the water bottle).</summary>
    public abstract class Carriable : Interactable
    {
        /// <summary>Hint shown at the bottom of the screen while this is carried.</summary>
        public abstract string CarryHint { get; }
    }
}
