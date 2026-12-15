using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Implemented by anything the player can stand on that moves by script
    /// (moving platforms, see-saws, falling platforms). The player controller
    /// reads <see cref="SurfaceVelocity"/> so it is carried along instead of
    /// sliding off.
    /// </summary>
    public interface IPlatformSurface
    {
        /// <summary>World-space velocity of the surface at this moment.</summary>
        Vector2 SurfaceVelocity { get; }
    }
}
