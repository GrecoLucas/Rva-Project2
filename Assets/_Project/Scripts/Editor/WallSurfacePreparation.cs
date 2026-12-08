using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ArcaneRestoration.EditorTools
{
    [InitializeOnLoad]
    public static class WallSurfacePreparation
    {
        static WallSurfacePreparation()
        {
            EditorApplication.delayCall += Prepare;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode)
                    Prepare();
            };
        }

        static void Prepare()
        {
            if (EditorApplication.isPlaying)
                return;
            foreach (var mesh in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
            {
                if (mesh.sharedMesh == null || !mesh.gameObject.scene.IsValid()
                    || !mesh.name.StartsWith("building-", System.StringComparison.OrdinalIgnoreCase)
                    || mesh.TryGetComponent(out MeshCollider existing))
                    continue;
                var collider = Undo.AddComponent<MeshCollider>(mesh.gameObject);
                collider.sharedMesh = mesh.sharedMesh;
                EditorSceneManager.MarkSceneDirty(mesh.gameObject.scene);
            }
        }
    }
}
