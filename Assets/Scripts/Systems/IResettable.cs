using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Anything that can be returned to its authored state when the player dies,
    /// so the level never becomes unsolvable after a fall.
    /// </summary>
    public interface IResettable
    {
        void ResetState();
    }
}
