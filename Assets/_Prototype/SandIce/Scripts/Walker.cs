using System.Collections.Generic;
using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>
    /// Legless movement shared by both characters: they scoot along the ground with little hops, squash and lean
    /// into the direction they move, and slow down going uphill. No physics; feet are always on Track.GroundAt(x).
    /// Hierarchy: this (feet position) → scaler (body size) → wobble (squash, hop, lean) → sprite.
    /// </summary>
    public class Walker : MonoBehaviour
    {
        public Track track;
        public float x;
        public bool facingRight = true;
        public float speed = 2.6f;
        public float uphillSlow = 0.55f;
        /// <summary>Uniform body size (the sand person shrinks as he loses sand).</summary>
        public float size = 1f;
        public float baseHalfWidth = 0.5f;
        public float baseHeight = 1.5f;
        public float minX = -1000f, maxX = 1000f;

        /// <summary>Set to 1 to make the body flinch (a chunk of sand just fell off); decays by itself.</summary>
        public float squashKick;

        public SpriteRenderer Renderer { get; private set; }
        public float LastMoved { get; private set; }
        public Blocker BlockedBy { get; private set; }
        public float HalfWidth => baseHalfWidth * size;
        public float Height => baseHeight * size;

        Transform scaler, wobble;
        float phase, moveBlend, idleT;

        /// <summary>
        /// Something worn on the body (button eyes, a pine cone hat). It rides along with the body's hop and lean
        /// but is never scaled: when the body shrinks, the props stay full size and look bigger and bigger on him.
        /// </summary>
        class Prop
        {
            public SpriteRenderer sr;
            /// <summary>Where it sits, in unscaled body units, for the current body size.</summary>
            public System.Func<float, Vector2> anchor;
            public float tilt;
        }

        readonly List<Prop> props = new List<Prop>();

        public void Init(Track t, Sprite sprite, int order, float halfWidth, float height)
        {
            track = t;
            baseHalfWidth = halfWidth;
            baseHeight = height;
            scaler = new GameObject("Scaler").transform;
            scaler.SetParent(transform, false);
            wobble = new GameObject("Wobble").transform;
            wobble.SetParent(scaler, false);
            var body = new GameObject("Body");
            body.transform.SetParent(wobble, false);
            Renderer = body.AddComponent<SpriteRenderer>();
            Renderer.sprite = sprite;
            Renderer.sortingOrder = order;
            idleT = Random.value * 10f;
            Place();
        }

        public SpriteRenderer AddProp(string name, Sprite sprite, System.Func<float, Vector2> anchor, int order, float tilt = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            props.Add(new Prop { sr = sr, anchor = anchor, tilt = tilt });
            PlaceProps();
            return sr;
        }

        void PlaceProps()
        {
            if (wobble == null) return;
            float f = facingRight ? 1f : -1f;
            foreach (var p in props)
            {
                var a = p.anchor(Mathf.Max(size, 0.01f));
                p.sr.transform.position = wobble.TransformPoint(new Vector3(a.x * f, a.y, 0f));
                p.sr.transform.rotation = wobble.rotation * Quaternion.Euler(0f, 0f, p.tilt * f);
                p.sr.transform.localScale = Vector3.one;
                p.sr.flipX = !facingRight;
            }
        }

        /// <summary>World position of a point on the body, given in unscaled body units (e.g. the arm).</summary>
        public Vector3 BodyPoint(float bx, float by)
        {
            float f = facingRight ? 1f : -1f;
            return transform.position + new Vector3(bx * f * size, by * size, 0f);
        }

        public void Place()
        {
            transform.position = new Vector3(x, track.GroundAt(x), 0f);
        }

        public void Teleport(float nx, bool faceRight)
        {
            x = nx;
            facingRight = faceRight;
            Place();
            Animate(0f, 0f, false);
        }

        /// <summary>One frame of walking. axis is -1..1 (0 when the player has no control).</summary>
        public void Tick(float axis, float dt)
        {
            float vx = axis * speed;
            if (Mathf.Abs(axis) > 0.01f) facingRight = axis > 0f;

            float uphill = track.SlopeAt(x) * Mathf.Sign(vx);
            if (uphill > 0f) vx *= Mathf.Lerp(1f, uphillSlow, Mathf.Clamp01(uphill / 0.32f));
            // a smaller body takes smaller "steps", but never so small that the end drags
            vx *= Mathf.Lerp(0.75f, 1f, Mathf.Clamp01(size));

            float nx = x + vx * dt;
            BlockedBy = null;
            float hw = HalfWidth;
            foreach (var b in track.blockers)
            {
                if (b.closed == null || !b.closed()) continue;
                if (b.dir > 0 && vx > 0f && x + hw <= b.x + 0.001f && nx + hw > b.x)
                {
                    nx = b.x - hw;
                    BlockedBy = b;
                }
                else if (b.dir < 0 && vx < 0f && x - hw >= b.x - 0.001f && nx - hw < b.x)
                {
                    nx = b.x + hw;
                    BlockedBy = b;
                }
            }
            nx = Mathf.Clamp(nx, minX, maxX);
            LastMoved = nx - x;
            x = nx;
            Place();
            Animate(dt, Mathf.Abs(LastMoved), Mathf.Abs(LastMoved) > 1e-4f);
        }

        /// <summary>Idle animation only (cutscenes, no control).</summary>
        public void Idle(float dt)
        {
            LastMoved = 0f;
            Animate(dt, 0f, false);
        }

        void Animate(float dt, float moved, bool moving)
        {
            moveBlend = Mathf.MoveTowards(moveBlend, moving ? 1f : 0f, dt * 7f);
            phase += moved * 6.5f / Mathf.Max(size, 0.3f);
            idleT += dt;
            squashKick = Mathf.MoveTowards(squashKick, 0f, dt * 3.5f);

            float hop = moveBlend * Mathf.Abs(Mathf.Sin(phase)) * 0.07f;
            float sq = moveBlend * Mathf.Sin(phase * 2f) * 0.05f + (1f - moveBlend) * Mathf.Sin(idleT * 2.3f) * 0.018f;
            float kick = Mathf.Sin(squashKick * Mathf.PI) * squashKick;

            wobble.localPosition = new Vector3(0f, hop, 0f);
            wobble.localScale = new Vector3(1f + sq + kick * 0.22f, 1f - sq - kick * 0.3f, 1f);
            wobble.localRotation = Quaternion.Euler(0f, 0f, -(facingRight ? 1f : -1f) * moveBlend * 5f);
            scaler.localScale = new Vector3(size, size, 1f);
            Renderer.flipX = !facingRight;
            PlaceProps();
        }

        void LateUpdate()
        {
            // the body can shrink between walker ticks (pouring, the last drain); keep the props on it
            if (props.Count > 0)
            {
                scaler.localScale = new Vector3(size, size, 1f);
                PlaceProps();
            }
        }
    }
}
