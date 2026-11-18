using UnityEngine;

namespace Prototype
{
    /// <summary>Records which layout version MountainBuilder generated, so the editor can rebuild an outdated scene.</summary>
    public class LayoutMarker : MonoBehaviour
    {
        public int version;
    }
}
