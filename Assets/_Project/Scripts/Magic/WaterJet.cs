using ArcaneRestoration.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ArcaneRestoration.Magic
{
    [DefaultExecutionOrder(21000)]
    [DisallowMultipleComponent]
    public class WaterJet : MonoBehaviour, IXRSelectFilter
    {
        [SerializeField, Tooltip("Maximum washing distance in metres.")] float m_Range = 5f;
        static WaterJet s_Instance;
        InputAction m_Trigger;
        Wand m_Wand;
        NearFarInteractor m_Interactor;
        GraffitiSurface m_Target;
        LineRenderer m_Stream;
        ParticleSystem m_Drops;
        ParticleSystem m_Splash;
        AudioSource m_Audio;
        AudioClip m_WaterSound;
        Material m_Material;
        GUIStyle m_HintStyle;
        Vector3 m_HitPoint;
        Vector3 m_HitNormal;
        bool m_KeyboardSpray;
        bool m_Spraying;
        bool m_KeyboardWandAdjusted;
        Quaternion m_WandLocalRotation;

        public bool canProcess => isActiveAndEnabled && m_Target != null;
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInstance() => s_Instance = null;

        public static void EnsureAvailable()
        {
            if (s_Instance != null && s_Instance.isActiveAndEnabled)
                return;
            s_Instance = FindAnyObjectByType<WaterJet>();
            if (s_Instance == null)
                new GameObject("Water Tool").AddComponent<WaterJet>();
        }

        void Awake()
        {
            s_Instance = this;
            ResolveWand();
            m_Trigger = new InputAction("Wash graffiti", InputActionType.Button);
            m_Trigger.AddBinding("<XRController>{RightHand}/{TriggerButton}");
            m_Trigger.AddBinding("<XRController>{RightHand}/{Trigger}");
            m_Material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m_Material.color = new Color(.56f, .77f, .85f);
            var stream = new GameObject("Water stream");
            stream.transform.SetParent(transform, false);
            m_Stream = stream.AddComponent<LineRenderer>();
            m_Stream.useWorldSpace = true;
            m_Stream.sharedMaterial = m_Material;
            m_Stream.positionCount = 8;
            m_Stream.startWidth = .012f;
            m_Stream.endWidth = .035f;
            m_Stream.enabled = false;
            m_Drops = CreateParticles("Water droplets", .018f);
            m_Splash = CreateParticles("Water impact", .025f);
            m_Audio = stream.AddComponent<AudioSource>();
            m_Audio.loop = true;
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = .8f;
            m_Audio.minDistance = .7f;
            m_Audio.maxDistance = 10f;
            m_Audio.volume = .23f;
            m_WaterSound = CreateWaterSound();
            m_Audio.clip = m_WaterSound;
        }

        void OnEnable()
        {
            if (m_Trigger == null)
                Awake();
            m_Trigger.Enable();
            Application.onBeforeRender += RefreshStreamGeometry;
            BindInteractor();
        }

        void ResolveWand()
        {
            if (m_Wand != null && m_Wand.isActiveAndEnabled && m_Wand.tip != null)
                return;
            foreach (var wand in FindObjectsByType<Wand>(FindObjectsInactive.Include))
            {
                if (wand.handedness != InteractorHandedness.Right || wand.tip == null)
                    continue;
                m_Wand = wand;
                if (wand.isActiveAndEnabled)
                    break;
            }
        }

        void BindInteractor()
        {
            if (m_Interactor != null && m_Interactor.isActiveAndEnabled)
                return;
            if (m_Interactor != null)
                m_Interactor.selectFilters.Remove(this);
            m_Interactor = null;
            foreach (var interactor in FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Exclude))
                if (interactor.handedness == InteractorHandedness.Right)
                {
                    m_Interactor = interactor;
                    m_Interactor.selectFilters.Add(this);
                    break;
                }
        }

        void OnDisable()
        {
            Application.onBeforeRender -= RefreshStreamGeometry;
            m_Trigger?.Disable();
            if (m_Interactor != null)
                m_Interactor.selectFilters.Remove(this);
            m_Interactor = null;
            m_Target = null;
            StopWater();
        }

        void Update()
        {
            m_Target = null;
            if (GameFlow.state != GameState.Playing || !Application.isFocused)
            {
                StopWater();
                return;
            }
            BindInteractor();
            ResolveWand();
            if (m_Wand == null || !m_Wand.isActiveAndEnabled || m_Wand.tip == null)
            {
                StopWater();
                return;
            }
            bool keyboard = !XRSettings.isDeviceActive && Keyboard.current != null;
            Transform tip = m_Wand.tip;
            Transform aim = keyboard && Camera.main != null
                ? Camera.main.transform : tip;
            if (aim == null)
                aim = tip;

            var hits = Physics.RaycastAll(aim.position, aim.forward, m_Range,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            Vector3 end = aim.position + aim.forward * m_Range;
            Vector3 normal = -aim.forward;
            float targetDistance = m_Range;
            foreach (var hit in hits)
            {
                if (hit.distance < targetDistance && hit.collider.TryGetComponent(out GraffitiSurface graffiti)
                    && graffiti.progress < 1f)
                {
                    m_Target = graffiti;
                    targetDistance = hit.distance;
                    end = hit.point;
                    normal = hit.normal;
                }
            }
            foreach (var hit in hits)
            {
                if (hit.distance >= targetDistance || hit.collider.isTrigger
                    || hit.collider.GetComponent<Renderer>() == null
                    || (m_Target != null && m_Target.IsOnSurface(hit.collider)))
                    continue;
                m_Target = null;
                targetDistance = hit.distance;
            }
            bool pressed = keyboard ? Keyboard.current.tKey.isPressed : m_Trigger.IsPressed();
            if (m_Target == null || !pressed || (m_Interactor != null && m_Interactor.hasSelection))
            {
                StopWater();
                return;
            }

            if (keyboard && m_Wand != null)
            {
                if (!m_KeyboardWandAdjusted)
                {
                    m_WandLocalRotation = m_Wand.transform.localRotation;
                    m_KeyboardWandAdjusted = true;
                }
                Vector3 direction = end - m_Wand.transform.position;
                if (direction.sqrMagnitude > .001f)
                    m_Wand.transform.rotation = Quaternion.LookRotation(direction, aim.up);
            }
            m_Target.Wash(end, Time.deltaTime);
            m_HitPoint = end;
            m_HitNormal = normal;
            m_KeyboardSpray = keyboard;
            m_Spraying = true;
        }

        void LateUpdate()
        {
            RefreshStreamGeometry();
            if (!m_Spraying || m_Wand == null || m_Wand.tip == null)
                return;
            Vector3 start = m_Wand.tip.position;
            Vector3 end = m_HitPoint;
            if (m_Audio.isActiveAndEnabled && !m_Audio.isPlaying)
                m_Audio.Play();
            for (int i = 0; i < 3; i++)
            {
                float t = Random.value;
                m_Drops.Emit(new ParticleSystem.EmitParams {
                    position = Vector3.Lerp(start, end, t),
                    velocity = (end - start).normalized * Random.Range(3f, 6f) + Random.insideUnitSphere * .3f,
                    startLifetime = Mathf.Min(.15f, (1f - t) * Vector3.Distance(start, end) / 6f + .02f)
                }, 1);
                m_Splash.Emit(new ParticleSystem.EmitParams {
                    position = end + m_HitNormal * .015f,
                    velocity = m_HitNormal * Random.Range(.3f, .9f) + Random.insideUnitSphere * .5f
                }, 1);
            }
        }

        void RefreshStreamGeometry()
        {
            if (!m_Spraying || m_Wand == null || !m_Wand.isActiveAndEnabled || m_Wand.tip == null)
            {
                if (m_Stream != null)
                    m_Stream.enabled = false;
                return;
            }
            if (m_KeyboardSpray)
            {
                Vector3 direction = m_HitPoint - m_Wand.transform.position;
                if (direction.sqrMagnitude > .001f)
                    m_Wand.transform.rotation = Quaternion.LookRotation(direction, Camera.main != null ? Camera.main.transform.up : Vector3.up);
            }
            Vector3 start = m_Wand.tip.position;
            m_Stream.transform.position = start;
            for (int i = 0; i < m_Stream.positionCount; i++)
            {
                float t = (float)i / (m_Stream.positionCount - 1);
                m_Stream.SetPosition(i, Vector3.Lerp(start, m_HitPoint, t));
            }
            m_Stream.enabled = true;
        }

        void StopWater()
        {
            if (m_KeyboardWandAdjusted && m_Wand != null)
                m_Wand.transform.localRotation = m_WandLocalRotation;
            m_KeyboardWandAdjusted = false;
            m_Spraying = false;
            if (m_Stream != null)
                m_Stream.enabled = false;
            if (m_Audio != null && m_Audio.isPlaying)
                m_Audio.Stop();
        }

        ParticleSystem CreateParticles(string name, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = .25f;
            main.startSize = size;
            main.startColor = new Color(.65f, .81f, .87f);
            main.gravityModifier = .6f;
            main.maxParticles = 180;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = m_Material;
            particles.Play();
            return particles;
        }

        static AudioClip CreateWaterSound()
        {
            const int samples = 44100 * 2;
            var data = new float[samples];
            var random = new System.Random(481);
            float filtered = 0f;
            for (int i = 0; i < samples; i++)
            {
                float noise = (float)random.NextDouble() * 2f - 1f;
                filtered = Mathf.Lerp(filtered, noise, .18f);
                float ripple = Mathf.Sin(i * .004f) * .12f + Mathf.Sin(i * .0017f) * .08f;
                float fade = Mathf.Clamp01(Mathf.Min(i, samples - 1 - i) / 900f);
                data[i] = (filtered * .85f + noise * .12f) * (.8f + ripple) * fade;
            }
            var clip = AudioClip.Create("Running spray water", samples, 1, 44100, false);
            clip.SetData(data, 0);
            return clip;
        }

        void OnGUI()
        {
            if (XRSettings.isDeviceActive || Keyboard.current == null || GameFlow.state != GameState.Playing)
                return;
            if (m_HintStyle == null)
                m_HintStyle = new GUIStyle(GUI.skin.box) { fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            if (m_Target != null)
            {
                GUI.Box(new Rect(Screen.width * .5f - 240f, Screen.height - 65f, 480f, 55f),
                    m_Spraying ? $"Washing graffiti — {Mathf.RoundToInt(m_Target.progress * 100f)}%"
                        : "Hold T to wash this graffiti", m_HintStyle);
                GUI.Label(new Rect(Screen.width * .5f - 8f, Screen.height * .5f - 12f, 24f, 24f), "+");
            }
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
            m_Trigger?.Dispose();
            if (m_Material != null)
                Destroy(m_Material);
            if (m_WaterSound != null)
                Destroy(m_WaterSound);
        }
    }
}
