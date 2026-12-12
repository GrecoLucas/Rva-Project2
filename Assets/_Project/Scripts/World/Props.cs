using UnityEngine;

namespace ArcaneRestoration.World
{
    /// <summary>Spawns the models of Resources/Props (ArtSource/build_taxi_props.py), always in colour.</summary>
    public static class Props
    {
        /// <summary>An empty object with the model under it, so the model keeps its import rotation. Null if it is missing.</summary>
        public static Transform Spawn(string model, Transform parent)
        {
            var prefab = Resources.Load<GameObject>("Props/" + model);
            if (prefab == null)
            {
                Debug.LogError($"Resources/Props/{model} is missing.");
                return null;
            }
            var root = new GameObject(model).transform;
            root.SetParent(parent, false);
            var instance = Object.Instantiate(prefab, root);
            var material = Resources.Load<Material>("Props/PropsMaterial");
            if (material != null)
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterial = material;
            return root;
        }
    }
}
