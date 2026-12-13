using System;
using System.Collections;
using System.Collections.Generic;
using ArcaneRestoration.People;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ArcaneRestoration.World
{
    /// <summary>
    /// The end of the game. When the city is clean (<see cref="GameState.Finale"/>), the residents, the pets and the
    /// park children walk to an even circle around the plaza, turn to the player and celebrate. The streets outside
    /// the zones flood with colour, fireworks go up over the roofs, and a few seconds later the summary opens (<see cref="GameState.Summary"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public class FinaleCircle : MonoBehaviour
    {
        /// <summary>True once the circle celebrates. Residents, pets and children cheer while it is on.</summary>
        public static bool celebrating { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => celebrating = false;

        [Tooltip("Centre of the circle (the middle of the plaza).")]
        [SerializeField] Transform m_Centre;
        [Tooltip("Room for each participant along the circle, in metres.")]
        [SerializeField] float m_Spacing = 1.6f;
        [Tooltip("Smallest and largest radius of the circle, in metres.")]
        [SerializeField] Vector2 m_Radius = new Vector2(5f, 9f);
        [Tooltip("Seconds to wait for everyone to arrive before the celebration starts anyway.")]
        [SerializeField] float m_MaxWait = 15f;
        [Tooltip("Seconds of fireworks before the summary opens.")]
        [SerializeField] float m_CelebrationTime = 9f;
        [Tooltip("Seconds for the streets outside the zones to fill with colour.")]
        [SerializeField] float m_ColourTime = 2.5f;

        [Tooltip("Second of the music at which the fireworks go up. The music starts as soon as the city is clean.")]
        [SerializeField] float m_FireworksAt = 17f;
        [Tooltip("Volume of the finale music (Resources/Music/FinaleMusic).")]
        [SerializeField, Range(0f, 1f)] float m_MusicVolume = 0.5f;

        struct Participant
        {
            public Transform transform;
            public Action<Vector3> gather;
            public float order;
        }

        readonly List<Participant> m_Circle = new List<Participant>();
        readonly List<Vector3> m_Slots = new List<Vector3>();
        bool m_Started;
        bool m_FireworksUp;

        void Awake() => celebrating = false;

        void OnEnable() => GameFlow.StateChanged += OnStateChanged;

        void OnDisable() => GameFlow.StateChanged -= OnStateChanged;

        void OnStateChanged(GameState state)
        {
            if (state != GameState.Finale || m_Started)
                return;
            m_Started = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            Vector3 centre = m_Centre != null ? m_Centre.position : Vector3.zero;
            // The music plays while everyone walks to the circle, so nobody waits for the fireworks in silence.
            var music = PlayMusic();
            AssignSlots(centre);

            float end = Time.time + m_MaxWait;
            while (Time.time < end && !EveryoneArrived())
                yield return new WaitForSeconds(0.25f);

            celebrating = true;
            StartCoroutine(SparkleRing());
            StartCoroutine(FillOutsideColour());
            var camera = Camera.main;
            Vector3 ear = camera != null ? camera.transform.position : centre;
            Feedback.Play(Feedback.Sound.SortCorrect, ear);
            Feedback.Play(Feedback.Sound.MessageProgress, ear, 0.8f);
            foreach (var interactor in FindObjectsByType<XRBaseInputInteractor>(FindObjectsInactive.Exclude))
                if (interactor.handedness == InteractorHandedness.Right)
                    interactor.SendHapticImpulse(0.7f, 0.4f);

            // Follow the music itself, so the fireworks stay on the beat. If it stops or is missing, they go up now.
            while (music != null && music.isPlaying && music.time < m_FireworksAt)
                yield return null;
            m_FireworksUp = true;
            Fireworks.Launch(centre);

            yield return new WaitForSeconds(m_CelebrationTime);
            if (GameFlow.instance != null && GameFlow.state == GameState.Finale)
                GameFlow.instance.SetState(GameState.Summary);
        }

        /// <summary>Plays the finale music once, from the walk to the circle to the summary. Without the file, the finale has no music.</summary>
        AudioSource PlayMusic()
        {
            var clip = Resources.Load<AudioClip>("Music/FinaleMusic");
            if (clip == null)
                return null;
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 0f;
            source.volume = m_MusicVolume;
            source.Play();
            return source;
        }

        /// <summary>Gives everyone an evenly spaced place on the circle: people and pets alternate, kept in angle order.</summary>
        void AssignSlots(Vector3 centre)
        {
            var people = new List<Participant>();
            var animals = new List<Participant>();

            var residents = FindAnyObjectByType<ResidentManager>();
            if (residents != null)
                foreach (var resident in residents.residents)
                    if (resident != null)
                        people.Add(new Participant { transform = resident.transform, gather = resident.GatherAt });

            var children = FindAnyObjectByType<ParkChildren>();
            if (children != null)
                for (int i = 0; i < children.count; i++)
                {
                    int index = i;
                    var child = children.ChildTransform(i);
                    if (child != null)
                        people.Add(new Participant { transform = child, gather = slot => children.GatherAt(index, slot) });
                }

            var pets = FindAnyObjectByType<PetManager>();
            if (pets != null)
                foreach (var pet in pets.pets)
                    if (pet != null)
                        animals.Add(new Participant { transform = pet.transform, gather = pet.GatherAt });

            people.Sort((a, b) => Angle(a.transform, centre).CompareTo(Angle(b.transform, centre)));
            animals.Sort((a, b) => Angle(a.transform, centre).CompareTo(Angle(b.transform, centre)));
            for (int i = 0; i < people.Count; i++)
                people[i] = WithOrder(people[i], (i + 0.5f) / people.Count);
            for (int i = 0; i < animals.Count; i++)
                animals[i] = WithOrder(animals[i], (i + 0.5f) / animals.Count);
            m_Circle.AddRange(people);
            m_Circle.AddRange(animals);
            m_Circle.Sort((a, b) => a.order.CompareTo(b.order));

            int n = m_Circle.Count;
            if (n == 0)
                return;
            float radius = Mathf.Clamp(n * m_Spacing / (2f * Mathf.PI), m_Radius.x, m_Radius.y);
            float start = Angle(m_Circle[0].transform, centre);
            for (int i = 0; i < n; i++)
            {
                float angle = (start + i * 360f / n) * Mathf.Deg2Rad;
                Vector3 slot = centre + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                if (NavMesh.SamplePosition(slot, out var hit, 2f, NavMesh.AllAreas))
                    slot = hit.position;
                m_Slots.Add(slot);
                m_Circle[i].gather(slot);
            }
        }

        bool EveryoneArrived()
        {
            for (int i = 0; i < m_Circle.Count; i++)
            {
                var t = m_Circle[i].transform;
                if (t == null || !t.gameObject.activeInHierarchy)
                    continue;
                Vector3 d = t.position - m_Slots[i];
                d.y = 0f;
                if (d.sqrMagnitude > 1.2f * 1.2f)
                    return false;
            }
            return true;
        }

        IEnumerator SparkleRing()
        {
            // Two laps, and more until the fireworks take over.
            for (int lap = 0; m_Slots.Count > 0 && (lap < 2 || !m_FireworksUp); lap++)
                for (int i = 0; i < m_Slots.Count; i++)
                {
                    var category = (WasteCategory)(i % 5);
                    Feedback.Sparkle(m_Slots[i] + Vector3.up * 1.3f, category.BinColour());
                    yield return new WaitForSeconds(0.08f);
                }
        }

        IEnumerator FillOutsideColour()
        {
            var map = FindAnyObjectByType<CityColorMap>();
            if (map == null)
                yield break;
            float from = map.outsideColour;
            for (float t = 0f; t < m_ColourTime; t += Time.deltaTime)
            {
                map.outsideColour = Mathf.Lerp(from, 1f, Mathf.SmoothStep(0f, 1f, t / m_ColourTime));
                yield return null;
            }
            map.outsideColour = 1f;
        }

        static Participant WithOrder(Participant p, float order)
        {
            p.order = order;
            return p;
        }

        static float Angle(Transform t, Vector3 centre)
        {
            Vector3 d = t.position - centre;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }
    }
}
