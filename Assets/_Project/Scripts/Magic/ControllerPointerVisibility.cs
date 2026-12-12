using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ArcaneRestoration.Magic
{
    [DefaultExecutionOrder(20000)]
    public class ControllerPointerVisibility : MonoBehaviour
    {
        readonly List<Renderer> m_Pointers = new List<Renderer>();
        readonly HashSet<Renderer> m_Hidden = new HashSet<Renderer>();
        float m_NextRefresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Install()
        {
            if (FindAnyObjectByType<GameFlow>() != null && FindAnyObjectByType<ControllerPointerVisibility>() == null)
                new GameObject("Controller Pointer Visibility").AddComponent<ControllerPointerVisibility>();
        }

        void LateUpdate()
        {
            var camera = Camera.main;
            if (camera == null)
                return;
            if (Time.unscaledTime >= m_NextRefresh)
            {
                m_NextRefresh = Time.unscaledTime + 1f;
                m_Pointers.Clear();
                foreach (var poke in FindObjectsByType<XRPokeInteractor>(FindObjectsInactive.Include))
                    m_Pointers.AddRange(poke.GetComponentsInChildren<Renderer>(true));
            }
            foreach (var pointer in m_Pointers)
            {
                if (pointer == null)
                    continue;
                bool tooClose = Vector3.Distance(pointer.transform.position, camera.transform.position) < .22f;
                if (tooClose && pointer.enabled)
                {
                    m_Hidden.Add(pointer);
                    pointer.enabled = false;
                }
                else if (!tooClose && m_Hidden.Remove(pointer))
                    pointer.enabled = true;
            }
        }

        void OnDisable()
        {
            foreach (var pointer in m_Hidden)
                if (pointer != null)
                    pointer.enabled = true;
            m_Hidden.Clear();
        }
    }
}
