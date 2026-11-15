using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>Level 1: a small fish flipped belly-up in a drying puddle. Pick it up, then release it at the river.</summary>
    public class StrandedFish : Interactable
    {
        public Transform visual;
        bool pickedUp;
        bool released;

        void Reset() => prompt = "捡起翻肚皮的小鱼";

        void Update()
        {
            if (!visual || released) return;
            if (!pickedUp)
            {
                // belly up, flopping
                float flop = Mathf.Abs(Mathf.Sin(Time.time * 5f));
                visual.localRotation = Quaternion.Euler(0f, 0f, 180f + Mathf.Sin(Time.time * 9f) * 20f);
                visual.localPosition = new Vector3(0f, 0.15f + flop * 0.25f, 0f);
            }
            else
            {
                visual.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 6f) * 15f, 0f);
                visual.localPosition = Vector3.zero;
            }
        }

        public override bool CanInteract(PlayerController player) => !pickedUp && player.Carried == null;

        public override void Interact(PlayerController player)
        {
            pickedUp = true;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            player.PickUp(this);
        }

        public void ReleaseInto(Vector3 waterPoint, Vector3 swimDirection)
        {
            released = true;
            StartCoroutine(Release(waterPoint, swimDirection));
        }

        IEnumerator Release(Vector3 waterPoint, Vector3 swimDirection)
        {
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            if (swimDirection.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(swimDirection);
            yield return Tween.Move(transform, waterPoint, 0.6f, 1.5f);
            // a happy little jump, then swim away downstream
            yield return Tween.Move(transform, waterPoint + Vector3.up * 0.8f, 0.2f);
            yield return Tween.Move(transform, waterPoint, 0.2f);
            yield return Tween.Move(transform, waterPoint + swimDirection.normalized * 8f, 2f);
            gameObject.SetActive(false);
        }
    }
}
