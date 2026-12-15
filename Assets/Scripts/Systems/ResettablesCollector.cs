using System.Collections.Generic;
using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Gathers every <see cref="IResettable"/> in the level once and hands the list
    /// to the <see cref="RespawnManager"/>. Kept as a separate component so the
    /// respawn manager itself does not have to scan the whole scene at runtime.
    /// </summary>
    [AddComponentMenu("Platformer/Resettables Collector")]
    [RequireComponent(typeof(RespawnManager))]
    public class ResettablesCollector : MonoBehaviour
    {
        private IResettable[] cached;

        public IResettable[] Collect()
        {
            if (cached != null) return cached;

            List<IResettable> found = new List<IResettable>();
            MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is IResettable resettable && !ReferenceEquals(resettable, this))
                {
                    found.Add(resettable);
                }
            }

            cached = found.ToArray();
            return cached;
        }
    }
}
