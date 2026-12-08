using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ArcaneRestoration.World
{
    public enum BirdKind { Pigeon, Crow }

    [DisallowMultipleComponent]
    public class TrashBird : MonoBehaviour
    {
        enum State { WaitingToArrive, FlyingToTrash, Eating, FlyingAway, Gone }

        [SerializeField] float m_FlySpeed = 5.4f;
        [SerializeField] float m_ScareDistance = 2.3f;

        static Material[] s_PigeonMats;
        static Material s_CrowMat;
        static Material s_PigeonWingMat;
        static Material s_BeakOrangeMat;
        static Material s_BeakDarkMat;
        static Material s_EyeMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_PigeonMats = null;
            s_CrowMat = null;
            s_PigeonWingMat = null;
            s_BeakOrangeMat = null;
            s_BeakDarkMat = null;
            s_EyeMat = null;
        }

        CleanableZone m_Zone;
        readonly List<WasteItem> m_ZoneItems = new List<WasteItem>();
        float m_FlyAwayThreshold = 0.5f;

        State m_State = State.FlyingToTrash;
        WasteItem m_TargetItem;

        Vector3 m_P0;
        Vector3 m_P1;
        Vector3 m_P2;
        Vector3 m_P3;
        float m_FlightTime;
        float m_FlightDuration;
        bool m_GroundTakeoff;

        Vector3 m_SmoothedForward = Vector3.forward;
        Vector3 m_PrevFlatForward = Vector3.forward;
        float m_BankAngle;
        float m_FlapIntensity = 1f;
        float m_CurrentFlapSin;
        float m_GlideClock;

        Vector3 m_FleeFlatDir = Vector3.forward;
        float m_FleeTurnRate;
        float m_FleeDuration;
        float m_FleeElapsed;

        float m_DelayTimer;
        float m_EatTimer;
        float m_HopTimer;
        bool m_Hopping;
        Vector3 m_HopStart;
        Vector3 m_HopEnd;
        float m_HopProgress;
        float m_PeckPhase;
        float m_WingPhase;
        Vector3 m_BaseScale;

        Transform m_BodyPivot;
        Transform m_HeadPivot;
        Transform m_TailPivot;
        Transform m_LegL;
        Transform m_LegR;
        Transform m_WingL;
        Transform m_WingR;
        Transform m_WingTipL;
        Transform m_WingTipR;

        void Awake()
        {
            m_BaseScale = transform.localScale;
        }

        void OnDestroy()
        {
            if (m_Zone != null)
                m_Zone.ProgressChanged -= OnZoneProgressChanged;
        }

        public void Init(BirdKind kind, CleanableZone zone, IEnumerable<WasteItem> items, float flyAwayThreshold, float initialDelay = 0f)
        {
            if (m_Zone != null)
                m_Zone.ProgressChanged -= OnZoneProgressChanged;

            m_Zone = zone;
            m_FlyAwayThreshold = flyAwayThreshold;
            m_WingPhase = Random.Range(0f, Mathf.PI * 2f);
            m_PeckPhase = Random.Range(0f, Mathf.PI * 2f);
            m_GlideClock = Random.Range(0f, 1.2f);
            m_BaseScale = Vector3.one * (kind == BirdKind.Crow ? Random.Range(1.0f, 1.15f) : Random.Range(0.9f, 1.05f));
            transform.localScale = m_BaseScale;

            if (m_BodyPivot == null)
                BuildVisual(kind);

            m_ZoneItems.Clear();
            if (items != null)
                m_ZoneItems.AddRange(items);

            if (m_Zone != null)
                m_Zone.ProgressChanged += OnZoneProgressChanged;

            if (ShouldFlyAway())
            {
                m_State = State.Gone;
                gameObject.SetActive(false);
                return;
            }

            if (initialDelay > 0.01f)
            {
                m_DelayTimer = initialDelay;
                m_State = State.WaitingToArrive;
                if (m_BodyPivot != null)
                    m_BodyPivot.gameObject.SetActive(false);
                return;
            }

            BeginInitialFlight();
        }

        void BeginInitialFlight()
        {
            if (m_BodyPivot != null)
                m_BodyPivot.gameObject.SetActive(true);
            if (!TryFlyToNextTrash(1.4f))
            {
                m_State = State.Gone;
                gameObject.SetActive(false);
            }
        }

        void OnZoneProgressChanged(CleanableZone zone)
        {
            if (m_State == State.FlyingAway || m_State == State.Gone)
                return;
            if (ShouldFlyAway())
                BeginFlyingAway();
        }

        bool ShouldFlyAway()
        {
            if (m_Zone != null && m_Zone.progress >= m_FlyAwayThreshold)
                return true;

            for (int i = 0; i < m_ZoneItems.Count; i++)
            {
                WasteItem item = m_ZoneItems[i];
                if (item != null && item.gameObject.activeInHierarchy && !item.isHeld)
                    return false;
            }
            return true;
        }

        void Update()
        {
            if (m_State == State.Gone)
                return;

            if ((m_State == State.Eating || m_State == State.FlyingToTrash) && Camera.main != null)
            {
                Vector3 difference = transform.position - Camera.main.transform.position;
                if (new Vector2(difference.x, difference.z).sqrMagnitude < m_ScareDistance * m_ScareDistance
                    && Mathf.Abs(difference.y) < 3f)
                    BeginFlyingAway(Camera.main.transform.position);
            }
            switch (m_State)
            {
                case State.WaitingToArrive:
                    m_DelayTimer -= Time.deltaTime;
                    if (m_DelayTimer <= 0f)
                    {
                        if (ShouldFlyAway())
                        {
                            m_State = State.Gone;
                            gameObject.SetActive(false);
                            return;
                        }
                        BeginInitialFlight();
                    }
                    return;

                case State.FlyingToTrash:
                    UpdateFlightToTrash();
                    break;

                case State.Eating:
                    UpdateEating();
                    break;

                case State.FlyingAway:
                    UpdateFlyingAway();
                    break;
            }

            Animate();
        }

        void UpdateFlightToTrash()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            m_FlightTime += dt;
            float t = Mathf.Clamp01(m_FlightTime / Mathf.Max(0.1f, m_FlightDuration));
            float u = RemapFlightProgress(t);

            Vector3 pos = CubicBezier(m_P0, m_P1, m_P2, m_P3, u);
            Vector3 tangent = CubicBezierDerivative(m_P0, m_P1, m_P2, m_P3, u);
            if (tangent.sqrMagnitude < 1e-5f)
                tangent = m_SmoothedForward;
            Vector3 desiredDir = tangent.normalized;

            m_SmoothedForward = Vector3.Slerp(m_SmoothedForward, desiredDir, 9f * dt).normalized;

            Vector3 flatFwd = new Vector3(m_SmoothedForward.x, 0f, m_SmoothedForward.z);
            if (flatFwd.sqrMagnitude < 1e-5f)
                flatFwd = m_PrevFlatForward;
            flatFwd.Normalize();

            float signedYawDelta = Vector3.SignedAngle(m_PrevFlatForward, flatFwd, Vector3.up);
            float yawRate = signedYawDelta / dt;
            m_PrevFlatForward = flatFwd;

            float flareLevel = t > 0.80f ? Mathf.InverseLerp(0.95f, 0.80f, t) : 1f;
            float targetBank = Mathf.Clamp(-yawRate * 0.22f, -36f, 36f) * flareLevel;
            m_BankAngle = Mathf.Lerp(m_BankAngle, targetBank, 7f * dt);

            float yaw = Mathf.Atan2(flatFwd.x, flatFwd.z) * Mathf.Rad2Deg;
            float cruisePitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(m_SmoothedForward.y, -0.95f, 0.95f)) * Mathf.Rad2Deg, -26f, 28f);
            float pitch = cruisePitch;

            if (t > 0.76f)
            {
                float flarePhase = Mathf.InverseLerp(0.76f, 0.93f, t);
                float settle = t > 0.93f ? Mathf.InverseLerp(1f, 0.93f, t) : 1f;
                float flarePitch = Mathf.Lerp(cruisePitch, -22f, flarePhase);
                pitch = Mathf.Lerp(0f, flarePitch, settle);
            }

            transform.SetPositionAndRotation(pos, Quaternion.Euler(pitch, yaw, m_BankAngle));

            if (t >= 1f)
            {
                transform.position = m_P3;
                m_BankAngle = 0f;
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);

                if (ShouldFlyAway())
                {
                    BeginFlyingAway();
                    return;
                }

                if (m_TargetItem == null || !m_TargetItem.gameObject.activeInHierarchy || m_TargetItem.isHeld)
                {
                    if (!TryFlyToNextTrash(1.2f))
                        BeginFlyingAway();
                    return;
                }

                FaceTargetItem();
                m_State = State.Eating;
                m_EatTimer = Random.Range(4.0f, 7.0f);
                m_HopTimer = Random.Range(1.8f, 3.2f);
                m_Hopping = false;
            }
        }

        void UpdateEating()
        {
            if (ShouldFlyAway())
            {
                BeginFlyingAway();
                return;
            }

            bool targetLost = m_TargetItem == null || !m_TargetItem.gameObject.activeInHierarchy || m_TargetItem.isHeld;
            m_EatTimer -= Time.deltaTime;

            if (targetLost || m_EatTimer <= 0f)
            {
                m_Hopping = false;
                if (ShouldFlyAway() || !TryFlyToNextTrash(1f))
                    BeginFlyingAway();
                return;
            }

            if (m_Hopping)
            {
                m_HopProgress += Time.deltaTime * 3.8f;
                float u = Mathf.Clamp01(m_HopProgress);
                Vector3 pos = Vector3.Lerp(m_HopStart, m_HopEnd, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * 0.14f;
                transform.position = pos;
                if (u >= 1f)
                {
                    transform.position = m_HopEnd;
                    m_Hopping = false;
                }
            }
            else
            {
                m_HopTimer -= Time.deltaTime;
                if (m_HopTimer <= 0f)
                {
                    m_HopTimer = Random.Range(1.8f, 3.2f);
                    TryStartGroundHop();
                }
            }

            FaceTargetItem();
        }

        void TryStartGroundHop()
        {
            if (m_TargetItem == null)
                return;

            Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(0.28f, 0.52f);
            Vector3 candidate = m_TargetItem.transform.position + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            {
                m_HopStart = transform.position;
                m_HopEnd = hit.position;
                m_HopProgress = 0f;
                m_Hopping = true;
            }
        }

        void UpdateFlyingAway()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            m_FleeElapsed += dt;
            float t = Mathf.Clamp01(m_FleeElapsed / m_FleeDuration);

            m_FleeFlatDir = (Quaternion.Euler(0f, m_FleeTurnRate * dt, 0f) * m_FleeFlatDir).normalized;
            float horizSpeed = Mathf.Lerp(3.2f, 8.2f, Mathf.SmoothStep(0f, 1f, t * 1.4f));
            float climbSpeed = Mathf.Lerp(3.6f, 4.6f, t);

            Vector3 velocity = m_FleeFlatDir * horizSpeed + Vector3.up * climbSpeed;
            transform.position += velocity * dt;

            float targetBank = Mathf.Clamp(-m_FleeTurnRate * 0.65f, -34f, 34f);
            m_BankAngle = Mathf.Lerp(m_BankAngle, targetBank, 5f * dt);

            float yaw = Mathf.Atan2(m_FleeFlatDir.x, m_FleeFlatDir.z) * Mathf.Rad2Deg;
            float climbPitch = Mathf.Clamp(-Mathf.Asin(velocity.normalized.y) * Mathf.Rad2Deg, -28f, 10f);
            transform.rotation = Quaternion.Euler(climbPitch, yaw, m_BankAngle);

            float remaining = m_FleeDuration - m_FleeElapsed;
            if (remaining <= 0.7f)
            {
                float shrink = Mathf.Clamp01(remaining / 0.7f);
                transform.localScale = m_BaseScale * shrink;
            }

            if (m_FleeElapsed >= m_FleeDuration)
            {
                m_State = State.Gone;
                gameObject.SetActive(false);
            }
        }

        bool TryFlyToNextTrash(float arcHeight)
        {
            var groundCandidates = new List<WasteItem>();
            var fallbackCandidates = new List<WasteItem>();

            for (int i = 0; i < m_ZoneItems.Count; i++)
            {
                WasteItem item = m_ZoneItems[i];
                if (item == null || !item.gameObject.activeInHierarchy || item.isHeld)
                    continue;
                if (!item.isFloating)
                    groundCandidates.Add(item);
                else
                    fallbackCandidates.Add(item);
            }

            List<WasteItem> pool = groundCandidates.Count > 0 ? groundCandidates : fallbackCandidates;
            if (pool.Count == 0)
                return false;

            WasteItem chosen = pool[Random.Range(0, pool.Count)];
            if (pool.Count > 1 && chosen == m_TargetItem)
                chosen = pool[(pool.IndexOf(chosen) + 1) % pool.Count];

            m_TargetItem = chosen;
            Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(0.30f, 0.50f);
            Vector3 rawSpot = chosen.transform.position + new Vector3(offset.x, 0f, offset.y);
            Vector3 landPos = new Vector3(rawSpot.x, 0.16f, rawSpot.z);

            if (NavMesh.SamplePosition(rawSpot, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                landPos = hit.position;

            m_P0 = transform.position;
            m_P3 = landPos;

            Vector3 flat = m_P3 - m_P0;
            flat.y = 0f;
            float horizDist = flat.magnitude;
            Vector3 fwd = horizDist > 0.2f ? flat / horizDist : new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
            if (fwd.sqrMagnitude < 0.01f)
                fwd = Vector3.forward;

            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            float sideSign = Random.value < 0.5f ? -1f : 1f;
            Vector3 side = right * (sideSign * Mathf.Clamp(horizDist * Random.Range(0.22f, 0.42f), 0.7f, 3.8f));

            m_GroundTakeoff = m_P0.y < 0.5f;
            float peakLift = Mathf.Clamp(arcHeight + horizDist * 0.22f, 1.1f, 3.6f);

            if (m_GroundTakeoff)
            {
                m_P1 = m_P0 + fwd * (horizDist * 0.28f) + side * 0.7f + Vector3.up * peakLift;
            }
            else
            {
                m_P1 = Vector3.Lerp(m_P0, m_P3, 0.33f) + side + Vector3.up * 0.8f;
            }

            m_P2 = Vector3.Lerp(m_P0, m_P3, 0.72f) + side * 0.45f + Vector3.up * Mathf.Clamp(0.65f + horizDist * 0.14f, 0.7f, 2.2f);

            float approxArcLength = Vector3.Distance(m_P0, m_P1) + Vector3.Distance(m_P1, m_P2) + Vector3.Distance(m_P2, m_P3);
            m_FlightDuration = Mathf.Clamp(approxArcLength / m_FlySpeed, 0.75f, 3.2f);
            m_FlightTime = 0f;
            m_BankAngle = 0f;

            Vector3 initTangent = CubicBezierDerivative(m_P0, m_P1, m_P2, m_P3, 0.02f);
            m_SmoothedForward = initTangent.sqrMagnitude > 0.001f ? initTangent.normalized : fwd;
            m_PrevFlatForward = new Vector3(m_SmoothedForward.x, 0f, m_SmoothedForward.z);
            if (m_PrevFlatForward.sqrMagnitude < 0.001f)
                m_PrevFlatForward = fwd;
            m_PrevFlatForward.Normalize();

            m_State = State.FlyingToTrash;
            return true;
        }

        void BeginFlyingAway(Vector3? threat = null)
        {
            m_Hopping = false;
            m_State = State.FlyingAway;
            m_FleeDuration = 3.6f;
            m_FleeElapsed = 0f;

            Vector3 away = threat.HasValue ? transform.position - threat.Value
                : new Vector3(transform.position.x, 0f, transform.position.z);
            if (away.sqrMagnitude < 0.25f)
                away = Random.insideUnitSphere;
            away.y = 0f;
            away.Normalize();

            m_FleeFlatDir = (Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * away).normalized;
            m_FleeTurnRate = Random.Range(22f, 42f) * (Random.value < 0.5f ? -1f : 1f);
            m_BankAngle = 0f;
        }

        void FaceTargetItem()
        {
            if (m_TargetItem == null)
                return;
            Vector3 dir = m_TargetItem.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), 10f * Time.deltaTime);
        }

        static float RemapFlightProgress(float t)
        {
            float smooth = t * t * (3f - 2f * t);
            return Mathf.Lerp(t, smooth, 0.65f);
        }

        static Vector3 CubicBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
        {
            float inv = 1f - u;
            return inv * inv * inv * p0
                 + 3f * inv * inv * u * p1
                 + 3f * inv * u * u * p2
                 + u * u * u * p3;
        }

        static Vector3 CubicBezierDerivative(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
        {
            float inv = 1f - u;
            return 3f * inv * inv * (p1 - p0)
                 + 6f * inv * u * (p2 - p1)
                 + 3f * u * u * (p3 - p2);
        }

        void Animate()
        {
            bool flying = m_State == State.FlyingToTrash || m_State == State.FlyingAway;

            if (flying)
            {
                AnimateFlight();
            }
            else
            {
                AnimateEating();
            }
        }

        void AnimateFlight()
        {
            float dt = Time.deltaTime;
            float t = m_State == State.FlyingToTrash
                ? Mathf.Clamp01(m_FlightTime / Mathf.Max(0.1f, m_FlightDuration))
                : 0f;

            bool brakingFlare = m_State == State.FlyingToTrash && t > 0.78f;
            bool climbing = m_State == State.FlyingAway || m_SmoothedForward.y > -0.05f || (m_GroundTakeoff && t < 0.35f);

            float targetFlapIntensity;
            float flapSpeed;

            if (brakingFlare)
            {
                targetFlapIntensity = 1f;
                flapSpeed = 36f;
            }
            else if (climbing)
            {
                targetFlapIntensity = 1f;
                flapSpeed = 28f;
            }
            else
            {
                m_GlideClock = Mathf.Repeat(m_GlideClock + dt, 1.0f);
                targetFlapIntensity = m_GlideClock < 0.45f ? 1f : 0f;
                flapSpeed = 26f;
            }

            m_FlapIntensity = Mathf.MoveTowards(m_FlapIntensity, targetFlapIntensity, 6f * dt);
            m_WingPhase += dt * flapSpeed;
            m_CurrentFlapSin = Mathf.Sin(m_WingPhase);

            float glideAngle = 12f;
            float flapDelta = m_CurrentFlapSin * 44f;
            float leftInnerZ = Mathf.Lerp(-glideAngle, -10f - flapDelta, m_FlapIntensity);
            float rightInnerZ = Mathf.Lerp(glideAngle, 10f + flapDelta, m_FlapIntensity);

            float sweepYaw = brakingFlare ? 16f : 0f;
            float brakePitch = brakingFlare ? -16f : 0f;

            if (m_WingL != null) m_WingL.localRotation = Quaternion.Euler(brakePitch, sweepYaw, leftInnerZ);
            if (m_WingR != null) m_WingR.localRotation = Quaternion.Euler(brakePitch, -sweepYaw, rightInnerZ);

            float tipLag = Mathf.Sin(m_WingPhase - 0.75f);
            float tipFlapAngle = tipLag * 24f - 10f;
            float leftTipZ = Mathf.Lerp(-4f, -tipFlapAngle, m_FlapIntensity);
            float rightTipZ = Mathf.Lerp(4f, tipFlapAngle, m_FlapIntensity);

            if (m_WingTipL != null) m_WingTipL.localRotation = Quaternion.Euler(0f, 0f, leftTipZ);
            if (m_WingTipR != null) m_WingTipR.localRotation = Quaternion.Euler(0f, 0f, rightTipZ);

            float heave = -m_CurrentFlapSin * 0.016f * m_FlapIntensity;
            if (m_BodyPivot != null)
            {
                m_BodyPivot.localPosition = new Vector3(0f, 0.08f + heave, 0f);
                m_BodyPivot.localRotation = Quaternion.Euler(-8f, 0f, 0f);
            }
            if (m_HeadPivot != null)
                m_HeadPivot.localRotation = Quaternion.Euler(10f, 0f, 0f);

            float legExtend = m_State == State.FlyingToTrash && t > 0.75f ? Mathf.InverseLerp(0.75f, 0.96f, t) : 0f;
            float legPitch = Mathf.Lerp(68f, -18f, legExtend);
            if (m_LegL != null) m_LegL.localRotation = Quaternion.Euler(legPitch, 0f, 0f);
            if (m_LegR != null) m_LegR.localRotation = Quaternion.Euler(legPitch, 0f, 0f);

            if (m_TailPivot != null)
            {
                float tailPitch = Mathf.Lerp(14f, 34f, legExtend);
                float tailScaleX = Mathf.Lerp(1f, 1.45f, legExtend);
                m_TailPivot.localRotation = Quaternion.Euler(tailPitch, 0f, 0f);
                m_TailPivot.localScale = new Vector3(tailScaleX, 1f, 1f);
            }
        }

        void AnimateEating()
        {
            if (m_WingL != null) m_WingL.localRotation = Quaternion.Euler(8f, 10f, 72f);
            if (m_WingR != null) m_WingR.localRotation = Quaternion.Euler(8f, -10f, -72f);
            if (m_WingTipL != null) m_WingTipL.localRotation = Quaternion.Euler(0f, 0f, 14f);
            if (m_WingTipR != null) m_WingTipR.localRotation = Quaternion.Euler(0f, 0f, -14f);

            if (m_LegL != null) m_LegL.localRotation = Quaternion.identity;
            if (m_LegR != null) m_LegR.localRotation = Quaternion.identity;
            if (m_TailPivot != null)
            {
                m_TailPivot.localRotation = Quaternion.Euler(18f, 0f, 0f);
                m_TailPivot.localScale = Vector3.one;
            }

            m_PeckPhase += Time.deltaTime * 10f;
            float cycle = Mathf.Repeat(m_PeckPhase, Mathf.PI * 4f);
            float peck = cycle < Mathf.PI * 1.5f ? Mathf.Max(0f, Mathf.Sin(cycle * 2f)) : 0f;

            if (m_BodyPivot != null)
            {
                m_BodyPivot.localPosition = new Vector3(0f, 0.085f - peck * 0.015f, 0f);
                m_BodyPivot.localRotation = Quaternion.Euler(peck * 32f, 0f, 0f);
            }
            if (m_HeadPivot != null)
            {
                float lookYaw = peck > 0.05f ? 0f : Mathf.Sin(m_PeckPhase * 0.35f) * 24f;
                m_HeadPivot.localRotation = Quaternion.Euler(peck * 34f, lookYaw, 0f);
            }
        }

        void BuildVisual(BirdKind kind)
        {
            EnsureMaterials();

            Material bodyMat = kind == BirdKind.Crow
                ? s_CrowMat
                : s_PigeonMats[Random.Range(0, s_PigeonMats.Length)];
            Material wingMat = kind == BirdKind.Crow ? s_CrowMat : s_PigeonWingMat;
            Material beakMat = kind == BirdKind.Crow ? s_BeakDarkMat : s_BeakOrangeMat;

            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localPosition = new Vector3(0f, 0.085f, 0f);
            m_BodyPivot = bodyGo.transform;

            CreatePart(PrimitiveType.Sphere, "Torso", m_BodyPivot, Vector3.zero, Quaternion.Euler(-15f, 0f, 0f), new Vector3(0.11f, 0.105f, 0.17f), bodyMat);

            var tailGo = new GameObject("Tail");
            tailGo.transform.SetParent(m_BodyPivot, false);
            tailGo.transform.localPosition = new Vector3(0f, -0.01f, -0.075f);
            m_TailPivot = tailGo.transform;
            CreatePart(PrimitiveType.Cube, "TailMesh", m_TailPivot, new Vector3(0f, 0f, -0.045f), Quaternion.identity, new Vector3(0.055f, 0.014f, 0.095f), wingMat);

            var legLGo = new GameObject("Leg_L");
            legLGo.transform.SetParent(m_BodyPivot, false);
            legLGo.transform.localPosition = new Vector3(-0.024f, -0.035f, 0f);
            m_LegL = legLGo.transform;
            CreatePart(PrimitiveType.Cylinder, "LegMesh", m_LegL, new Vector3(0f, -0.025f, 0f), Quaternion.identity, new Vector3(0.012f, 0.04f, 0.012f), beakMat);

            var legRGo = new GameObject("Leg_R");
            legRGo.transform.SetParent(m_BodyPivot, false);
            legRGo.transform.localPosition = new Vector3(0.024f, -0.035f, 0f);
            m_LegR = legRGo.transform;
            CreatePart(PrimitiveType.Cylinder, "LegMesh", m_LegR, new Vector3(0f, -0.025f, 0f), Quaternion.identity, new Vector3(0.012f, 0.04f, 0.012f), beakMat);

            var headGo = new GameObject("Head");
            headGo.transform.SetParent(m_BodyPivot, false);
            headGo.transform.localPosition = new Vector3(0f, 0.055f, 0.065f);
            m_HeadPivot = headGo.transform;

            CreatePart(PrimitiveType.Sphere, "Skull", m_HeadPivot, Vector3.zero, Quaternion.identity, new Vector3(0.072f, 0.070f, 0.078f), bodyMat);
            CreatePart(PrimitiveType.Capsule, "Beak", m_HeadPivot, new Vector3(0f, -0.005f, 0.048f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.020f, 0.024f, 0.018f), beakMat);
            CreatePart(PrimitiveType.Sphere, "Eye_L", m_HeadPivot, new Vector3(-0.024f, 0.012f, 0.028f), Quaternion.identity, Vector3.one * 0.014f, s_EyeMat);
            CreatePart(PrimitiveType.Sphere, "Eye_R", m_HeadPivot, new Vector3(0.024f, 0.012f, 0.028f), Quaternion.identity, Vector3.one * 0.014f, s_EyeMat);

            var wingLGo = new GameObject("Wing_L");
            wingLGo.transform.SetParent(m_BodyPivot, false);
            wingLGo.transform.localPosition = new Vector3(-0.048f, 0.02f, 0.015f);
            m_WingL = wingLGo.transform;
            CreatePart(PrimitiveType.Cube, "InnerWing", m_WingL, new Vector3(-0.048f, 0f, -0.008f), Quaternion.identity, new Vector3(0.095f, 0.013f, 0.095f), wingMat);

            var wingTipLGo = new GameObject("WingTip_L");
            wingTipLGo.transform.SetParent(m_WingL, false);
            wingTipLGo.transform.localPosition = new Vector3(-0.092f, 0f, -0.005f);
            m_WingTipL = wingTipLGo.transform;
            CreatePart(PrimitiveType.Cube, "OuterWing", m_WingTipL, new Vector3(-0.050f, 0f, -0.012f), Quaternion.Euler(0f, 14f, 0f), new Vector3(0.105f, 0.010f, 0.072f), wingMat);

            var wingRGo = new GameObject("Wing_R");
            wingRGo.transform.SetParent(m_BodyPivot, false);
            wingRGo.transform.localPosition = new Vector3(0.048f, 0.02f, 0.015f);
            m_WingR = wingRGo.transform;
            CreatePart(PrimitiveType.Cube, "InnerWing", m_WingR, new Vector3(0.048f, 0f, -0.008f), Quaternion.identity, new Vector3(0.095f, 0.013f, 0.095f), wingMat);

            var wingTipRGo = new GameObject("WingTip_R");
            wingTipRGo.transform.SetParent(m_WingR, false);
            wingTipRGo.transform.localPosition = new Vector3(0.092f, 0f, -0.005f);
            m_WingTipR = wingTipRGo.transform;
            CreatePart(PrimitiveType.Cube, "OuterWing", m_WingTipR, new Vector3(0.050f, 0f, -0.012f), Quaternion.Euler(0f, -14f, 0f), new Vector3(0.105f, 0.010f, 0.072f), wingMat);
        }

        static void CreatePart(PrimitiveType type, string partName, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            var col = go.GetComponent<Collider>();
            if (col != null)
                Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
                mr.sharedMaterial = mat;
        }

        static void EnsureMaterials()
        {
            if (s_PigeonMats != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            s_PigeonMats = new[]
            {
                CreateMat(shader, new Color(0.55f, 0.59f, 0.65f)),
                CreateMat(shader, new Color(0.66f, 0.67f, 0.70f)),
            };
            s_PigeonWingMat = CreateMat(shader, new Color(0.35f, 0.38f, 0.44f));
            s_CrowMat = CreateMat(shader, new Color(0.13f, 0.14f, 0.17f));
            s_BeakOrangeMat = CreateMat(shader, new Color(0.88f, 0.52f, 0.18f));
            s_BeakDarkMat = CreateMat(shader, new Color(0.24f, 0.24f, 0.26f));
            s_EyeMat = CreateMat(shader, new Color(0.04f, 0.04f, 0.05f));
        }

        static Material CreateMat(Shader shader, Color colour)
        {
            var mat = new Material(shader) { enableInstancing = true };
            mat.color = colour;
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", colour);
            return mat;
        }
    }
}
