using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneRestoration.UI
{
    /// <summary>A black screen in front of the main camera, to hide the moments when the player is moved.</summary>
    [DisallowMultipleComponent]
    public class ScreenFade : MonoBehaviour
    {
        const float k_Distance = .15f;

        static ScreenFade s_Instance;

        Image m_Image;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;

        static ScreenFade Get()
        {
            if (s_Instance != null || Camera.main == null)
                return s_Instance;
            var canvas = WorldCanvas.Create("Screen Fade", Camera.main.transform, new Vector2(1000f, 1000f), .002f, false);
            canvas.localPosition = Vector3.forward * k_Distance;
            canvas.GetComponent<Canvas>().sortingOrder = 1000;
            s_Instance = canvas.gameObject.AddComponent<ScreenFade>();
            s_Instance.m_Image = WorldCanvas.AddBox(canvas, "Black", new Rect(0f, 0f, 1000f, 1000f), Color.clear);
            s_Instance.m_Image.enabled = false;
            return s_Instance;
        }

        /// <summary>Sets the darkness at once: 0 is clear, 1 is black.</summary>
        public static void Set(float darkness)
        {
            var fade = Get();
            if (fade == null)
                return;
            fade.m_Image.color = new Color(0f, 0f, 0f, darkness);
            fade.m_Image.enabled = darkness > 0f;
        }

        public static IEnumerator FadeTo(float darkness, float seconds)
        {
            var fade = Get();
            if (fade == null)
                yield break;
            float from = fade.m_Image.enabled ? fade.m_Image.color.a : 0f;
            for (float time = 0f; time < seconds; time += Time.unscaledDeltaTime)
            {
                Set(Mathf.Lerp(from, darkness, time / seconds));
                yield return null;
            }
            Set(darkness);
        }
    }
}
