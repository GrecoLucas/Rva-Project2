using System.Collections.Generic;
using UnityEngine;

namespace ArcaneRestoration.World
{
    /// <summary>
    /// The water of a fountain basin or canal. Waste that ends up in it floats at the surface instead of
    /// sinking out of sight under the opaque water, so it can always be lifted again.
    /// The object's origin marks the water surface; its trigger box covers the water down to the bottom.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public class WaterVolume : MonoBehaviour
    {
        enum Shape { Box, Round }

        [Tooltip("Round basins only take items inside the circle that fits in the box.")]
        [SerializeField] Shape m_Shape = Shape.Box;
        [Tooltip("Height of the item's centre above the surface, as a share of its half height (0 = half under water).")]
        [SerializeField, Range(-1f, 1f)] float m_Buoyancy = 0.3f;
        [Tooltip("Margin kept between a floating item and the edge of the water.")]
        [SerializeField] float m_EdgeMargin = 0.1f;

        [Header("Motion")]
        [SerializeField] float m_BobHeight = 0.02f;
        [SerializeField] float m_BobSpeed = 1.4f;
        [Tooltip("Slow turn of floating items, in degrees per second.")]
        [SerializeField] float m_SpinSpeed = 6f;

        class Floater
        {
            public WasteItem item;
            public Rigidbody body;
            public Vector3 position;
            public float phase;
            public float spinSign;
        }

        readonly List<Floater> m_Floaters = new List<Floater>();
        BoxCollider m_Box;

        /// <summary>World height of the water surface.</summary>
        public float surfaceHeight => transform.position.y;

        void Awake()
        {
            m_Box = GetComponent<BoxCollider>();
            m_Box.isTrigger = true;
        }

        void OnTriggerStay(Collider other)
        {
            var body = other.attachedRigidbody;
            if (body == null)
                return;
            var item = body.GetComponent<WasteItem>();
            if (item == null || item.isFloating || item.isHeld || item.isConsumed || !item.isActiveAndEnabled)
                return;
            Catch(item, body);
        }

        void Catch(WasteItem item, Rigidbody body)
        {
            Bounds bounds = ItemBounds(item, body.position);
            Vector3 centre = bounds.center;
            if (!InsideHorizontally(centre, 0f))
                return;

            bool splash = body.linearVelocity.y < -1f;
            item.BeginFloating();

            // Keep the item inside the water and put its centre just above the surface.
            Vector3 offset = body.position - centre;
            float reach = Mathf.Max(bounds.extents.x, bounds.extents.z) + m_EdgeMargin;
            centre = ClampHorizontally(centre, reach);
            centre.y = surfaceHeight + bounds.extents.y * m_Buoyancy;

            m_Floaters.Add(new Floater
            {
                item = item,
                body = body,
                position = centre + offset,
                phase = Random.value * Mathf.PI * 2f,
                spinSign = Random.value < 0.5f ? -1f : 1f,
            });

            if (splash)
                Feedback.Play(Feedback.Sound.Bounce, centre, 0.5f);
        }

        void FixedUpdate()
        {
            float t = Time.time;
            for (int i = m_Floaters.Count - 1; i >= 0; i--)
            {
                var f = m_Floaters[i];
                // Picked up, sorted or put back: the water lets it go.
                if (f.item == null || !f.item.isFloating || !f.item.isActiveAndEnabled || !f.body.isKinematic)
                {
                    m_Floaters.RemoveAt(i);
                    continue;
                }

                Vector3 p = f.position;
                p.y += Mathf.Sin(t * m_BobSpeed + f.phase) * m_BobHeight;
                f.body.MovePosition(p);
                f.body.MoveRotation(Quaternion.AngleAxis(f.spinSign * m_SpinSpeed * Time.fixedDeltaTime, Vector3.up) * f.body.rotation);
            }
        }

        static Bounds ItemBounds(WasteItem item, Vector3 fallback)
        {
            var colliders = item.GetComponentsInChildren<Collider>();
            bool any = false;
            var bounds = new Bounds(fallback, Vector3.zero);
            foreach (var c in colliders)
            {
                if (!c.enabled || c.isTrigger)
                    continue;
                if (!any) { bounds = c.bounds; any = true; }
                else bounds.Encapsulate(c.bounds);
            }
            return bounds;
        }

        bool InsideHorizontally(Vector3 worldPoint, float margin)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint) - m_Box.center;
            Vector3 half = m_Box.size * 0.5f;
            if (m_Shape == Shape.Round)
            {
                float radius = Mathf.Min(half.x, half.z) - margin;
                return local.x * local.x + local.z * local.z <= radius * radius;
            }
            return Mathf.Abs(local.x) <= half.x - margin && Mathf.Abs(local.z) <= half.z - margin;
        }

        Vector3 ClampHorizontally(Vector3 worldPoint, float margin)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint) - m_Box.center;
            Vector3 half = m_Box.size * 0.5f;
            if (m_Shape == Shape.Round)
            {
                float radius = Mathf.Max(0f, Mathf.Min(half.x, half.z) - margin);
                var flat = new Vector2(local.x, local.z);
                if (flat.sqrMagnitude > radius * radius)
                {
                    flat = flat.normalized * radius;
                    local.x = flat.x;
                    local.z = flat.y;
                }
            }
            else
            {
                float hx = Mathf.Max(0f, half.x - margin), hz = Mathf.Max(0f, half.z - margin);
                local.x = Mathf.Clamp(local.x, -hx, hx);
                local.z = Mathf.Clamp(local.z, -hz, hz);
            }
            return transform.TransformPoint(local + m_Box.center);
        }
    }
}
