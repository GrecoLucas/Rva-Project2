using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArcaneRestoration.World
{
    /// <summary>
    /// The fireworks and confetti of the finale. Rockets climb behind the buildings, on the side the player is looking at,
    /// and burst high above the roofs in different shapes. An opening barrage slows down to a few rockets, which go on
    /// until the scene is reloaded.
    /// </summary>
    [DisallowMultipleComponent]
    public class Fireworks : MonoBehaviour
    {
        const float k_BarrageSeconds = 25f;
        const float k_ConfettiSeconds = 12f;
        const float k_ClimbSeconds = 1.4f;
        const int k_Voices = 4;

        static readonly Vector2 k_Distance = new Vector2(32f, 44f);
        static readonly Vector2 k_Height = new Vector2(26f, 38f);

        static readonly Color[] k_Colours =
        {
            new Color(1f, .30f, .28f), new Color(1f, .78f, .25f), new Color(.35f, 1f, .50f),
            new Color(.35f, .65f, 1f), new Color(.85f, .45f, 1f), new Color(1f, .50f, .80f), new Color(.45f, 1f, .95f)
        };
        static readonly Color k_Gold = new Color(1f, .74f, .34f);

        Vector3 m_Centre;
        Texture2D m_Glow;
        Material m_StarMaterial;
        Material m_ConfettiMaterial;
        ParticleSystem m_Stars;
        ParticleSystem m_Willow;
        ParticleSystem m_Sparks;
        ParticleSystem m_Confetti;
        AudioClip m_Boom;
        readonly AudioSource[] m_Voices = new AudioSource[k_Voices];
        int m_NextVoice;

        public static void Launch(Vector3 centre)
        {
            if (FindAnyObjectByType<Fireworks>() != null)
                return;
            new GameObject("Fireworks").AddComponent<Fireworks>().m_Centre = centre;
        }

        void Awake()
        {
            m_Glow = MakeGlow();
            m_StarMaterial = MakeMaterial(BlendMode.One, m_Glow);
            m_ConfettiMaterial = MakeMaterial(BlendMode.OneMinusSrcAlpha, null);

            m_Stars = MakeStars("Stars", 900, 1.7f, .35f);
            m_Willow = MakeStars("Willow", 260, 1.1f, .55f);
            var trails = m_Willow.trails;
            trails.enabled = true;
            trails.lifetime = .3f;
            trails.minVertexDistance = .5f;
            trails.dieWithParticles = false;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(.6f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            m_Willow.GetComponent<ParticleSystemRenderer>().trailMaterial = m_StarMaterial;
            m_Sparks = MakeStars("Rocket sparks", 300, 1f, .5f);
            m_Confetti = MakeConfetti();

            m_Boom = MakeBoom();
            for (int i = 0; i < k_Voices; i++)
            {
                var voice = new GameObject("Boom " + i).AddComponent<AudioSource>();
                voice.transform.SetParent(transform, false);
                voice.playOnAwake = false;
                voice.clip = m_Boom;
                voice.spatialBlend = .6f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = 20f;
                voice.maxDistance = 120f;
                m_Voices[i] = voice;
            }
        }

        IEnumerator Start()
        {
            StartCoroutine(DropConfetti());
            for (int i = 0; i < 3; i++)
            {
                StartCoroutine(Rocket((i - 1) * 28f, i));
                yield return new WaitForSeconds(.25f);
            }
            float barrageEnd = Time.time + k_BarrageSeconds;
            for (int shape = 0; ; shape++)
            {
                bool barrage = Time.time < barrageEnd;
                yield return new WaitForSeconds(barrage ? Random.Range(.5f, 1.1f) : Random.Range(2f, 3.5f));
                StartCoroutine(Rocket(Random.Range(-50f, 50f), shape));
            }
        }

        IEnumerator Rocket(float angle, int shape)
        {
            var head = Camera.main;
            Vector3 forward = head != null ? Vector3.ProjectOnPlane(head.transform.forward, Vector3.up) : Vector3.forward;
            if (forward.sqrMagnitude < 1e-4f)
                forward = Vector3.forward;
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * forward.normalized;
            Vector3 from = m_Centre + direction * Random.Range(k_Distance.x, k_Distance.y);
            Vector3 to = from + Vector3.up * Random.Range(k_Height.x, k_Height.y)
                         + new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f));

            for (float time = 0f; time < k_ClimbSeconds; time += Time.deltaTime)
            {
                float t = time / k_ClimbSeconds;
                Vector3 position = Vector3.Lerp(from, to, 1f - (1f - t) * (1f - t));
                for (int i = 0; i < 2; i++)
                    Emit(m_Sparks, position + Random.insideUnitSphere * .15f,
                        Vector3.down * 2f + Random.insideUnitSphere, k_Gold, Random.Range(.25f, .45f), Random.Range(.3f, .6f));
                yield return null;
            }
            Burst(to, shape);
        }

        void Burst(Vector3 position, int shape)
        {
            Color colour = k_Colours[Random.Range(0, k_Colours.Length)];
            Color second = k_Colours[Random.Range(0, k_Colours.Length)];
            Emit(m_Stars, position, Vector3.zero, Color.Lerp(colour, Color.white, .6f), 11f, .22f);

            switch (shape % 4)
            {
                case 0: // A full ball with a heart of another colour
                    Ball(m_Stars, position, 110, 17f, colour, .55f, 2.1f);
                    Ball(m_Stars, position, 45, 8f, second, .45f, 1.7f);
                    break;
                case 1: // A golden willow that rains down
                    Ball(m_Willow, position, 60, 11f, k_Gold, .38f, 3.4f);
                    break;
                case 2: // A ball inside a tilted ring
                    Ball(m_Stars, position, 60, 10f, colour, .5f, 1.9f);
                    Quaternion tilt = Quaternion.Euler(Random.Range(-35f, 35f), 0f, Random.Range(-35f, 35f));
                    for (int i = 0; i < 48; i++)
                        Emit(m_Stars, position, tilt * Quaternion.Euler(0f, i * 7.5f, 0f) * Vector3.forward * 19f, second, .55f, 2.1f);
                    break;
                default: // Two colours, half and half
                    Vector3 split = Random.onUnitSphere;
                    for (int i = 0; i < 130; i++)
                    {
                        Vector3 way = OnSphere(i, 130);
                        Emit(m_Stars, position, way * Random.Range(15f, 17f), Vector3.Dot(way, split) > 0f ? colour : second,
                            .55f, Random.Range(1.8f, 2.3f));
                    }
                    break;
            }

            var voice = m_Voices[m_NextVoice];
            m_NextVoice = (m_NextVoice + 1) % k_Voices;
            voice.transform.position = position;
            voice.pitch = Random.Range(.85f, 1.15f);
            voice.volume = Random.Range(.4f, .6f);
            // Far away, the sound arrives after the light.
            voice.PlayDelayed(.12f);
        }

        static void Ball(ParticleSystem system, Vector3 position, int count, float speed, Color colour, float size, float lifetime)
        {
            for (int i = 0; i < count; i++)
                Emit(system, position, OnSphere(i, count) * (speed * Random.Range(.92f, 1.05f)), colour, size,
                    lifetime * Random.Range(.85f, 1.1f));
        }

        // Evenly spread directions (Fibonacci sphere), so the bursts look round with few particles.
        static Vector3 OnSphere(int index, int count)
        {
            float y = 1f - 2f * (index + .5f) / count;
            float radius = Mathf.Sqrt(1f - y * y);
            float angle = index * 2.39996f;
            return new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
        }

        static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, Color colour, float size, float lifetime)
        {
            system.Emit(new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startColor = colour,
                startSize = size,
                startLifetime = lifetime
            }, 1);
        }

        IEnumerator DropConfetti()
        {
            var emission = m_Confetti.emission;
            emission.rateOverTime = 55f;
            m_Confetti.Play();
            float end = Time.time + k_ConfettiSeconds;
            while (Time.time < end)
            {
                var head = Camera.main;
                if (head != null)
                    m_Confetti.transform.position = head.transform.position + Vector3.up * 5f;
                yield return null;
            }
            m_Confetti.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        ParticleSystem MakeSystem(string systemName, int maxParticles, Material material)
        {
            var go = new GameObject(systemName);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        ParticleSystem MakeStars(string systemName, int maxParticles, float drag, float gravity)
        {
            var system = MakeSystem(systemName, maxParticles, m_StarMaterial);
            var main = system.main;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;

            var limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 1000f;
            limit.dampen = 0f;
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .55f), new GradientAlphaKey(0f, 1f) });
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = fade;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, .35f));

            // The player can look away while a burst is in the air.
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            system.Play();
            return system;
        }

        ParticleSystem MakeConfetti()
        {
            var system = MakeSystem("Confetti", 450, m_ConfettiMaterial);
            var main = system.main;
            main.startLifetime = 7f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(.035f, .065f);
            main.startRotation3D = true;
            var anyAngle = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationX = anyAngle;
            main.startRotationY = anyAngle;
            main.startRotationZ = anyAngle;
            var colours = new Gradient { mode = GradientMode.Fixed };
            var keys = new GradientColorKey[k_Colours.Length];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = new GradientColorKey(k_Colours[i], (i + 1f) / keys.Length);
            colours.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colours) { mode = ParticleSystemGradientMode.RandomColor };

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(12f, .5f, 12f);
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-.35f, .35f);
            velocity.y = new ParticleSystem.MinMaxCurve(-1.1f, -.8f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.35f, .35f);
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            var turn = new ParticleSystem.MinMaxCurve(-4f, 4f);
            spin.x = turn;
            spin.y = turn;
            spin.z = turn;
            system.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.World;
            return system;
        }

        static Material MakeMaterial(BlendMode destination, Texture texture)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)destination);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            if (texture != null)
                material.SetTexture("_BaseMap", texture);
            return material;
        }

        static Texture2D MakeGlow()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Firework glow",
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x - size * .5f + .5f, y - size * .5f + .5f).magnitude / (size * .5f);
                float glow = Mathf.Clamp01(1f - distance);
                // A hard bright core with a soft halo.
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(glow * glow * 1.6f));
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static AudioClip MakeBoom()
        {
            const int rate = 22050;
            const int samples = rate * 2;
            var data = new float[samples];
            var random = new System.Random(97);
            float low = 0f;
            for (int i = 0; i < samples; i++)
            {
                float time = (float)i / rate;
                float noise = (float)random.NextDouble() * 2f - 1f;
                low = Mathf.Lerp(low, noise, .06f);
                float boom = low * 3.2f * Mathf.Exp(-time * 4.5f) * Mathf.Clamp01(time * 400f);
                // Crackles while the stars fall.
                float crackle = random.NextDouble() < .004 ? noise * .35f * Mathf.Clamp01(time * 3f) * Mathf.Exp(-time * 1.8f) : 0f;
                float end = Mathf.Clamp01((samples - i) / 2000f);
                data[i] = Mathf.Clamp(boom + crackle, -1f, 1f) * end;
            }
            var clip = AudioClip.Create("Firework", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void OnDestroy()
        {
            Destroy(m_StarMaterial);
            Destroy(m_ConfettiMaterial);
            Destroy(m_Glow);
            Destroy(m_Boom);
        }
    }
}
