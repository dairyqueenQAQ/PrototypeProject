using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace Prototype
{
    /// <summary>
    /// Click-to-move capsule: walks on the NavMesh, walks up to clicked interactables and uses them,
    /// carries the small fish / the water bottle, rides helpers, and climbs NavMeshLinks (the grown vine).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        public Camera cam;
        public Transform carryAnchor;
        public float climbSpeed = 1.6f;

        NavMeshAgent agent;
        Interactable target;
        int targetRetries;
        Coroutine linkRoutine;
        int lockCount;
        Transform homeParent;
        Transform clickMarker;
        Interactable hovered;

        public NavMeshAgent Agent => agent;
        public bool IsLocked => lockCount > 0;
        public Carriable Carried { get; private set; }
        public Interactable Hovered => hovered;

        void Awake()
        {
            Instance = this;
            agent = GetComponent<NavMeshAgent>();
            agent.autoTraverseOffMeshLink = false;
            homeParent = transform.parent;
            if (!cam) cam = Camera.main;
            CreateClickMarker();
        }

        void Update()
        {
            if (agent.enabled && agent.isOnOffMeshLink && linkRoutine == null)
                linkRoutine = StartCoroutine(TraverseLink());

            UpdateHover();
            UpdateClickMarker();
            if (IsLocked || !agent.enabled) return;

            var pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame && !HUD.IsOverUI(pointer.position.ReadValue())) HandleClick(pointer.position.ReadValue());
            CheckArrival();
        }

        // ---------- input ----------

        /// <summary>Solid ground under the pointer (trigger boxes are ignored).</summary>
        bool RaycastScreen(Vector2 screenPos, out RaycastHit hit)
        {
            hit = default;
            if (!cam) return false;
            var ray = cam.ScreenPointToRay(screenPos);
            return Physics.Raycast(ray, out hit, 500f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// The nearest usable interactable under the pointer. Trigger boxes can overlap on screen (the watered vine and
        /// the log beside it), so every trigger along the ray is checked in order until a solid collider blocks it.
        /// </summary>
        Interactable PickInteractable(Vector2 screenPos)
        {
            if (!cam) return null;
            var ray = cam.ScreenPointToRay(screenPos);
            var hits = Physics.RaycastAll(ray, 500f, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                var it = h.collider.GetComponentInParent<Interactable>();
                if (it && it.isActiveAndEnabled && it.CanInteract(this)) return it;
                if (!h.collider.isTrigger) break;
            }
            return null;
        }

        void UpdateHover()
        {
            hovered = null;
            var pointer = Pointer.current;
            if (pointer == null || IsLocked) return;
            hovered = PickInteractable(pointer.position.ReadValue());
        }

        void HandleClick(Vector2 screenPos)
        {
            var it = PickInteractable(screenPos);
            if (it)
            {
                target = it;
                targetRetries = 0;
                SetDestination(it.InteractionPosition);
                return;
            }
            if (!RaycastScreen(screenPos, out var hit)) return;
            if (NavMesh.SamplePosition(hit.point, out var navHit, 1.5f, NavMesh.AllAreas))
            {
                target = null;
                SetDestination(navHit.position);
                ShowClickMarker(navHit.position);
            }
        }

        /// <summary>Debug/testing: click the screen point that shows this world position (same path as a real click).</summary>
        public bool DebugClickWorld(Vector3 worldPos)
        {
            if (IsLocked || !agent.enabled || !cam) return false;
            HandleClick(cam.WorldToScreenPoint(worldPos));
            return true;
        }

        void CheckArrival()
        {
            if (!target) return;
            if (!target.isActiveAndEnabled || !target.CanInteract(this)) { target = null; return; }

            Vector3 p = target.InteractionPosition;
            Vector3 d = p - transform.position;
            float vertical = Mathf.Abs(d.y + agent.baseOffset);
            d.y = 0f;
            if (d.magnitude <= target.range && vertical < 1.5f)
            {
                var it = target;
                target = null;
                if (agent.isOnNavMesh) agent.ResetPath();
                FaceTowards(it.transform.position);
                it.Interact(this);
            }
            else if (!agent.pathPending && agent.isOnNavMesh && !agent.hasPath)
            {
                // the agent stopped: if it got close (it can halt a little short of the point), use it anyway
                var it = target;
                if (d.magnitude <= it.range + 0.9f && vertical < 1.5f)
                {
                    target = null;
                    FaceTowards(it.transform.position);
                    it.Interact(this);
                }
                else if (targetRetries < 3)
                {
                    // the path was dropped on the way (e.g. right after climbing a link): head for it again
                    targetRetries++;
                    SetDestination(p);
                }
                else target = null;
            }
        }

        // ---------- movement helpers ----------

        public void SetDestination(Vector3 worldPos)
        {
            if (agent.enabled && agent.isOnNavMesh) agent.SetDestination(worldPos);
        }

        /// <summary>Walk somewhere without an interaction target (used by ClimbSpot).</summary>
        public void MoveTo(Vector3 worldPos)
        {
            target = null;
            SetDestination(worldPos);
        }

        public void Teleport(Vector3 groundPos, Quaternion rotation)
        {
            StopAllCoroutines();
            linkRoutine = null;
            lockCount = 0;
            target = null;
            if (transform.parent != homeParent) transform.SetParent(homeParent, true);
            transform.SetPositionAndRotation(groundPos + Vector3.up * agent.baseOffset, rotation);
            agent.enabled = true;
            agent.Warp(groundPos);
            if (agent.isOnNavMesh) agent.ResetPath();
        }

        public void Lock() => lockCount++;
        public void Unlock() => lockCount = Mathf.Max(0, lockCount - 1);

        public void FaceTowards(Vector3 worldPos)
        {
            Vector3 d = worldPos - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
        }

        // ---------- carrying ----------

        public void PickUp(Carriable item)
        {
            Carried = item;
            item.transform.SetParent(carryAnchor, true);
            StartCoroutine(Tween.Move(item.transform, Vector3.zero, 0.3f, 0.6f, local: true));
        }

        public Carriable DropCarried()
        {
            var f = Carried;
            Carried = null;
            if (f) f.transform.SetParent(null, true);
            return f;
        }

        /// <summary>Drops and hides whatever is carried (used when the era changes).</summary>
        public void ClearCarried()
        {
            var c = DropCarried();
            if (c) c.gameObject.SetActive(false);
        }

        // ---------- scripted climbing (the breaking log) ----------

        /// <summary>Climbs in a straight line from one ground point to another, off the NavMesh.</summary>
        public IEnumerator ClimbAlong(Vector3 fromGround, Vector3 toGround, Vector3? viaGround = null)
        {
            Lock();
            target = null;
            if (agent.isOnNavMesh) agent.ResetPath();
            agent.enabled = false;
            Vector3 off = Vector3.up * agent.baseOffset;
            FaceTowards(toGround);
            yield return MoveLinear(fromGround + off, agent.speed);
            if (viaGround.HasValue) yield return MoveLinear(viaGround.Value + off, climbSpeed);
            yield return MoveLinear(toGround + off, viaGround.HasValue ? agent.speed * 0.5f : climbSpeed);
            agent.enabled = true;
            agent.Warp(toGround);
            if (agent.isOnNavMesh) agent.ResetPath();
            Unlock();
        }

        // ---------- riding (big bird / big fish) ----------

        public IEnumerator Mount(Transform carrier, Vector3 seatLocal)
        {
            Lock();
            target = null;
            if (agent.isOnNavMesh) agent.ResetPath();
            agent.enabled = false;
            transform.SetParent(carrier, true);
            yield return Tween.Move(transform, seatLocal, 0.4f, 0.8f, local: true);
        }

        public IEnumerator Dismount(Vector3 groundPos)
        {
            transform.SetParent(homeParent, true);
            Vector3 e = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(0f, e.y, 0f);
            yield return Tween.Move(transform, groundPos + Vector3.up * agent.baseOffset, 0.45f, 0.8f);
            agent.enabled = true;
            agent.Warp(groundPos);
            Unlock();
        }

        // ---------- climbing NavMeshLinks (vine) ----------

        IEnumerator TraverseLink()
        {
            Lock();
            var data = agent.currentOffMeshLinkData;
            Vector3 off = Vector3.up * agent.baseOffset;
            Vector3 start = transform.position;
            Vector3 end = data.endPos + off;
            FaceTowards(end);

            var owner = agent.navMeshOwner as Component;
            var path = owner ? owner.GetComponent<LinkPath>() : null;
            if (path && path.points != null && path.points.Length >= 2)
            {
                // follow the authored route (e.g. up over the boulders of the rock pile)
                var pts = path.points;
                int last = pts.Length - 1;
                bool forward = (data.startPos - pts[0]).sqrMagnitude <= (data.startPos - pts[last]).sqrMagnitude;
                for (int k = 1; k < last; k++)
                {
                    Vector3 p = (forward ? pts[k] : pts[last - k]) + off;
                    FaceTowards(p);
                    yield return MoveLinear(p, climbSpeed * 1.4f);
                }
                yield return MoveLinear(end, agent.speed * 0.6f);
            }
            else
            {
                Vector3 mid = (start + end) * 0.5f;
                Vector3 a = new Vector3(mid.x, start.y, mid.z);
                Vector3 b = new Vector3(mid.x, end.y, mid.z);
                yield return MoveLinear(a, agent.speed);
                yield return MoveLinear(b, climbSpeed);
                yield return MoveLinear(end, agent.speed);
            }

            agent.CompleteOffMeshLink();
            linkRoutine = null;
            Unlock();
        }

        IEnumerator MoveLinear(Vector3 to, float speed)
        {
            while ((transform.position - to).sqrMagnitude > 0.0004f)
            {
                transform.position = Vector3.MoveTowards(transform.position, to, speed * Time.deltaTime);
                yield return null;
            }
        }

        // ---------- click marker ----------

        void CreateClickMarker()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "ClickMarker";
            Destroy(go.GetComponent<Collider>());
            go.transform.localScale = new Vector3(0.6f, 0.01f, 0.6f);
            var r = go.GetComponent<Renderer>();
            var body = GetComponentInChildren<Renderer>();
            if (body) r.sharedMaterial = body.sharedMaterial;
            go.SetActive(false);
            clickMarker = go.transform;
        }

        float markerTime;

        void ShowClickMarker(Vector3 pos)
        {
            clickMarker.position = pos + Vector3.up * 0.03f;
            clickMarker.gameObject.SetActive(true);
            markerTime = 0f;
        }

        void UpdateClickMarker()
        {
            if (!clickMarker || !clickMarker.gameObject.activeSelf) return;
            markerTime += Time.deltaTime;
            float s = Mathf.Lerp(0.7f, 0.2f, markerTime / 0.5f);
            clickMarker.localScale = new Vector3(s, 0.01f, s);
            if (markerTime > 0.5f) clickMarker.gameObject.SetActive(false);
        }
    }
}

