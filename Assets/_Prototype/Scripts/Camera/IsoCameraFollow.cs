using UnityEngine;
using UnityEngine.InputSystem;

namespace Prototype
{
    /// <summary>Orthographic isometric camera that smoothly follows the player; mouse wheel zooms.</summary>
    [RequireComponent(typeof(Camera))]
    public class IsoCameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 eulerAngles = new Vector3(30f, 225f, 0f);
        public float distance = 60f;
        public Vector3 targetOffset = new Vector3(0f, 1f, 0f);
        public float smoothTime = 0.25f;
        public float size = 9f;
        public float minSize = 5f;
        public float maxSize = 20f;

        Camera cam;
        Vector3 velocity;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = size;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            transform.rotation = Quaternion.Euler(eulerAngles);
        }

        void Start() => Snap();

        public void Snap()
        {
            if (!target) return;
            transform.position = Desired();
            velocity = Vector3.zero;
        }

        Vector3 Desired() => target.position + targetOffset - transform.forward * distance;

        void LateUpdate()
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    size = Mathf.Clamp(size - Mathf.Sign(scroll) * 1f, minSize, maxSize);
                }
            }
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, size, 10f * Time.deltaTime);

            if (!target) return;
            transform.rotation = Quaternion.Euler(eulerAngles);
            transform.position = Vector3.SmoothDamp(transform.position, Desired(), ref velocity, smoothTime);
        }
    }
}
