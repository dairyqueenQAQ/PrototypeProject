using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Prototype.Noodle
{
    /// <summary>
    /// Orbit camera around the bug. Click the game view to capture the mouse (move to look), Esc to release;
    /// holding the right button also looks around. Scroll to zoom. Pulls in when noodles get between it and the bug.
    /// Renders into a 9:16 portrait strip whatever the window shape.
    /// </summary>
    public class NoodleCamera : MonoBehaviour
    {
        public Transform target;
        public bool userControl = true;
        public float yaw, pitch = 38f, distance = 2.6f;
        public float minDist = 1.2f, maxDist = 5f;
        public float sensitivity = 0.12f;
        public LayerMask blockers = ~(1 << 2);   // everything except Ignore Raycast (the bug)

        Camera cam;
        float currentDist;
        Vector3 smoothTarget;
        bool scripted;

        public Camera Cam => cam;

        void Awake()
        {
            cam = GetComponent<Camera>();
            currentDist = distance;
        }

        public void SnapTo(Transform t, float yawDeg)
        {
            target = t;
            yaw = yawDeg;
            smoothTarget = t.position + Vector3.up * 0.12f;
            currentDist = distance;
            Place(1f);
        }

        public void SetScripted(bool on)
        {
            scripted = on;
            if (on) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; ClearOccluders(); }
        }

        void LateUpdate()
        {
            FitPortrait();
            if (scripted || target == null) return;

            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (userControl && mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && MouseInView(mouse))
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }

                if (Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    yaw += d.x * sensitivity;
                    pitch -= d.y * sensitivity;
                    pitch = Mathf.Clamp(pitch, -10f, 82f);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * 0.25f, minDist, maxDist);
            }

            Place(Time.deltaTime);
        }

        bool MouseInView(Mouse mouse)
        {
            Vector2 p = mouse.position.ReadValue();
            return cam.pixelRect.Contains(p);
        }

        void Place(float dt)
        {
            Vector3 want = target.position + Vector3.up * 0.12f;
            smoothTarget = Vector3.Lerp(smoothTarget, want, 1f - Mathf.Exp(-12f * dt));

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rot * Vector3.back;

            // The field is far too dense to pull the camera in (it would sit on the bug's back), so instead the
            // noodles between the camera and the bug turn invisible (they still cast shadows).
            currentDist = Mathf.Lerp(currentDist, distance, 1f - Mathf.Exp(-8f * dt));
            transform.position = smoothTarget + back * currentDist;
            transform.rotation = rot;
            HideOccluders();
        }

        readonly HashSet<Renderer> hidden = new HashSet<Renderer>();
        readonly HashSet<Renderer> hitNow = new HashSet<Renderer>();
        readonly RaycastHit[] hits = new RaycastHit[64];

        void HideOccluders()
        {
            hitNow.Clear();
            if (target != null)
            {
                Vector3 from = transform.position;
                Vector3 to = smoothTarget;
                Vector3 dir = to - from;
                float len = dir.magnitude;
                if (len > 0.01f)
                {
                    int count = Physics.SphereCastNonAlloc(from - dir / len * 0.05f, 0.09f, dir / len, hits, len - 0.12f, blockers, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < count; i++)
                    {
                        var r = hits[i].collider.GetComponent<Renderer>();
                        if (r != null) hitNow.Add(r);
                    }
                }
            }
            foreach (var r in hitNow)
                if (hidden.Add(r)) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            hidden.RemoveWhere(r =>
            {
                if (r == null) return true;
                if (hitNow.Contains(r)) return false;
                r.shadowCastingMode = ShadowCastingMode.On;
                return true;
            });
        }

        public void ClearOccluders()
        {
            hitNow.Clear();
            foreach (var r in hidden) if (r != null) r.shadowCastingMode = ShadowCastingMode.On;
            hidden.Clear();
        }

        /// <summary>Letterbox the camera into a 9:16 portrait rectangle.</summary>
        public void FitPortrait()
        {
            if (cam == null) return;
            float target = 9f / 16f;
            float screen = (float)Screen.width / Mathf.Max(1, Screen.height);
            if (screen > target)
            {
                float w = target / screen;
                cam.rect = new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            else
            {
                float h = screen / target;
                cam.rect = new Rect(0f, (1f - h) * 0.5f, 1f, h);
            }
        }
    }
}
