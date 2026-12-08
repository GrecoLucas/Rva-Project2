using UnityEngine;
using UnityEngine.AI;

namespace ArcaneRestoration.World
{
    public static class ParkStreetLayout
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Arrange()
        {
            foreach (var bin in Object.FindObjectsByType<RecyclingBin>(FindObjectsInactive.Exclude))
            {
                var station = bin.transform.parent;
                if (station != null && station.name == "CompactBinStation" && station.GetComponent<NavMeshObstacle>() == null)
                    AddObstacle(station.gameObject, new Vector3(0f, .5f, 0f), new Vector3(3.35f, 1f, .6f));
            }
            var transforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            System.Array.Sort(transforms, (a, b) => a.position.x.CompareTo(b.position.x));
            int streetBench = 0;
            foreach (var candidate in transforms)
            {
                if (candidate.name != "Bench")
                    continue;
                var zone = candidate.GetComponentInParent<CleanableZone>();
                Vector3 position = candidate.position;
                Vector3 target;
                if (zone == null)
                {
                    position.x = position.x < 0f ? -6.3f : 6.3f;
                    position.z = 2.7f;
                    target = Vector3.zero;
                }
                else if (zone.regionName == "BusStopPlay")
                {
                    position.x = 6f;
                    position.z = 11f;
                    target = new Vector3(9.2f, 0f, 14.4f);
                }
                else if (zone.regionName == "FountainCanal")
                {
                    position.x = -14.7f;
                    position.z = -2.6f;
                    target = zone.transform.position;
                }
                else if (zone.regionName == "MainStreet")
                {
                    bool western = streetBench++ == 0;
                    position.x = western ? -14.6f : -7.5f;
                    position.z = western ? 4.6f : 11.4f;
                    target = western ? new Vector3(-12f, 0f, 4.6f) : new Vector3(-7.5f, 0f, 9f);
                }
                else
                    target = new Vector3(12f, 0f, position.z);
                candidate.position = position;
                Vector3 direction = Vector3.ProjectOnPlane(target - candidate.position, Vector3.up);
                if (direction.sqrMagnitude < 0.01f)
                    continue;
                candidate.rotation = Quaternion.LookRotation(-direction);
                var collider = candidate.GetComponent<BoxCollider>();
                if (collider != null)
                    AddObstacle(candidate.gameObject, collider.center, collider.size);
            }
            Physics.SyncTransforms();
        }

        static void AddObstacle(GameObject go, Vector3 center, Vector3 size)
        {
            var obstacle = go.GetComponent<NavMeshObstacle>();
            if (obstacle == null)
                obstacle = go.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = center;
            obstacle.size = size;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
        }
    }
}
