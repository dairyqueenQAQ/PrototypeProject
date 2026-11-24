using System.Collections.Generic;
using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>A background layer that moves at a fraction of the camera's speed (0 = fixed in the world, 1 = glued to the camera).</summary>
    public class Parallax
    {
        public Transform t;
        public Vector2 factor, offset;

        public void Apply(Vector3 cam)
        {
            t.position = new Vector3(cam.x * factor.x + offset.x, cam.y * factor.y + offset.y, 0f);
        }
    }

    /// <summary>
    /// Follows the active character with a little look-ahead, keeps the ground in the lower third and the view inside
    /// the map, and moves the parallax layers after itself so they never lag a frame.
    /// </summary>
    public class CameraFollow2D : MonoBehaviour
    {
        public Walker target;
        public Track track;
        public float minX, maxX;
        public float targetSize = 5.5f;
        /// <summary>When set, the camera looks here instead of at the target (cutscenes).</summary>
        public Vector2? focus;
        public readonly List<Parallax> layers = new List<Parallax>();

        Camera cam;
        Vector3 vel;
        float look;

        public Camera Cam => cam ? cam : (cam = GetComponent<Camera>());

        Vector3 Desired()
        {
            float size = Cam.orthographicSize;
            float half = size * Cam.aspect;
            Vector2 p;
            if (focus.HasValue) p = focus.Value;
            else
            {
                float x = target.x + look;
                p = new Vector2(x, track.GroundAt(target.x) + size * 0.3f);
            }
            p.x = Mathf.Clamp(p.x, minX + half, maxX - half);
            return new Vector3(p.x, p.y, -20f);
        }

        public void Snap()
        {
            Cam.orthographicSize = targetSize;
            look = target ? (target.facingRight ? 1.6f : -1.6f) : 0f;
            transform.position = Desired();
            vel = Vector3.zero;
            foreach (var l in layers) l.Apply(transform.position);
        }

        void LateUpdate()
        {
            if (target == null && !focus.HasValue) return;
            float dt = Time.deltaTime;
            if (target)
            {
                float want = Mathf.Abs(target.LastMoved) > 1e-4f ? (target.facingRight ? 1.6f : -1.6f) : look;
                look = Mathf.MoveTowards(look, want, dt * 1.5f);
            }
            Cam.orthographicSize = Mathf.Lerp(Cam.orthographicSize, targetSize, 1f - Mathf.Exp(-1.5f * dt));
            transform.position = Vector3.SmoothDamp(transform.position, Desired(), ref vel, 0.35f);
            foreach (var l in layers) l.Apply(transform.position);
        }
    }
}
