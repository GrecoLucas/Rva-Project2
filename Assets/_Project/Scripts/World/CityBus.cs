using UnityEngine;
using UnityEngine.Rendering;

namespace ArcaneRestoration.World
{
    public class CityBus : MonoBehaviour
    {
        readonly Vector3[] m_Route = {
            new Vector3(23f, .16f, -16f), new Vector3(23f, .16f, 9f),
            new Vector3(23f, .16f, 19f), new Vector3(26f, .16f, 19f),
            new Vector3(26f, .16f, -16f), new Vector3(23f, .16f, -16f)
        };
        Transform m_Model;
        Material[] m_Materials;
        int m_Stop = 1;
        float m_Wait;
        bool m_Active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Install()
        {
            if (FindAnyObjectByType<CleanableZone>() != null && FindAnyObjectByType<CityBus>() == null)
                new GameObject("City Bus").AddComponent<CityBus>();
        }

        void Start()
        {
            m_Materials = new[] {
                MakeMaterial(new Color(.65f, .35f, .22f)),
                MakeMaterial(new Color(.12f, .19f, .23f)),
                MakeMaterial(new Color(.12f, .12f, .13f)),
                MakeMaterial(new Color(.76f, .75f, .66f))
            };
            var model = new GameObject("Bus Model");
            model.transform.SetParent(transform, false);
            m_Model = model.transform;
            Part("Body", new Vector3(0f, .95f, 0f), new Vector3(1.8f, 1.55f, 4.4f), m_Materials[0]);
            Part("Roof", new Vector3(0f, 1.91f, 0f), new Vector3(1.84f, .18f, 4.45f), m_Materials[3]);
            Part("Windscreen", new Vector3(0f, 1.4f, 2.21f), new Vector3(1.5f, .73f, .025f), m_Materials[1]);
            Part("Route Sign", new Vector3(0f, 1.85f, 2.215f), new Vector3(1.3f, .16f, .03f), m_Materials[1]);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int window = 0; window < 4; window++)
                    Part("Window", new Vector3(side * .91f, 1.4f, -.9f + window * .78f),
                        new Vector3(.025f, .65f, .61f), m_Materials[1]);
                foreach (float z in new[] { -1.35f, 1.35f })
                {
                    var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    wheel.name = "Wheel";
                    Destroy(wheel.GetComponent<Collider>());
                    wheel.transform.SetParent(m_Model, false);
                    wheel.transform.localPosition = new Vector3(side * .87f, .4f, z);
                    wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    wheel.transform.localScale = new Vector3(.66f, .11f, .66f);
                    wheel.GetComponent<Renderer>().sharedMaterial = m_Materials[2];
                }
                Part("Headlight", new Vector3(side * .62f, .77f, 2.22f), new Vector3(.24f, .15f, .025f), m_Materials[3]);
            }
            transform.position = m_Route[0];
            transform.forward = Vector3.forward;
            m_Model.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!m_Active)
            {
                if (CityCleanlinessManager.progress < .75f || GameFlow.state == GameState.Menu)
                    return;
                m_Active = true;
                m_Model.gameObject.SetActive(true);
                UI.MessageFeed.Show("The city bus is running again.", UI.MessageFeed.Kind.Progress, 1, 4f);
            }
            if (m_Wait > 0f)
            {
                m_Wait -= Time.deltaTime;
                return;
            }
            Vector3 direction = m_Route[m_Stop] - transform.position;
            if (direction.sqrMagnitude < .04f)
            {
                m_Wait = m_Stop == 1 ? 7f : 1f;
                m_Stop = (m_Stop + 1) % m_Route.Length;
                return;
            }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 60f * Time.deltaTime);
            transform.position = Vector3.MoveTowards(transform.position, m_Route[m_Stop], 2.5f * Time.deltaTime);
        }

        void Part(string name, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(m_Model, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        static Material MakeMaterial(Color color)
        {
            return new Material(Shader.Find("Arcane Restoration/City Lit")) { color = color };
        }

        void OnDestroy()
        {
            if (m_Materials != null)
                foreach (var material in m_Materials)
                    Destroy(material);
        }
    }
}
