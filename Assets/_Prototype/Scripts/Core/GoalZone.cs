using UnityEngine;

namespace Prototype
{
    /// <summary>Fires when the player stands inside it: the hut door (level 1) or the village (level 2).</summary>
    public class GoalZone : MonoBehaviour
    {
        public enum Kind { Hut, Village }

        public Kind kind;
        public float radius = 1.5f;
        bool fired;

        void OnEnable() => fired = false;

        void Update()
        {
            var p = PlayerController.Instance;
            if (fired || !p || p.IsLocked || !LevelDirector.Instance) return;
            Vector3 d = p.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 2f) return;
            d.y = 0f;
            if (d.magnitude > radius) return;
            fired = true;
            LevelDirector.Instance.OnGoalReached(kind);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = kind == Kind.Hut ? new Color(1f, 0.5f, 0.3f, 0.8f) : new Color(0.3f, 0.7f, 1f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
