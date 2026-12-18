using System.Collections;
using System.Collections.Generic;
using ArcaneRestoration.People;
using ArcaneRestoration.UI;
using ArcaneRestoration.World;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace ArcaneRestoration.Intro
{
    /// <summary>
    /// The opening, all inside <see cref="GameState.Menu"/>: the player sits in a taxi, picks a job in the newspaper
    /// (the difficulty) and rides along the east street. On arrival the screen fades, the player stands in the plaza and
    /// <see cref="GameFlow.StartRun"/> goes on with the tutorial or the game.
    /// </summary>
    [DisallowMultipleComponent]
    public class TaxiIntro : MonoBehaviour
    {
        // The ride: straight, along the street the city bus uses later.
        static readonly Vector3 k_RideStart = new Vector3(23f, .16f, -16f);
        static readonly Vector3 k_RideEnd = new Vector3(23f, .16f, 9f);
        const float k_RideSeconds = 10f;
        const float k_EaseSeconds = 1.5f;
        const float k_LeaveDistance = 10f;

        // Inside the taxi, in its local space. The player sits on the rear right, diagonal to the driver, so the switch
        // panel on the back of the empty front seat is never covered by the driver.
        static readonly Vector3 k_PlayerEyes = new Vector3(.42f, 1.28f, -1f);
        static readonly Vector3 k_DriverHips = new Vector3(-.42f, .70f, .34f);
        static readonly Vector3 k_NewspaperPosition = new Vector3(.42f, .84f, -.58f);
        static readonly Vector3 k_NewspaperEuler = new Vector3(-40f, 0f, 0f);
        static readonly Vector3 k_ScreenPosition = new Vector3(.42f, 1f, .05f);

        const float k_DriverHeight = 1.35f;

        XROrigin m_Origin;
        CharacterController m_Controller;
        Transform m_RigParent;
        Vector3 m_PlazaPosition;
        Quaternion m_PlazaRotation;
        readonly List<LocomotionProvider> m_Stopped = new List<LocomotionProvider>();
        bool m_ControllerWasEnabled;

        Transform m_Taxi;
        NewspaperMenu m_Newspaper;
        Transform m_Driver;
        Transform m_DriverHead;
        Quaternion m_DriverHeadRest;
        Transform m_DriverLegLeft;
        Transform m_DriverLegRight;
        AudioSource m_Engine;
        AudioClip m_EngineClip;
        bool m_JobChosen;
        bool m_Skip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Install()
        {
            if (FindAnyObjectByType<GameFlow>() != null && FindAnyObjectByType<TaxiIntro>() == null)
                new GameObject("Taxi Intro").AddComponent<TaxiIntro>();
        }

        // Black until it is known whether this run starts in the taxi or (Play again) straight in the plaza.
        void Awake() => ScreenFade.Set(1f);

        IEnumerator Start()
        {
            yield return null;
            yield return null;
            m_Origin = FindAnyObjectByType<XROrigin>();
            if (GameFlow.state != GameState.Menu || m_Origin == null || m_Origin.Camera == null)
            {
                yield return ScreenFade.FadeTo(0f, .4f);
                Destroy(gameObject);
                yield break;
            }

            if (!BuildTaxi())
            {
                // Without the models there is no way to pick a job: go straight to the plaza.
                ScreenFade.Set(0f);
                GameFlow.instance.StartRun();
                Destroy(gameObject);
                yield break;
            }

            yield return WaitForHead();
            SeatPlayer();
            yield return ScreenFade.FadeTo(0f, .8f);

            yield return new WaitUntil(() => m_JobChosen);
            yield return new WaitForSeconds(1f);
            yield return Ride();

            yield return ScreenFade.FadeTo(1f, .6f);
            PutPlayerInPlaza();
            Destroy(m_Newspaper.gameObject);
            GameFlow.instance.StartRun();
            yield return ScreenFade.FadeTo(0f, .8f);

            yield return DriveAway();
            Destroy(gameObject);
        }

        // The headset reports its pose some frames after the scene loads; seating the player before that misses the seat.
        IEnumerator WaitForHead()
        {
            var head = m_Origin.Camera.transform;
            float giveUp = Time.unscaledTime + 3f;
            while (XRSettings.isDeviceActive && head.localPosition.sqrMagnitude < 1e-4f && Time.unscaledTime < giveUp)
                yield return null;
            yield return new WaitForSecondsRealtime(.3f);
        }

        bool BuildTaxi()
        {
            m_Taxi = Props.Spawn("Taxi", transform);
            if (m_Taxi == null)
                return false;
            m_Taxi.SetPositionAndRotation(k_RideStart, Quaternion.LookRotation(k_RideEnd - k_RideStart));
            m_Newspaper = NewspaperMenu.Create(m_Taxi);
            if (m_Newspaper == null)
                return false;
            m_Newspaper.transform.localPosition = k_NewspaperPosition;
            m_Newspaper.transform.localRotation = Quaternion.Euler(k_NewspaperEuler);
            m_Newspaper.JobChosen += OnJobChosen;
            m_Newspaper.SkipPressed += () => m_Skip = true;

            var settings = FindAnyObjectByType<StartMenu>();
            if (settings != null)
                settings.MountOn(m_Taxi, k_ScreenPosition, .46f);

            AddRoofSign(new Vector3(0f, 1.90f, -.006f), Quaternion.Euler(0f, 180f, 0f));
            AddRoofSign(new Vector3(0f, 1.90f, -.194f), Quaternion.identity);
            AddDriver();
            AddEngine();
            return true;
        }

        void OnJobChosen(GameSettings.Difficulty difficulty)
        {
            GameSettings.SetDifficulty(difficulty);
            m_JobChosen = true;
        }

        void AddRoofSign(Vector3 position, Quaternion rotation)
        {
            var sign = WorldCanvas.Create("Taxi sign", m_Taxi, new Vector2(560f, 180f), .001f, false);
            sign.localPosition = position;
            sign.localRotation = rotation;
            WorldCanvas.AddText(sign, "<b>TAXI</b>", new Rect(0f, 0f, 560f, 180f), 150f, Color.black, TextAlignmentOptions.Center);
        }

        void AddDriver()
        {
            var people = FindAnyObjectByType<ResidentManager>();
            if (people == null)
                return;
            var seat = new GameObject("Driver").transform;
            seat.SetParent(m_Taxi, false);
            seat.localPosition = new Vector3(k_DriverHips.x, 0f, k_DriverHips.z);
            m_Driver = people.CreateChildVisual(seat, Random.Range(0, 14), k_DriverHeight, out var animator);
            if (m_Driver == null)
                return;
            foreach (var bone in m_Driver.GetComponentsInChildren<Transform>())
            {
                if (bone.name == "leg-left")
                    m_DriverLegLeft = bone;
                else if (bone.name == "leg-right")
                    m_DriverLegRight = bone;
                else if (bone.name == "head")
                {
                    m_DriverHead = bone;
                    m_DriverHeadRest = Quaternion.Inverse(m_Taxi.rotation) * bone.rotation;
                }
            }
            if (animator.runtimeAnimatorController != null)
                animator.SetBool("Sitting", true);
        }

        void LateUpdate()
        {
            if (m_Driver == null || m_DriverLegLeft == null || m_DriverLegRight == null)
                return;
            Vector3 hips = (m_DriverLegLeft.position + m_DriverLegRight.position) * .5f;
            m_Driver.position += m_Taxi.TransformPoint(k_DriverHips) - hips;
            if (m_DriverHead != null)
                m_DriverHead.rotation = m_Taxi.rotation * m_DriverHeadRest;
        }

        static AudioClip CreateEngineSound()
        {
            const int rate = 22050;
            var data = new float[rate];
            for (int i = 0; i < rate; i++)
            {
                // Whole numbers of cycles per second, so the one-second loop has no click.
                float t = 2f * Mathf.PI * i / rate;
                data[i] = (Mathf.Sin(48f * t) * .5f + Mathf.Sin(96f * t) * .3f + Mathf.Sin(144f * t) * .15f)
                          * (.85f + .15f * Mathf.Sin(12f * t));
            }
            var clip = AudioClip.Create("Taxi engine", rate, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void AddEngine()
        {
            m_EngineClip = CreateEngineSound();
            m_Engine = m_Taxi.gameObject.AddComponent<AudioSource>();
            m_Engine.clip = m_EngineClip;
            m_Engine.loop = true;
            m_Engine.spatialBlend = 1f;
            m_Engine.minDistance = 2f;
            m_Engine.maxDistance = 20f;
            m_Engine.volume = .15f;
            m_Engine.Play();
            AudioSettings.OnAudioConfigurationChanged += RemakeEngineSound;
        }

        // A new audio output loses the sounds generated by code.
        void RemakeEngineSound(bool deviceWasChanged)
        {
            if (m_Engine == null)
                return;
            Destroy(m_EngineClip);
            m_Engine.clip = m_EngineClip = CreateEngineSound();
            m_Engine.Play();
        }

        void SeatPlayer()
        {
            var rig = m_Origin.transform;
            m_RigParent = rig.parent;
            m_PlazaPosition = rig.position;
            m_PlazaRotation = rig.rotation;

            foreach (var provider in m_Origin.GetComponentsInChildren<LocomotionProvider>(true))
            {
                if (!provider.enabled || provider is ContinuousTurnProvider || provider is SnapTurnProvider)
                    continue;
                provider.enabled = false;
                m_Stopped.Add(provider);
            }
            m_Controller = m_Origin.GetComponentInChildren<CharacterController>(true);
            if (m_Controller != null)
            {
                m_ControllerWasEnabled = m_Controller.enabled;
                m_Controller.enabled = false;
            }

            rig.SetParent(m_Taxi, true);
            m_Origin.MatchOriginUpCameraForward(Vector3.up, m_Taxi.forward);
            m_Origin.MoveCameraToWorldLocation(m_Taxi.TransformPoint(k_PlayerEyes));
        }

        void PutPlayerInPlaza()
        {
            var rig = m_Origin.transform;
            rig.SetParent(m_RigParent, true);
            m_Origin.MatchOriginUpCameraForward(Vector3.up, m_PlazaRotation * Vector3.forward);
            Vector3 head = m_Origin.Camera.transform.position - rig.position;
            rig.position = m_PlazaPosition - new Vector3(head.x, 0f, head.z);
            Physics.SyncTransforms();
            if (m_Controller != null)
                m_Controller.enabled = m_ControllerWasEnabled;
            foreach (var provider in m_Stopped)
                if (provider != null)
                    provider.enabled = true;
            m_Stopped.Clear();
        }

        // Constant speed with a soft start and stop, and no turns, to be easy on the stomach.
        IEnumerator Ride()
        {
            float length = Vector3.Distance(k_RideStart, k_RideEnd);
            float speed = length / (k_RideSeconds - k_EaseSeconds);
            for (float time = 0f; time < k_RideSeconds && !m_Skip; time += Time.deltaTime)
            {
                float travelled;
                float left = k_RideSeconds - time;
                if (time < k_EaseSeconds)
                    travelled = speed * time * time / (2f * k_EaseSeconds);
                else if (left < k_EaseSeconds)
                    travelled = length - speed * left * left / (2f * k_EaseSeconds);
                else
                    travelled = speed * (time - k_EaseSeconds * .5f);
                m_Taxi.position = Vector3.Lerp(k_RideStart, k_RideEnd, travelled / length);
                m_Engine.pitch = 1f + .5f * Mathf.Clamp01(Mathf.Min(time, left) / k_EaseSeconds);
                yield return null;
            }
            m_Engine.pitch = 1f;
        }

        IEnumerator DriveAway()
        {
            m_Taxi.position = k_RideEnd;
            yield return new WaitForSeconds(3f);
            float speed = 0f;
            for (float travelled = 0f; travelled < k_LeaveDistance; travelled += speed * Time.deltaTime)
            {
                speed = Mathf.MoveTowards(speed, 4f, 2f * Time.deltaTime);
                m_Taxi.position = k_RideEnd + m_Taxi.forward * travelled;
                yield return null;
            }
        }

        void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= RemakeEngineSound;
            if (m_EngineClip != null)
                Destroy(m_EngineClip);
        }
    }
}
