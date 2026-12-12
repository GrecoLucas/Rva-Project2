using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ArcaneRestoration.World
{
    [DisallowMultipleComponent]
    public sealed class CityDusk : MonoBehaviour
    {
        static readonly int DuskGlowId = Shader.PropertyToID("_CityDuskGlow");
        static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
        static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");

        [SerializeField, Range(0f, 1f)] float m_StartProgress = .65f;
        [SerializeField, Range(0f, 1f)] float m_EndProgress = .96f;
        [SerializeField, Min(.1f)] float m_TransitionTime = 6f;

        Light m_Sun;
        Color m_Daylight;
        Quaternion m_DaySunRotation;
        Quaternion m_DuskSunRotation;
        float m_DaySunIntensity;
        float m_DayShadowStrength;
        Material m_DaySkybox;
        Material m_DuskSkybox;
        SphericalHarmonicsL2 m_DayAmbient;
        float m_DayReflections;
        float m_Amount;
        float m_Target;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Install()
        {
            if (FindAnyObjectByType<CleanableZone>() != null && FindAnyObjectByType<CityDusk>() == null)
                new GameObject("City Dusk").AddComponent<CityDusk>();
        }

        void Awake()
        {
            m_DaySkybox = RenderSettings.skybox;
            m_DayAmbient = RenderSettings.ambientProbe;
            m_DayReflections = RenderSettings.reflectionIntensity;

            m_Sun = RenderSettings.sun;
            if (m_Sun != null)
            {
                m_Daylight = m_Sun.color;
                m_DaySunRotation = m_Sun.transform.rotation;
                m_DaySunIntensity = m_Sun.intensity;
                m_DayShadowStrength = m_Sun.shadowStrength;
                Vector3 angles = m_Sun.transform.eulerAngles;
                m_DuskSunRotation = Quaternion.Euler(14f, angles.y, angles.z);
            }
        }

        void OnEnable()
        {
            CityCleanlinessManager.ProgressChanged += OnProgress;
            OnProgress(CityCleanlinessManager.progress);
        }

        void OnDisable()
        {
            CityCleanlinessManager.ProgressChanged -= OnProgress;
            Shader.SetGlobalFloat(DuskGlowId, 0f);

            if (m_Amount > 0f && SceneManager.GetActiveScene() == gameObject.scene)
                Apply(0f);
            m_Amount = 0f;
        }

        void OnDestroy()
        {
            if (m_DuskSkybox != null)
                Destroy(m_DuskSkybox);
        }

        void OnProgress(float progress) => m_Target = Mathf.InverseLerp(m_StartProgress, m_EndProgress, progress);

        void LateUpdate()
        {
            if (m_Amount == m_Target)
                return;

            m_Amount = Mathf.MoveTowards(m_Amount, m_Target, Time.deltaTime / m_TransitionTime);
            Apply(Mathf.SmoothStep(0f, 1f, m_Amount));
        }

        void Apply(float dusk)
        {
            if (m_Sun != null)
            {
                m_Sun.transform.rotation = Quaternion.Slerp(m_DaySunRotation, m_DuskSunRotation, dusk);
                float evening = Mathf.SmoothStep(0f, 1f, dusk);
                Color sunset = Color.Lerp(m_Daylight, new Color(1f, .74f, .51f), Mathf.Sin(dusk * Mathf.PI));
                m_Sun.color = Color.Lerp(sunset, new Color(.67f, .76f, 1f), evening);
                m_Sun.intensity = m_DaySunIntensity * Mathf.Lerp(1f, .24f, dusk);
                m_Sun.shadowStrength = m_DayShadowStrength * Mathf.Lerp(1f, .55f, dusk);
            }

            ApplySky(dusk);
            RenderSettings.ambientProbe = m_DayAmbient * Mathf.Lerp(1f, .53f, dusk);
            RenderSettings.reflectionIntensity = m_DayReflections * Mathf.Lerp(1f, .58f, dusk);
            Shader.SetGlobalFloat(DuskGlowId, dusk);
        }

        void ApplySky(float dusk)
        {
            if (dusk == 0f)
            {
                RenderSettings.skybox = m_DaySkybox;
                return;
            }

            if (m_DaySkybox == null || !m_DaySkybox.HasProperty(ExposureId))
                return;

            if (m_DuskSkybox == null)
                m_DuskSkybox = new Material(m_DaySkybox) { name = "Plaza dusk sky" };

            if (RenderSettings.skybox != m_DuskSkybox)
                RenderSettings.skybox = m_DuskSkybox;
            m_DuskSkybox.SetFloat(ExposureId, m_DaySkybox.GetFloat(ExposureId) * Mathf.Lerp(1f, .39f, dusk));
            if (m_DaySkybox.HasProperty(SkyTintId))
                m_DuskSkybox.SetColor(SkyTintId,
                    Color.Lerp(m_DaySkybox.GetColor(SkyTintId), new Color(.34f, .39f, .61f), dusk));
            if (m_DaySkybox.HasProperty(GroundColorId))
                m_DuskSkybox.SetColor(GroundColorId,
                    Color.Lerp(m_DaySkybox.GetColor(GroundColorId), new Color(.29f, .27f, .38f), dusk));
        }
    }
}
