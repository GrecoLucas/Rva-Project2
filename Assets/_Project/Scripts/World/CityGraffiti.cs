using UnityEngine;
using ArcaneRestoration.Magic;

namespace ArcaneRestoration.World
{
    public static class CityGraffiti
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Install()
        {
            var zones = Object.FindObjectsByType<CleanableZone>(FindObjectsInactive.Exclude);
            if (zones.Length == 0 || Object.FindAnyObjectByType<GraffitiSurface>() != null)
                return;
            Physics.SyncTransforms();
            foreach (var zone in zones)
            {
                Vector3 origin;
                Vector3 direction;
                int design;
                switch (zone.regionName)
                {
                    case "MainStreet": origin = new Vector3(-10f, 1.5f, 5f); direction = Vector3.left; design = 0; break;
                    case "Market": origin = new Vector3(10f, 1.5f, -10f); direction = Vector3.back; design = 2; break;
                    case "FountainCanal": origin = new Vector3(-10f, 1.5f, -8f); direction = Vector3.left; design = 3; break;
                    case "BusStopPlay": origin = new Vector3(10f, 1.5f, 12f); direction = Vector3.forward; design = 4; break;
                    default: continue;
                }
                Place(zone, origin, direction, design);
                if (zone.regionName == "BusStopPlay")
                {
                    var shelter = GameObject.Find("Bus_Shelter");
                    if (shelter != null)
                    {
                        var panel = shelter.GetComponentInChildren<MeshCollider>();
                        if (panel != null)
                        {
                            var position = shelter.transform.TransformPoint(new Vector3(0f, 1.4f, .775f));
                            var tag = new GameObject("Washable Graffiti");
                            tag.transform.SetParent(zone.transform, true);
                            tag.AddComponent<GraffitiSurface>().Build(
                                zone, position, shelter.transform.forward, 1, panel.transform, 1.2f, null);
                        }
                    }
                }
            }
            WaterJet.EnsureAvailable();
        }

        static void Place(CleanableZone zone, Vector3 origin, Vector3 direction, int variant, Collider[] surfaces = null)
        {
            var candidates = surfaces ?? Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude);
            foreach (var candidate in System.Linq.Enumerable.OrderBy(candidates, c => c.bounds.SqrDistance(origin)))
            {
                if (candidate.isTrigger || candidate.attachedRigidbody != null ||
                    !candidate.TryGetComponent(out MeshFilter meshFilter) || meshFilter.sharedMesh == null)
                    continue;
                if (!candidate.name.StartsWith("building-", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                var bounds = candidate.bounds;
                bounds.Expand(5f);
                if (!bounds.IntersectRay(new Ray(origin, direction), out float distance) || distance > 25f)
                    continue;

                var meshCollider = candidate as MeshCollider;
                GameObject proxy = null;
                if (meshCollider == null)
                {
                    var renderer = meshFilter.GetComponent<Renderer>();
                    if (renderer != null && renderer.isPartOfStaticBatch)
                        continue;
                    proxy = new GameObject("Graffiti surface probe");
                    proxy.transform.SetParent(meshFilter.transform, false);
                    meshCollider = proxy.AddComponent<MeshCollider>();
                    meshCollider.sharedMesh = meshFilter.sharedMesh;
                    Physics.SyncTransforms();
                }

                bool found = TryFindFlatPatch(meshCollider, origin, direction, out var hit, out float scale);
                if (found)
                {
                    var go = new GameObject("Washable Graffiti");
                    go.transform.SetParent(zone.transform, true);
                    found = go.AddComponent<GraffitiSurface>().Build(
                        zone, hit.point, hit.normal, variant, candidate.transform, scale, meshCollider);
                    if (!found)
                        Object.Destroy(go);
                }
                if (proxy != null)
                {
                    meshCollider.enabled = false;
                    Object.Destroy(proxy);
                }
                if (found)
                    return;
            }
            Debug.LogWarning($"No flat paintable wall found for {zone.displayName} (graffiti {variant}).");
        }

        static bool TryFindFlatPatch(MeshCollider surface, Vector3 origin, Vector3 direction, out RaycastHit anchor, out float scale)
        {
            Vector3 sideways = Vector3.Cross(Vector3.up, direction);
            foreach (float width in new[] { 1.25f, 1f, .78f, .58f, .45f, .35f })
            foreach (float height in new[] { 0f, -.3f, .3f, -.55f, .65f })
            foreach (float offset in new[] { 0f, -.65f, .65f, -1.35f, 1.35f, -2.35f, 2.35f, -3.5f, 3.5f, -5f, 5f })
            {
                var ray = new Ray(origin + sideways * offset + Vector3.up * height, direction);
                if (!surface.Raycast(ray, out anchor, 25f) || Mathf.Abs(anchor.normal.y) > .12f
                    || Mathf.Abs(anchor.point.x) > 24f || Mathf.Abs(anchor.point.z) > 24f)
                    continue;

                Vector3 wallRight = Vector3.Cross(Vector3.up, anchor.normal).normalized;
                bool flat = true;
                for (int x = -2; x <= 2 && flat; x++)
                for (int y = -2; y <= 1; y++)
                {
                    Vector3 sample = anchor.point + width * (wallRight * (.53f * x) + Vector3.up * (.29f * y));
                    if (!surface.Raycast(new Ray(sample + anchor.normal * .15f, -anchor.normal), out var hit, .3f)
                        || Mathf.Abs(hit.distance - .15f) > .016f
                        || Vector3.Dot(anchor.normal, hit.normal) < .98f)
                    {
                        flat = false;
                        break;
                    }
                }
                if (flat)
                {
                    scale = width;
                    return true;
                }
            }
            anchor = default;
            scale = 0f;
            return false;
        }
    }
}
