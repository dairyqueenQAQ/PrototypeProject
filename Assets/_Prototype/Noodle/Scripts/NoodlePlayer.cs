using UnityEngine;
using UnityEngine.InputSystem;
using T = Prototype.Noodle.NoodleTuning;

namespace Prototype.Noodle
{
    /// <summary>
    /// The player, seen only from the inside: no body, so nothing gives away who (or what) you are.
    /// View-relative WASD, Space to jump, Space again in the air for one more hop.
    /// Thin noodles (under 3 cells across) are too narrow to stand on: you slip off them and can't jump from them.
    /// Rides along when the noodle underfoot bobs, sinks or leans.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class NoodlePlayer : MonoBehaviour
    {
        public NoodleCamera rig;                 // gives the walking direction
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
        public int Respawns { get; private set; }

        /// <summary>Where you see from, including the step bob and the dip when you land.</summary>
        public Vector3 EyePosition => transform.position + Vector3.up * (T.EyeHeight + stepBob - dip * 0.12f);

        CharacterController cc;
        Vector3 vel;
        int airJumpsLeft;
        float coyote, jumpBuffer, dip, stepBob, walkPhase;
        bool slipping;
        Vector3 slipDir;

        // ground riding
        NoodlePillar rideOn;
        Vector3 rideLocal;

        // contact gathered during Move()
        NoodlePillar hitGround;

        Transform landingSpot;

        public static NoodlePlayer Create(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Player");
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
            var p = go.AddComponent<NoodlePlayer>();

            p.landingSpot = NoodleArt.Prim(PrimitiveType.Cylinder, "LandingSpot", null, Vector3.zero, Vector3.one * 0.2f,
                NoodleArt.Transparent("Blob", new Color(0.12f, 0.1f, 0.08f, 0.45f), 0f)).transform;
            p.landingSpot.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.landingSpot.gameObject.layer = 2;
            return p;
        }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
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
            TimeOffRoute = 0f;
            Respawns++;
            dip = 0.6f;
        }

        public void SetCheckpoint(NoodlePillar p) => Checkpoint = p;

        /// <summary>The ending takes over: no more input, physics or landing spot.</summary>
        public void Freeze()
        {
            controlEnabled = false;
            cc.enabled = false;
            if (landingSpot != null) landingSpot.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!cc.enabled) return;
            float dt = Time.deltaTime;
            var kb = Keyboard.current;

            // 1) ride the noodle we stand on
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

            Quaternion heading = Quaternion.Euler(0f, rig != null ? rig.yaw : 0f, 0f);
            Vector3 wish = heading * new Vector3(move.x, 0f, move.y) * T.MoveSpeed;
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
                    coyote = 0f; jumpBuffer = 0f;
                    Grounded = false; rideOn = null;
                }
                else if (!Grounded && airJumpsLeft > 0)
                {
                    vel.y = T.JumpVel(T.AirJumpHeight);
                    airJumpsLeft--; jumpBuffer = 0f;
                }
            }

            vel.y -= T.Gravity * dt;
            if (vel.y < -14f) vel.y = -14f;
            vel.x = hv.x; vel.z = hv.z;

            // 5) move and read contacts
            hitGround = null;
            float fallSpeed = -vel.y;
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
                    if (slipDir.sqrMagnitude < 1e-4f) slipDir = heading * Vector3.forward;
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
                    if (!wasGrounded) dip = Mathf.Max(dip, Mathf.Clamp01(fallSpeed / 6f));
                    if (g != null)
                    {
                        rideOn = g;
                        rideLocal = g.transform.InverseTransformPoint(transform.position);
                        Ground = g.anchor != null ? g.anchor : g;
                        if (Ground.routeIndex >= 0 && (Checkpoint == null || Ground.routeIndex >= Checkpoint.routeIndex)) Checkpoint = Ground;
                    }
                }
            }
            else
            {
                Grounded = false;
                if (!below) rideOn = null;
            }

            // standing somewhere off the path, or wedged between thin noodles
            bool offRoute = !Grounded || (Ground != null && Ground.routeIndex < 0 && Ground.kind != PillarKind.Wedge);
            TimeOffRoute = offRoute ? TimeOffRoute + dt : 0f;

            // 6) fell too far below the last checkpoint
            if (Checkpoint != null && (transform.position.y < Checkpoint.TopCenter.y - 3f || transform.position.y < killY)) RespawnAtCheckpoint();

            // 7) head motion
            dip = Mathf.MoveTowards(dip, 0f, dt * 3f);
            float speed01 = Grounded ? Mathf.Clamp01(hv.magnitude / T.MoveSpeed) : 0f;
            walkPhase += dt * speed01 * 13f;
            stepBob = Mathf.Lerp(stepBob, Mathf.Sin(walkPhase) * 0.008f * speed01, 1f - Mathf.Exp(-14f * dt));
        }

        /// <summary>A soft dark spot straight below while in the air, so you can judge where you'll land.</summary>
        void LateUpdate()
        {
            if (landingSpot == null || !cc.enabled) return;
            RaycastHit hit = default;
            bool show = !Grounded && Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, out hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            landingSpot.gameObject.SetActive(show);
            if (!show) return;
            float h = transform.position.y - hit.point.y;
            float s = Mathf.Lerp(0.2f, 0.12f, Mathf.Clamp01(h / 3f));
            landingSpot.position = hit.point + hit.normal * 0.004f;
            landingSpot.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
            landingSpot.localScale = new Vector3(s, 0.001f, s);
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
    }
}
