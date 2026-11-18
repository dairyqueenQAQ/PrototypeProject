using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// Level 1, dock A: a small fish (shaped and coloured like the whale of the ending) flipped belly-up in a
    /// drying puddle. Clicking it puts it in the item bar; used on the shore slope it is released and swims around.
    /// </summary>
    public class StrandedFish : Interactable
    {
        public static StrandedFish Instance { get; private set; }

        public Transform visual;
        bool pickedUp;
        bool swimming;
        Vector3 center;
        float radius, angle;

        void Reset() => prompt = "捡起翻肚皮的小鱼";

        void Awake() => Instance = this;

        void Update()
        {
            if (!visual) return;
            if (swimming)
            {
                angle += Time.deltaTime * 0.55f;
                Vector3 pos = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                pos.y = center.y + Mathf.Sin(Time.time * 2.4f) * 0.06f;
                Vector3 tangent = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                transform.position = pos;
                transform.rotation = Quaternion.LookRotation(tangent);
                visual.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 5f) * 10f, 0f);
                return;
            }
            if (!pickedUp)
            {
                // belly up, flopping
                float flop = Mathf.Abs(Mathf.Sin(Time.time * 5f));
                visual.localRotation = Quaternion.Euler(0f, 0f, 180f + Mathf.Sin(Time.time * 9f) * 20f);
                visual.localPosition = new Vector3(0f, 0.35f + flop * 0.25f, 0f);
            }
        }

        public override bool CanInteract(PlayerController player) => !pickedUp && Inventory.Items.Count < Inventory.Slots;

        public override void Interact(PlayerController player)
        {
            pickedUp = true;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            visual.gameObject.SetActive(false);
            Inventory.Add(ItemKind.Fish);
        }

        /// <summary>Released from the item bar while the player stands on the shore slope.</summary>
        public void Release(ShoreZone shore)
        {
            StartCoroutine(Swim(shore));
        }

        IEnumerator Swim(ShoreZone shore)
        {
            center = shore.swimCenter ? shore.swimCenter.position : shore.transform.position;
            radius = shore.swimRadius;
            Vector3 entry = shore.fishEntry ? shore.fishEntry.position : center;
            Vector3 startOnCircle = center + (entry - center).normalized * radius;
            startOnCircle.y = center.y;
            angle = Mathf.Atan2(startOnCircle.z - center.z, startOnCircle.x - center.x);

            transform.position = entry + Vector3.up * 1.2f;
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.gameObject.SetActive(true);
            transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)));
            if (shore.ripple) shore.Splash();
            // drop into the water with a happy little hop, then swim off along the circle
            yield return Tween.Move(transform, entry, 0.35f);
            yield return Tween.Move(transform, entry + Vector3.up * 0.7f, 0.2f);
            yield return Tween.Move(transform, startOnCircle, 0.6f);
            swimming = true;
        }
    }
}
