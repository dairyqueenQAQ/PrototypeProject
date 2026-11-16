using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// Optional art for the generated mountain (Assets/_Prototype/Art/ArtSet.asset). MountainBuilder uses a model when
    /// one is assigned and falls back to its greybox primitive otherwise, so art can be swapped in piece by piece.
    /// Models are visual only: colliders, trigger boxes, NavMesh links and walkable surfaces stay on the greybox objects.
    /// Pivots and sizes match the greybox numbers; sources live in ArtSource/Models/build_props.py.
    /// </summary>
    [CreateAssetMenu(menuName = "Prototype/Art Set", fileName = "ArtSet")]
    public class ArtSet : ScriptableObject
    {
        [Header("Landmarks")]
        [Tooltip("Door faces +Z, pivot at the floor centre. Also used for the village cottages.")]
        public GameObject hut;
        [Tooltip("Pivot at the deck top centre; deck 4 (X) x 9 (Z).")]
        public GameObject bridge;
        [Tooltip("Pivot at the ground centre, about 2.6 x 2.1 x 2.5. Also used, scaled down, for level-2 shrubs.")]
        public GameObject bush;

        [Header("Animals")]
        [Tooltip("Pivot at the body centre, faces +Z.")]
        public GameObject smallBird;
        [Tooltip("Pivot between the feet, faces +Z; the rider sits at (0, 2.3, -0.2).")]
        public GameObject bigBird;
        [Tooltip("Pivot at the body centre, head +Z.")]
        public GameObject smallFish;
        [Tooltip("Pivot at the ride root (body centre 0.3 above), head +Z; the rider stands at (0, 0.7, 0.2).")]
        public GameObject bigFish;

        [Header("Plants")]
        [Tooltip("Tree sapling, pivot at the stem base.")]
        public GameObject sapling;
        [Tooltip("Pivot at the top centre of the walkable trunk collider; the log top stays flat at y 0.")]
        public GameObject fallenTree;
        [Tooltip("Pivot at the stem base.")]
        public GameObject vineSprout;
        [Tooltip("Pivot at the foot of the cliff face; the face is local z = 0, the cliff top is y = 2.")]
        public GameObject grownVine;

        [Header("Props")]
        [Tooltip("Pivot at the net centre, bulging towards +Z around the bird.")]
        public GameObject net;
        [Tooltip("Pivot at the low front edge centre; 3 wide x 1.6 deep, climbing 2 towards -Z. Scaled to each rubble stair.")]
        public GameObject rubbleSlope;
        [Tooltip("Unit boulder (x/z -0.5..0.5, y 0..1, flat top). Scaled to each river stepping-stone collider.")]
        public GameObject steppingStone;

        [Header("Decor")]
        [Tooltip("Pivot at the trunk base, about 3.2 tall.")]
        public GameObject pineTree;
        [Tooltip("Pivot at the centre, about 1.2 x 0.7 x 1.0.")]
        public GameObject rock;
    }
}
