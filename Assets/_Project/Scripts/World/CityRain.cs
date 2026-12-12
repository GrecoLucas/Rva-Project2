using UnityEngine;
using UnityEngine.Rendering;

namespace ArcaneRestoration.World
{
    [DisallowMultipleComponent]
    public class CityRain : MonoBehaviour
    {
        [SerializeField, Tooltip("Drops emitted per second while the city is dirty.")]
        float m_StartingRate = 140f;
        [SerializeField, Tooltip("Width of the rain volume around the player in metres.")]
        float m_VolumeWidth = 24f;
        [SerializeField, Tooltip("Height of the emitter above the player's view in metres.")]
        float m_Height = 8f;

        ParticleSystem m_Rain;
        Material m_Material;
        Transform m_Camera;
        float m_Intensity = 1f;
        float m_TargetIntensity = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Install()
        {
            if (FindAnyObjectByType<CleanableZone>() != null && FindAnyObjectByType<CityRain>() == null)
                new GameObject("City Rain").AddComponent<CityRain>();
        }

        void Awake()
        {
            m_Rain = gameObject.AddComponent<ParticleSystem>();
            m_Rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = m_Rain.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.6f;
            main.startSpeed = 0f;
            main.startSize = .015f;
            main.startColor = new Color(.65f, .74f, .8f, .32f);
            main.maxParticles = 400;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

            var shape = m_Rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(m_VolumeWidth, .1f, m_VolumeWidth);

            var velocity = m_Rain.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = -.35f;
            velocity.y = -10f;
            velocity.z = .2f;

            var collision = m_Rain.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Low;
            collision.enableDynamicColliders = false;
            collision.sendCollisionMessages = false;
            collision.lifetimeLoss = 1f;
            collision.maxCollisionShapes = 64;

            m_Material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m_Material.SetFloat("_Surface", 1f);
            m_Material.SetFloat("_Blend", 0f);
            m_Material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m_Material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m_Material.SetFloat("_ZWrite", 0f);
            m_Material.SetFloat("_Cull", 0f);
            m_Material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m_Material.SetOverrideTag("RenderType", "Transparent");
            m_Material.renderQueue = (int)RenderQueue.Transparent;
            var renderer = m_Rain.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = m_Material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = .025f;
            renderer.lengthScale = 3f;
            renderer.cameraVelocityScale = 0f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void OnEnable()
        {
            CityCleanlinessManager.ProgressChanged += OnProgress;
            m_Intensity = m_TargetIntensity = 1f - Mathf.Clamp01(CityCleanlinessManager.progress);
            FollowCamera();
            SetRate();
            m_Rain.Play();
        }

        void OnDisable()
        {
            CityCleanlinessManager.ProgressChanged -= OnProgress;
            if (m_Rain != null)
                m_Rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void OnProgress(float progress) => m_TargetIntensity = 1f - Mathf.Clamp01(progress);

        void LateUpdate()
        {
            FollowCamera();
            m_Intensity = Mathf.MoveTowards(m_Intensity, m_TargetIntensity, Time.deltaTime * .35f);
            SetRate();
        }

        void FollowCamera()
        {
            if (m_Camera == null && Camera.main != null)
                m_Camera = Camera.main.transform;
            if (m_Camera == null)
                return;
            Vector3 position = m_Camera.position + Vector3.up * m_Height;
            if ((position - transform.position).sqrMagnitude > m_VolumeWidth * m_VolumeWidth)
                m_Rain.Clear();
            transform.position = position;
        }

        void SetRate()
        {
            var emission = m_Rain.emission;
            // The rain follows the player, so it would fall inside the taxi of the opening.
            emission.rateOverTime = GameFlow.state == GameState.Menu ? 0f : m_StartingRate * m_Intensity;
        }

        void OnDestroy()
        {
            if (m_Material != null)
                Destroy(m_Material);
        }
    }
}
