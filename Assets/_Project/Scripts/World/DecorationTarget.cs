using System;
using UnityEngine;

namespace ArcaneRestoration.World
{
    [DisallowMultipleComponent]
    public class DecorationTarget : MonoBehaviour
    {
        Collider m_Volume;
        Action m_PlaceLights;

        internal bool isDecorated => m_PlaceLights == null;

        internal void Init(Collider volume, Action placeLights)
        {
            m_Volume = volume;
            m_PlaceLights = placeLights;
        }

        void OnTriggerEnter(Collider other) => TryDecorate(other.attachedRigidbody);

        void OnTriggerStay(Collider other) => TryDecorate(other.attachedRigidbody);

        void TryDecorate(Rigidbody body)
        {
            if (isDecorated || body == null || !body.TryGetComponent(out LightBundle bundle) || !bundle.TryUse())
                return;

            m_PlaceLights();
            m_PlaceLights = null;
            m_Volume.enabled = false;
            Feedback.Sparkle(body.position, new Color(1f, .78f, .32f));
            Feedback.Play(Feedback.Sound.SortCorrect, body.position, .8f);
        }
    }
}
