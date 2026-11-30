using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>
    /// Puzzle 2: a lever on a post. A pan hangs from its near end and a heavy gate from its far end.
    /// Sand poured into the pan tips the beam: the pan sinks and the gate rises by the same distance.
    /// When the pan holds `need` sand the gate is fully up and the path is open.
    /// </summary>
    public class BalanceGate : MonoBehaviour
    {
        public float pivotX, groundY;
        public float postHeight = 3.2f, halfLength = 2.6f, maxAngle = 15f, panRope = 2.25f;
        public float gateWidth = 0.6f, gateHeight = 2.0f;
        public float need = 18f;
        public float loaded;
        public bool Done { get; private set; }

        Transform beam, pan, panSand, gate;
        LineRenderer ropeA, ropeB, ropeGate;
        float angle, angleVel;
        float gateRope;
        float strain; // the beam creaks while sand goes in, but the gate does not move until the pan is full

        public float GateX => pivotX + halfLength * Mathf.Cos(maxAngle * Mathf.Deg2Rad);
        public float GateLeftEdge => GateX - gateWidth * 0.5f;
        public float PanX => pivotX - halfLength * Mathf.Cos(maxAngle * Mathf.Deg2Rad);
        Vector2 Pivot => new Vector2(pivotX, groundY + postHeight);
        float Fill => Mathf.Clamp01(loaded / need);
        // the gate stays shut while the pan fills and only swings fully open the moment the last of the sand goes in
        float TargetAngle => Done ? maxAngle : -maxAngle;

        public void Build(float pivot, float ground, float needSand, Material lineMat)
        {
            pivotX = pivot;
            groundY = ground;
            need = needSand;
            transform.position = Vector3.zero;
            gateRope = postHeight - halfLength * Mathf.Sin(maxAngle * Mathf.Deg2Rad);

            Make("Post", Paint.BalancePost(postHeight), Z.Post, new Vector3(pivotX, groundY, 0f));
            beam = Make("Beam", Paint.Beam(halfLength * 2f), Z.Beam, Pivot).transform;
            pan = Make("Pan", Paint.Pan(), Z.Pan, Vector3.zero).transform;
            panSand = Make("PanSand", Paint.PanSand(), Z.Pan + 1, Vector3.zero).transform;
            panSand.SetParent(pan, false);
            panSand.localPosition = new Vector3(0f, -0.02f, 0f);
            panSand.gameObject.SetActive(false);
            gate = Make("Gate", Paint.Gate(gateWidth, gateHeight), Z.Gate, Vector3.zero).transform;
            float postH = gateHeight + 0.9f;
            Make("GatePostL", Paint.GatePost(postH), Z.Gate - 1, new Vector3(GateX - gateWidth * 0.5f - 0.1f, groundY, 0f));
            Make("GatePostR", Paint.GatePost(postH), Z.Gate - 1, new Vector3(GateX + gateWidth * 0.5f + 0.1f, groundY, 0f));

            ropeA = Rope("RopeA", lineMat);
            ropeB = Rope("RopeB", lineMat);
            ropeGate = Rope("RopeGate", lineMat);

            angle = TargetAngle;
            Pose();
        }

        SpriteRenderer Make(string name, Sprite s, int order, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        LineRenderer Rope(string name, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.positionCount = 2;
            lr.widthMultiplier = 0.025f;
            lr.startColor = lr.endColor = Pal.Ink;
            lr.sortingOrder = Z.Rope;
            lr.useWorldSpace = true;
            lr.numCapVertices = 2;
            return lr;
        }

        /// <summary>Where poured sand should land right now.</summary>
        public Vector2 PourTarget => (Vector2)pan.position + new Vector2(0f, 0.05f + 0.15f * Fill);

        public float Accept(float amount)
        {
            if (Done) return 0f;
            float a = Mathf.Min(amount, need - loaded);
            loaded += a;
            if (a > 0f) strain = 1f;
            if (loaded >= need - 0.001f) Done = true;
            return a;
        }

        public void SetLoadedInstant()
        {
            loaded = need;
            Done = true;
            angle = TargetAngle;
            angleVel = 0f;
            Pose();
        }

        void Update()
        {
            // a damped spring so the beam settles with a little wobble
            float dt = Time.deltaTime;
            // stiff once it is free, so it snaps open with a short bounce
            float k = Done ? 420f : 40f, damp = Done ? 9f : 6f;
            angleVel += (TargetAngle - angle) * k * dt;
            angleVel *= Mathf.Exp(-damp * dt);
            angle += angleVel * dt;
            strain = Mathf.MoveTowards(strain, 0f, dt * 3f);
            Pose();
        }

        void Pose()
        {
            float rad = angle * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            Vector2 left = Pivot - dir * halfLength, right = Pivot + dir * halfLength;
            beam.position = Pivot;
            float creak = Done ? 0f : strain * Fill * 0.8f * Mathf.Sin(Time.time * 47f);
            beam.rotation = Quaternion.Euler(0f, 0f, angle + creak);

            var panPos = new Vector2(left.x, Mathf.Max(left.y - panRope, groundY + 0.27f));
            pan.position = panPos;
            ropeA.SetPosition(0, left);
            ropeA.SetPosition(1, panPos + new Vector2(-0.5f, 0.02f));
            ropeB.SetPosition(0, left);
            ropeB.SetPosition(1, panPos + new Vector2(0.5f, 0.02f));

            float gateBottom = Done ? Mathf.Max(groundY, right.y - gateRope) : groundY;
            gate.position = new Vector3(GateX, gateBottom, 0f);
            ropeGate.SetPosition(0, right);
            ropeGate.SetPosition(1, new Vector2(GateX, gateBottom + gateHeight));

            panSand.gameObject.SetActive(loaded > 0.05f);
            float s = Mathf.Lerp(0.25f, 1f, Fill);
            panSand.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>How far the gate's bottom is off the ground.</summary>
        public float GateGap => gate.position.y - groundY;
    }
}
