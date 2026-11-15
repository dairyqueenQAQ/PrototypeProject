using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>Level 2: a grown-up animal (big bird / big fish) that carries the player along a path, then goes home.</summary>
    public class RideHelper : Interactable
    {
        [Tooltip("World-space waypoints the helper travels through (not children of the helper).")]
        public Transform[] path;
        [Tooltip("Ground point where the player is set down at the end.")]
        public Transform dropPoint;
        public Vector3 seatOffset = new Vector3(0f, 1.5f, 0f);
        public float speed = 4f;
        public float bobAmplitude = 0.08f;
        bool busy;
        Vector3 home;
        Quaternion homeRotation;

        void Awake()
        {
            home = transform.position;
            homeRotation = transform.rotation;
        }

        void Update()
        {
            if (busy || bobAmplitude <= 0f) return;
            transform.position = home + Vector3.up * Mathf.Sin(Time.time * 2f) * bobAmplitude;
        }

        public override bool CanInteract(PlayerController player) => !busy && player.Carried == null;

        public override void Interact(PlayerController player)
        {
            busy = true;
            StartCoroutine(Ride(player));
        }

        IEnumerator Ride(PlayerController player)
        {
            transform.position = home;
            yield return player.Mount(transform, seatOffset);
            foreach (var wp in path) yield return Travel(wp.position);
            yield return player.Dismount(dropPoint.position);

            yield return new WaitForSeconds(0.6f);
            for (int i = path.Length - 2; i >= 0; i--) yield return Travel(path[i].position);
            yield return Travel(home);
            transform.rotation = homeRotation;
            busy = false;
        }

        IEnumerator Travel(Vector3 to)
        {
            Vector3 dir = to - transform.position;
            dir.y = 0f;
            Quaternion look = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir) : transform.rotation;
            while ((transform.position - to).sqrMagnitude > 0.0004f)
            {
                transform.position = Vector3.MoveTowards(transform.position, to, speed * Time.deltaTime);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 8f * Time.deltaTime);
                yield return null;
            }
        }
    }
}
