using UnityEngine;
using UnityEngine.InputSystem;
using T = Prototype.Noodle.NoodleTuning;

namespace Prototype.Noodle
{
    /// <summary>
    /// The little bug. Camera-relative WASD, Space to jump, Space again in the air for one more hop.
    /// Thin noodles (under 3 cells across) are too narrow to stand on: the bug slips off them and can't jump from them.
    /// Rides along when the noodle under it leans.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class BugController : MonoBehaviour
    {
        public Transform cam;
        public bool controlEnabled = true;
        public float killY = -999f;              // falling below this (the water) sends you back

        // debug autopilot (driven by NoodleGame)
        [System.NonSerialized] public bool autopilot;
        [System.NonSerialized] public Vector3 autoWish;
        [System.NonSerialized] public bool autoJump;

        public float VerticalSpeed => vel.y;
        public int AirJumpsLeft => airJumpsLeft;

        public NoodlePillar Ground { get; private set; }
        public NoodlePillar Checkpoint { get; private set; }
        public bool Grounded { get; private set; }
        public float TimeOffRoute { get; private set; }

        CharacterController cc;
        Transform visual, body;
        Transform[] legs;
        Vector3 vel;
        int airJumpsLeft;
        float coyote, jumpBuffer, squash, walkPhase;
        bool slipping;
        Vector3 slipDir;

        // ground riding
        NoodlePillar rideOn;
        Vector3 rideLocal;

        // contact gathered during Move()
        NoodlePillar hitGround;

        Transform blob;

        public static BugController Create(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Bug");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var cc = go.AddComponent<CharacterController>();
            cc.radius = 0.11f;
            cc.height = 0.24f;
            cc.center = new Vector3(0f, 0.12f, 0f);
            cc.skinWidth = 0.012f;
            cc.stepOffset = 0.06f;
            cc.slopeLimit = 55f;
            cc.minMoveDistance = 0f;
            var bug = go.AddComponent<BugController>();
            bug.BuildVisual();
            return bug;
        }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
        }

        void BuildVisual()
        {
            var dark = NoodleArt.Opaque("BugDark", NoodleArt.BugBody, 0.35f);
            var shell = NoodleArt.Opaque("BugShell", NoodleArt.BugShell, 0.75f);

            blob = NoodleArt.Prim(PrimitiveType.Cylinder, "LandingSpot", null, Vector3.zero, Vector3.one * 0.2f,
                NoodleArt.Transparent("Blob", new Color(0.12f, 0.1f, 0.08f, 0.45f), 0f)).transform;
            blob.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            blob.gameObject.layer = 2;

            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            body = new GameObject("Body").transform;
            body.SetParent(visual, false);
            body.localPosition = new Vector3(0f, 0.075f, 0f);

            NoodleArt.Prim(PrimitiveType.Sphere, "Abdomen", body, new Vector3(0f, 0.01f, -0.045f), new Vector3(0.15f, 0.1f, 0.19f), shell);
            NoodleArt.Prim(PrimitiveType.Sphere, "Thorax", body, new Vector3(0f, 0.005f, 0.05f), new Vector3(0.1f, 0.075f, 0.08f), dark);
            NoodleArt.Prim(PrimitiveType.Sphere, "Head", body, new Vector3(0f, 0.015f, 0.1f), new Vector3(0.075f, 0.065f, 0.065f), dark);
            // a pale stripe down the back so you can read its facing
            NoodleArt.Prim(PrimitiveType.Cube, "Stripe", body, new Vector3(0f, 0.058f, -0.04f), new Vector3(0.012f, 0.01f, 0.15f),
                NoodleArt.Opaque("BugStripe", new Color(0.85f, 0.8f, 0.7f), 0.3f));
            for (int s = -1; s <= 1; s += 2)
            {
                var ant = NoodleArt.Prim(PrimitiveType.Cylinder, "Antenna", body, new Vector3(0.022f * s, 0.06f, 0.15f), new Vector3(0.008f, 0.04f, 0.008f), dark);
                ant.transform.localRotation = Quaternion.Euler(50f, 25f * s, 0f);
            }

            // six jointed legs: a thigh reaching out and up, a shin angling down to the ground
            legs = new Transform[6];
            for (int i = 0; i < 6; i++)
            {
                int s = i < 3 ? -1 : 1;
                int row = i % 3;
                float z = 0.055f - row * 0.045f;
                var pivot = new GameObject("LegPivot").transform;
                pivot.SetParent(body, false);
                pivot.localPosition = new Vector3(0.035f * s, -0.005f, z);
                pivot.localRotation = Quaternion.Euler(0f, (row - 1) * -28f * s, 0f);   // fan front/back

                const float thigh = 0.05f, shin = 0.085f, thick = 0.007f;
                var knee = new GameObject("Knee").transform;
                knee.SetParent(pivot, false);
                // thigh: cylinder points along local y, so tip it out sideways and a little up
                var t = NoodleArt.Prim(PrimitiveType.Cylinder, "Thigh", pivot, Vector3.zero, new Vector3(thick, thigh * 0.5f, thick), dark).transform;
                Vector3 thighDir = new Vector3(s * Mathf.Cos(25f * Mathf.Deg2Rad), Mathf.Sin(25f * Mathf.Deg2Rad), 0f);
                t.localRotation = Quaternion.FromToRotation(Vector3.up, thighDir);
                t.localPosition = thighDir * thigh * 0.5f;
                knee.localPosition = thighDir * thigh;
                // shin: from the knee down and slightly out to the floor
                Vector3 shinDir = new Vector3(s * 0.6f, -1f, 0f).normalized;
                var sh = NoodleArt.Prim(PrimitiveType.Cylinder, "Shin", knee, Vector3.zero, new Vector3(thick * 0.85f, shin * 0.5f, thick * 0.85f), dark).transform;
                sh.localRotation = Quaternion.FromToRotation(Vector3.up, shinDir);
                sh.localPosition = shinDir * shin * 0.5f;
                legs[i] = pivot;
            }
        }

        public void Teleport(Vector3 pos)
        {
            cc.enabled = false;
            transform.position = pos;
            cc.enabled = true;
            vel = Vector3.zero;
            rideOn = null;
            slipping = false;
        }

        public void RespawnAtCheckpoint()
        {
            if (Checkpoint == null) return;
            Teleport(Checkpoint.TopCenter + Vector3.up * 0.08f);
            squash = 0.4f;
        }

        public void SetCheckpoint(NoodlePillar p) => Checkpoint = p;

        void Update()
        {
            if (!cc.enabled) return;
            float dt = Time.deltaTime;
            var kb = Keyboard.current;

            // 1) ride the noodle we stand on (it may be leaning)
            if (rideOn != null && Grounded)
            {
                Vector3 now = rideOn.transform.TransformPoint(rideLocal);
                Vector3 delta = now - transform.position;
                if (delta.sqrMagnitude > 1e-8f && delta.sqrMagnitude < 0.25f) cc.Move(delta);
            }

            // 2) input
            Vector2 move = Vector2.zero;
            bool jumpPressed = false;
            if (controlEnabled && kb != null)
            {
                if (kb.wKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed) move.x -= 1f;
                jumpPressed = kb.spaceKey.wasPressedThisFrame;
            }
            if (move.sqrMagnitude > 1f) move.Normalize();

            Vector3 fwd = Vector3.forward, right = Vector3.right;
            if (cam != null)
            {
                fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(cam.up, Vector3.up).normalized;
                right = Vector3.Cross(Vector3.up, fwd);
            }
            Vector3 wish = (fwd * move.y + right * move.x) * T.MoveSpeed;
            if (autopilot && controlEnabled)
            {
                wish = Vector3.ClampMagnitude(autoWish, 1f) * T.MoveSpeed;
                if (autoJump) jumpPressed = true;
                autoJump = false;
            }

            // 3) horizontal velocity
            float accel = Grounded ? 26f : 22f;   // plenty of air control
            Vector3 hv = new Vector3(vel.x, 0f, vel.z);
            hv = Vector3.MoveTowards(hv, wish, accel * dt);
            if (slipping) hv = Vector3.MoveTowards(hv, slipDir * 1.6f, 30f * dt);

            // 4) jumping
            if (jumpPressed) jumpBuffer = 0.2f;
            jumpBuffer -= dt;
            coyote -= dt;

            if (jumpBuffer > 0f)
            {
                if (coyote > 0f && !slipping)
                {
                    vel.y = T.JumpVel(T.JumpHeight);
                    coyote = 0f; jumpBuffer = 0f; squash = -0.35f;
                    Grounded = false; rideOn = null;
                }
                else if (!Grounded && airJumpsLeft > 0)
                {
                    vel.y = T.JumpVel(T.AirJumpHeight);
                    airJumpsLeft--; jumpBuffer = 0f; squash = -0.3f;
                }
            }

            vel.y -= T.Gravity * dt;
            if (vel.y < -14f) vel.y = -14f;
            vel.x = hv.x; vel.z = hv.z;

            // 5) move and read contacts
            hitGround = null;
            var flags = cc.Move(vel * dt);
            bool below = (flags & CollisionFlags.Below) != 0;
            if ((flags & CollisionFlags.Above) != 0 && vel.y > 0f) vel.y = 0f;

            bool wasGrounded = Grounded;
            slipping = false;
            if (below && vel.y <= 0.01f)
            {
                var g = hitGround;
                if (g != null && !g.landable)
                {
                    // too narrow: slide off, no jump from here
                    slipping = true;
                    Vector3 top = g.TopCenter;
                    slipDir = transform.position - top; slipDir.y = 0f;
                    if (slipDir.sqrMagnitude < 1e-4f) slipDir = transform.forward;
                    slipDir.Normalize();
                    Grounded = false;
                    vel.y = -1f;
                }
                else
                {
                    Grounded = true;
                    vel.y = -1.5f; // keep pressed into the ground
                    coyote = 0.16f;
                    airJumpsLeft = 1;
                    if (!wasGrounded) squash = 0.35f;
                    if (g != null)
                    {
                        rideOn = g;
                        rideLocal = g.transform.InverseTransformPoint(transform.position);
                        Ground = g;
                        if (g.routeIndex >= 0 && (Checkpoint == null || g.routeIndex >= Checkpoint.routeIndex)) Checkpoint = g;
                    }
                }
            }
            else
            {
                Grounded = false;
                if (!below) rideOn = null;
            }

            if (Grounded && Ground != null && Ground.routeIndex < 0 && Ground.kind != PillarKind.Wedge) TimeOffRoute += dt;
            else if (Grounded) TimeOffRoute = 0f;

            // 6) fell too far below the last checkpoint
            if (Checkpoint != null && (transform.position.y < Checkpoint.TopCenter.y - 3f || transform.position.y < killY)) RespawnAtCheckpoint();

            Animate(dt, hv);
        }

        /// <summary>A soft dark spot straight below the bug, so you can judge where you'll land.</summary>
        void LateUpdate()
        {
            if (blob == null) return;
            RaycastHit hit = default;
            bool show = cc.enabled && Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, out hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            blob.gameObject.SetActive(show);
            if (!show) return;
            float h = transform.position.y - hit.point.y;
            float s = Mathf.Lerp(0.2f, 0.12f, Mathf.Clamp01(h / 3f));
            blob.position = hit.point + hit.normal * 0.004f;
            blob.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
            blob.localScale = new Vector3(s, 0.001f, s);
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y > 0.5f)
            {
                var p = hit.collider.GetComponent<NoodlePillar>();
                if (p != null)
                {
                    // prefer a landable contact if we touch several
                    if (hitGround == null || (!hitGround.landable && p.landable)) hitGround = p;
                }
            }
        }

        void Animate(float dt, Vector3 hv)
        {
            if (visual == null) return;
            Vector3 flat = new Vector3(hv.x, 0f, hv.z);
            if (flat.sqrMagnitude > 0.04f)
            {
                Quaternion want = Quaternion.LookRotation(flat.normalized, Vector3.up);
                visual.rotation = Quaternion.Slerp(visual.rotation, want, 1f - Mathf.Exp(-14f * dt));
            }

            squash = Mathf.MoveTowards(squash, 0f, dt * 2.5f);
            float sq = squash;
            body.localScale = new Vector3(1f + sq * 0.5f, 1f - sq, 1f + sq * 0.3f);

            float speed = flat.magnitude;
            walkPhase += dt * speed * 28f;
            for (int i = 0; i < legs.Length; i++)
            {
                int s = i < 3 ? -1 : 1;
                int row = i % 3;
                // tripod gait: legs 0,2,4 vs 1,3,5
                float ph = walkPhase + ((i % 2 == 0) == (i < 3) ? 0f : Mathf.PI);
                float swing = Grounded ? Mathf.Sin(ph) * 22f * Mathf.Clamp01(speed) : 0f;
                float lift = Grounded ? Mathf.Max(0f, Mathf.Cos(ph)) * 12f * Mathf.Clamp01(speed) : -18f; // tuck in the air
                legs[i].localRotation = Quaternion.Euler(0f, (row - 1) * -28f * s + swing, lift * s);
            }
        }

        /// <summary>Scripted control for the ending: the bug hops to <paramref name="target"/> along an arc.</summary>
        public System.Collections.IEnumerator HopTo(Transform target, float duration, float arc)
        {
            controlEnabled = false;
            cc.enabled = false;
            Vector3 a = transform.position;
            squash = 0.4f;
            float t = 0f;
            yield return new WaitForSeconds(0.25f);
            squash = -0.4f;
            while (t < 1f)
            {
                t += Time.deltaTime / duration;
                float k = Mathf.Clamp01(t);
                Vector3 b = target.position;
                Vector3 p = Vector3.Lerp(a, b, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arc);
                Vector3 dir = b - a; dir.y = 0f;
                if (dir.sqrMagnitude > 1e-4f) visual.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                transform.position = p;
                Animate(Time.deltaTime, Vector3.zero);
                yield return null;
            }
            transform.SetParent(target, true);
            transform.localPosition = new Vector3(0f, -0.08f, 0f);
        }
    }
}
