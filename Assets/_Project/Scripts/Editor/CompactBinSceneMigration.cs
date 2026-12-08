using ArcaneRestoration.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ArcaneRestoration.EditorTools
{
    [InitializeOnLoad]
    public static class CompactBinSceneMigration
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Ecoponto/CompactBinStation.prefab";

        static CompactBinSceneMigration()
        {
            EditorApplication.delayCall += Apply;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredEditMode)
                Apply();
        }

        [MenuItem("Arcane Restoration/Update Compact Bin Stations")]
        static void Apply()
        {
            if (EditorApplication.isPlaying)
                return;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                if (t.name == "Bench")
                    Undo.RecordObject(t, "Place benches beside paths");
            ParkStreetLayout.Arrange();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
                return;
            foreach (var zone in Object.FindObjectsByType<CleanableZone>(FindObjectsInactive.Exclude))
            {
                if (zone.regionName != "BusStopPlay" && zone.regionName != "FountainCanal")
                    continue;
                var bin = zone.GetComponentInChildren<RecyclingBin>();
                if (bin == null)
                    continue;
                var previous = PrefabUtility.GetNearestPrefabInstanceRoot(bin.gameObject);
                if (previous != null && previous.GetComponent<RecyclingBin>() != null)
                    previous = PrefabUtility.GetOutermostPrefabInstanceRoot(bin.gameObject);
                if (previous == null || previous.name == "CompactBinStation")
                    continue;

                var station = (GameObject)PrefabUtility.InstantiatePrefab(prefab, previous.transform.parent);
                Undo.RegisterCreatedObjectUndo(station, "Use compact sorting station");
                station.transform.SetPositionAndRotation(previous.transform.position, previous.transform.rotation);
                if (zone.regionName == "BusStopPlay")
                    station.transform.position = zone.transform.TransformPoint(new Vector3(2.5f, .16f, -.5f));
                Undo.DestroyObjectImmediate(previous);
                EditorSceneManager.MarkSceneDirty(zone.gameObject.scene);
            }
        }
    }
}
