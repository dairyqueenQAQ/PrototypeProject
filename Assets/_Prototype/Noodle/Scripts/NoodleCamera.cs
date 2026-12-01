using UnityEngine;
using UnityEngine.InputSystem;

namespace Prototype.Noodle
{
    /// <summary>
    /// First-person view. Click the game view to capture the mouse (move to look), Esc to release; holding the right
    /// button also looks around. <see cref="tilt"/> leans the whole view in a fixed world direction, the way it would
    /// if the thing you are standing on were tipping over: turning around turns a roll into a pitch.
    /// Renders into a 16:9 landscape frame whatever the window shape.
    /// </summary>
    public class NoodleCamera : MonoBehaviour
    {
        public NoodlePlayer target;
        public bool userControl = true;
        public float yaw, pitch = RestPitch;
        public float sensitivity = 0.1f;
        public Vector2 tilt;                     // degrees; (x, z) world direction the view leans towards

        const float RestPitch = 12f;

        Camera cam;
        bool scripted;
        float turnTo, turnLeft;

        public Camera Cam => cam;

        void Awake()
        {
            cam = GetComponent<Camera>();
        }

        public void SnapTo(NoodlePlayer t, float yawDeg)
        {
            target = t;
            yaw = yawDeg;
            pitch = RestPitch;
            Place();
        }

        /// <summary>Swing the view round to a heading (after a respawn, so you face the way on).</summary>
        public void FaceTowards(Vector3 worldDir)
        {
            worldDir.y = 0f;
            if (worldDir.sqrMagnitude < 1e-4f) return;
            turnTo = Mathf.Atan2(worldDir.x, worldDir.z) * Mathf.Rad2Deg;
            turnLeft = 0.35f;
        }

        public void SetScripted(bool on)
        {
            scripted = on;
            if (on) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        void LateUpdate()
        {
            FitFrame();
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
                    pitch = Mathf.Clamp(pitch - d.y * sensitivity, -80f, 85f);
                }
            }

            if (turnLeft > 0f)
            {
                turnLeft -= Time.deltaTime;
                float k = 1f - Mathf.Exp(-12f * Time.deltaTime);
                yaw = Mathf.LerpAngle(yaw, turnTo, k);
                pitch = Mathf.Lerp(pitch, RestPitch, k);
            }

            Place();
        }

        bool MouseInView(Mouse mouse) => cam.pixelRect.Contains(mouse.position.ReadValue());

        void Place()
        {
            transform.position = target.EyePosition;
            transform.rotation = TiltRotation() * Quaternion.Euler(pitch, yaw, 0f);
        }

        Quaternion TiltRotation()
        {
            float angle = tilt.magnitude;
            if (angle < 0.001f) return Quaternion.identity;
            Vector3 dir = new Vector3(tilt.x, 0f, tilt.y) / angle;
            return Quaternion.AngleAxis(angle, Vector3.Cross(Vector3.up, dir));
        }

        /// <summary>Letterbox the camera into a 16:9 rectangle.</summary>
        public void FitFrame()
        {
            if (cam == null) return;
            const float target = NoodleTuning.Aspect;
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
