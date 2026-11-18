using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// Put on a NavMeshLink: the player follows these ground points (link start ... link end) instead of the default
    /// "walk to the wall, climb straight up, step over" move. Used for the rock pile H, so the player scrambles up over
    /// the boulders rather than through them. Traversed in reverse when going the other way.
    /// </summary>
    public class LinkPath : MonoBehaviour
    {
        [Tooltip("World ground points from the link's start to its end (inclusive).")]
        public Vector3[] points;
    }
}
