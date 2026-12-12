using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ArcaneRestoration.World
{
    [DisallowMultipleComponent]
    public class HolidayDecorations : MonoBehaviour
    {
        static readonly Vector3 k_BoxPosition = new Vector3(4.5f, .18f, 10.1f);
        static readonly Vector3[] k_ShrubPositions =
        {
            new Vector3(3.65f, .171f, 13.35f),
            new Vector3(14.55f, .171f, 12.35f),
            new Vector3(13.7f, .171f, 17.25f)
        };

        readonly List<DecorationTarget> m_Targets = new List<DecorationTarget>();
        HolidayLightArt m_Art;
        Transform m_Box;
        LightBundle m_Bundle;
        bool m_Restock = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Install()
        {
            foreach (var zone in FindObjectsByType<CleanableZone>())
            {
                if (zone.regionName != "BusStopPlay")
                    continue;

                if (FindAnyObjectByType<HolidayDecorations>() == null)
                    new GameObject("Holiday Decorations").AddComponent<HolidayDecorations>();
                return;
            }
        }

        void Awake()
        {
            m_Art = new HolidayLightArt();
            foreach (var prop in FindObjectsByType<Transform>())
            {
                switch (prop.name)
                {
                    case "StreetTree":
                        AddTree(prop);
                        break;
                    case "StreetLight":
                        AddStreetLight(prop, false);
                        break;
                    case "PlazaLight":
                        AddStreetLight(prop, true);
                        break;
                    case "Bench":
                        AddBoxTarget(prop, new Vector3(0f, .50f, 0f), new Vector3(2.16f, 1.16f, .95f),
                            () => m_Art.DecorateBench(prop));
                        break;
                    case "Market_Stall":
                        AddBoxTarget(prop, new Vector3(0f, 1.64f, 0f), new Vector3(3.55f, 3.2f, 2.56f),
                            () => m_Art.DecorateStall(prop));
                        break;
                    case "Finale_Plinth":
                        AddCapsuleTarget(prop, 2.03f, 4.06f, 1.2f, () => m_Art.DecoratePlinth(prop));
                        break;
                    case "Fountain":
                        if (prop.Find("WaterVolume") != null)
                            AddCapsuleTarget(prop, 2.64f, 5.28f, .9f, () => m_Art.DecorateFountain(prop));
                        break;
                }
            }

            for (int i = 0; i < k_ShrubPositions.Length; i++)
                AddShrub(i);
            m_Box = BuildBox();
        }

        void LateUpdate()
        {
            if (m_Restock && m_Bundle == null && GameFlow.state == GameState.Playing)
            {
                m_Restock = m_Targets.Exists(target => !target.isDecorated);
                if (m_Restock)
                    StockBundle();
            }
        }

        void OnDestroy() => m_Art?.Dispose();

        internal static bool IsShrubFootprint(Vector3 position)
        {
            foreach (var shrub in k_ShrubPositions)
            {
                Vector3 offset = position - shrub;
                offset.y = 0f;
                if (offset.sqrMagnitude < .8f * .8f)
                    return true;
            }
            return false;
        }

        void AddTree(Transform tree)
        {
            Transform root = HolidayLightArt.Child(tree, "Tree lights", Vector3.zero);
            AddCapsuleTarget(root, .88f, 4.7f, 2.55f, () => m_Art.WrapTree(root));
        }

        void AddStreetLight(Transform pole, bool inPlaza)
        {
            Transform root = HolidayLightArt.Child(pole, inPlaza ? "Plaza light decorations" : "Street light wreath", Vector3.zero);
            Vector3 towardPlaza = Vector3.ProjectOnPlane(-pole.position, Vector3.up);
            if (towardPlaza.sqrMagnitude > .01f)
                root.rotation = Quaternion.LookRotation(towardPlaza, Vector3.up);

            AddCapsuleTarget(root, .72f, 3f, 1.7f, () =>
            {
                if (inPlaza)
                    m_Art.DecoratePlazaLight(root);
                else
                    m_Art.HangWreath(root);
            });
        }

        void AddShrub(int index)
        {
            Transform shrub = HolidayLightArt.Child(transform, "Park Shrub " + (index + 1), k_ShrubPositions[index]);
            shrub.localRotation = Quaternion.Euler(0f, index * 64f, 0f);
            shrub.localScale = new Vector3(1f, .92f + index * .08f, 1f);
            m_Art.GrowShrub(shrub);

            var collider = shrub.gameObject.AddComponent<CapsuleCollider>();
            collider.center = Vector3.up * .39f;
            collider.radius = .48f;
            collider.height = 1f;
            AddObstacle(shrub, collider.center, new Vector3(1.1f, .8f, .92f));
            AddCapsuleTarget(shrub, .94f, 1.88f, .58f, () => m_Art.WrapShrub(shrub));
        }

        void AddCapsuleTarget(Transform parent, float radius, float height, float centerHeight, Action placeLights)
        {
            Transform receiver = HolidayLightArt.Child(parent, "Light placement", Vector3.up * centerHeight);
            var volume = receiver.gameObject.AddComponent<CapsuleCollider>();
            volume.radius = radius;
            volume.height = height;
            RegisterTarget(volume, placeLights);
        }

        void AddBoxTarget(Transform parent, Vector3 center, Vector3 size, Action placeLights)
        {
            Transform receiver = HolidayLightArt.Child(parent, "Light placement", center);
            var volume = receiver.gameObject.AddComponent<BoxCollider>();
            volume.size = size;
            RegisterTarget(volume, placeLights);
        }

        void RegisterTarget(Collider volume, Action placeLights)
        {
            volume.gameObject.layer = 2; // Ignore Raycast. The trigger receives bundles without blocking the wand.
            volume.isTrigger = true;
            var target = volume.gameObject.AddComponent<DecorationTarget>();
            target.Init(volume, placeLights);
            m_Targets.Add(target);
        }

        Transform BuildBox()
        {
            Transform box = HolidayLightArt.Child(transform, "String Lights Box", k_BoxPosition);
            m_Art.BuildBox(box);

            var stand = box.gameObject.AddComponent<BoxCollider>();
            stand.center = new Vector3(0f, .43f, 0f);
            stand.size = new Vector3(.84f, .86f, .62f);

            AddObstacle(box, stand.center, stand.size);
            return box;
        }

        void StockBundle()
        {
            Transform bundle = HolidayLightArt.Child(m_Box, "String Lights Bundle", new Vector3(0f, .95f, -.06f));
            Transform visuals = HolidayLightArt.Child(bundle, "Coiled light strand", Vector3.zero);
            m_Art.CoilLights(visuals);

            var collider = bundle.gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(.38f, .13f, .34f);

            var body = bundle.gameObject.AddComponent<Rigidbody>();
            body.mass = .2f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var grab = bundle.gameObject.AddComponent<XRGrabInteractable>();
            grab.useDynamicAttach = true;
            grab.attachEaseInTime = .2f;
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.predictedVisualsTransform = visuals;

            m_Bundle = bundle.gameObject.AddComponent<LightBundle>();
        }

        static void AddObstacle(Transform parent, Vector3 center, Vector3 size)
        {
            var obstacle = parent.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = center;
            obstacle.size = size;
            obstacle.carving = true;
        }
    }
}
