using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// A climbable link (the grown vine, the tree stump). Clicking it walks the player to the other end; the actual climb happens
    /// on the NavMeshLink (PlayerController.TraverseLink), so plain ground clicks also route through it.
    /// </summary>
    public class ClimbSpot : Interactable
    {
        public Transform top;
        public Transform bottom;
        public string downText = "顺着藤蔓爬下去";
        public string upText = "顺着藤蔓爬上去";

        void Reset() => prompt = "顺着藤蔓爬过去";

        Transform Nearest()
        {
            var p = PlayerController.Instance;
            if (!p) return top;
            return (p.transform.position - top.position).sqrMagnitude <= (p.transform.position - bottom.position).sqrMagnitude
                ? top : bottom;
        }

        public override Vector3 InteractionPosition => Nearest().position;

        public override string GetPrompt(PlayerController player) =>
            Nearest() == top ? downText : upText;

        public override void Interact(PlayerController player)
        {
            var other = Nearest() == top ? bottom : top;
            player.MoveTo(other.position);
        }
    }
}
