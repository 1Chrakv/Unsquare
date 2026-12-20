namespace Unsquare.Core.Scheduling
{
    /// <summary>Where a group member's swap stands.</summary>
    public enum SwapMemberState
    {
        /// <summary>Still debouncing, baking or waiting for its prefab.</summary>
        Waiting,

        /// <summary>Its swap could run now.</summary>
        Ready,

        /// <summary>Swapped, failed or no longer requested: the group no longer waits for it.</summary>
        Done,
    }
}
