using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ArcaneRestoration.World
{
    sealed class HolidayLightArt : IDisposable
    {
        const float k_Turn = 2f * Mathf.PI;

        static readonly Color[] k_BulbColours =
        {
            new Color(1.7f, 1.12f, .38f),
            new Color(1.5f, .35f, .25f),
            new Color(1.45f, 1.3f, .89f)
        };
        static readonly Vector2[] k_HaloCorners =
        {
            new Vector2(-1f, -1f), new Vector2(1f, -1f),
            new Vector2(1f, 1f), new Vector2(-1f, 1f)
        };

        readonly List<Material> m_Materials = new List<Material>();
        readonly List<Mesh> m_Meshes = new List<Mesh>();
        readonly Material m_Cord;
        readonly Material m_Wood;
        readonly Material m_DarkWood;
        readonly Material m_Plaque;
        readonly Material m_Foliage;
        readonly Material m_Pine;
        readonly Material m_PineTips;
        readonly Material m_Ribbon;
        readonly Material m_Brass;
        readonly Material m_Glow;
        readonly Material[] m_Bulbs;
        readonly Mesh m_RoundMesh;
        readonly Mesh m_ShrubMesh;
        readonly Mesh m_StarMesh;

        public HolidayLightArt()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            m_Cord = Material(lit, new Color(.07f, .14f, .10f));
            m_Wood = Material(lit, new Color(.41f, .23f, .12f));
            m_DarkWood = Material(lit, new Color(.19f, .10f, .06f));
            m_Plaque = Material(lit, new Color(.08f, .24f, .20f));
            m_Foliage = Material(Shader.Find("Arcane Restoration/City Lit"), new Color(.19f, .37f, .17f));
            m_Pine = Material(lit, new Color(.065f, .21f, .11f));
            m_PineTips = Material(lit, new Color(.12f, .33f, .16f));
            m_Ribbon = Material(lit, new Color(.72f, .07f, .08f));
            m_Brass = Material(lit, new Color(.97f, .69f, .24f));
            m_Glow = new Material(Resources.Load<Shader>("DecorationGlow"));
            m_Materials.Add(m_Glow);
            m_Bulbs = new Material[k_BulbColours.Length];
            for (int i = 0; i < m_Bulbs.Length; i++)
                m_Bulbs[i] = Material(unlit, k_BulbColours[i]);

            m_RoundMesh = MakeSurface("Low-poly bulb", 8, 4, (angle, t) =>
            {
                float latitude = Mathf.Lerp(-Mathf.PI / 2f, Mathf.PI / 2f, t);
                float radius = .5f * Mathf.Cos(latitude);
                return new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(latitude) * .5f, Mathf.Sin(angle) * radius);
            });

            m_ShrubMesh = MakeSurface("Park shrub foliage", 15, 7, ShrubSurface);
            m_StarMesh = MakeStar();
        }

        public void BuildBox(Transform box)
        {
            Block(box, "Crate", new Vector3(0f, .43f, 0f), new Vector3(.84f, .84f, .62f), m_Wood);
            Block(box, "Base trim", new Vector3(0f, .075f, 0f), new Vector3(.89f, .12f, .66f), m_DarkWood);
            Block(box, "Tray floor", new Vector3(0f, .83f, 0f), new Vector3(.74f, .06f, .54f), m_DarkWood);
            Block(box, "Left side", new Vector3(-.39f, .95f, 0f), new Vector3(.075f, .24f, .62f), m_Wood, solid: true);
            Block(box, "Right side", new Vector3(.39f, .95f, 0f), new Vector3(.075f, .24f, .62f), m_Wood, solid: true);
            Block(box, "Front lip", new Vector3(0f, .89f, -.287f), new Vector3(.74f, .10f, .055f), m_Wood, solid: true);
            Block(box, "Open lid", new Vector3(0f, 1.055f, .294f), new Vector3(.84f, .42f, .065f), m_Wood, solid: true);
            Block(box, "Sign", new Vector3(0f, .61f, -.319f), new Vector3(.72f, .25f, .025f), m_Plaque);

            Transform label = Child(box, "String lights label", new Vector3(0f, .61f, -.334f));
            var text = label.gameObject.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(.70f, .23f);
            text.text = "STRING LIGHTS\n<size=57%>TAKE A STRAND</size>";
            text.fontSize = .56f;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = new Color(1f, .91f, .69f);
        }

        public void CoilLights(Transform parent)
        {
            Vector3[] cord = Spiral(64, 2.8f, (angle, t) =>
                new Vector3(Mathf.Cos(angle) * Mathf.Lerp(.15f, .102f, t), Mathf.Lerp(-.036f, .046f, t),
                    Mathf.Sin(angle) * Mathf.Lerp(.13f, .09f, t)));

            DrawLine(parent, "Rolled cable", cord, .014f, m_Cord);
            AddBulbs(parent, cord, 4, .037f, Vector3.up * .01f, addGlow: false);
        }

        public void GrowShrub(Transform parent)
        {
            var foliage = Child(parent, "Foliage", Vector3.zero);
            AddMesh(foliage, m_ShrubMesh, m_Foliage, castsShadows: true);
        }

        public void WrapShrub(Transform parent)
        {
            Vector3[] cord = Spiral(90, 2.5f, (angle, t) => ShrubSurface(angle, Mathf.Lerp(.19f, .86f, t))
                + new Vector3(Mathf.Cos(angle), .25f, Mathf.Sin(angle)) * .028f);
            DrawLine(parent, "Cable around the shrub", cord, .016f, m_Cord);
            AddBulbs(parent, cord, 5, .057f, Vector3.up * .014f);
        }

        public void WrapTree(Transform parent)
        {
            Vector3[] canopy = Spiral(144, 3.8f, (angle, t) =>
            {
                // The tree model has a hexagonal crown with its widest ring at 3.414 m.
                float height = Mathf.Lerp(2.69f, 5.86f, t);
                float radius = height < 3.414f
                    ? Mathf.Lerp(.648f, .972f, Mathf.InverseLerp(2.609f, 3.414f, height))
                    : Mathf.Lerp(.972f, .324f, Mathf.InverseLerp(3.414f, 6.136f, height));
                float sector = Mathf.PI / 3f;
                float fromFace = Mathf.Repeat(angle - Mathf.PI / 2f, sector) - sector * .5f;
                float surface = radius * Mathf.Cos(sector * .5f) / Mathf.Cos(fromFace) + .048f;
                return new Vector3(Mathf.Cos(angle) * surface, height, Mathf.Sin(angle) * surface);
            });
            Vector3[] trunk = Spiral(64, 2f, (angle, t) =>
            {
                float height = Mathf.Lerp(.9f, 2.45f, t);
                float side = Mathf.Lerp(.209f, .136f, height / 2.609f);
                float surface = side / Mathf.Max(Mathf.Abs(Mathf.Cos(angle)), Mathf.Abs(Mathf.Sin(angle))) + .036f;
                return new Vector3(Mathf.Cos(angle) * surface, height, Mathf.Sin(angle) * surface);
            });

            var cord = new List<Vector3>(trunk);
            cord.Add(new Vector3(.60f, 2.58f, 0f));
            cord.AddRange(canopy);
            DrawLine(parent, "Cable around the tree", cord.ToArray(), .018f, m_Cord);
            AddBulbs(parent, canopy, 5, .082f, Vector3.up * .013f);
            AddBulbs(parent, trunk, 6, .067f, Vector3.up * .01f);
        }

        public void HangWreath(Transform parent)
        {
            Block(parent, "Wreath bracket", new Vector3(0f, 2.76f, .135f), new Vector3(.07f, .09f, .28f), m_Cord);
            Transform wreath = Child(parent, "Evergreen wreath and red bow", new Vector3(0f, 2.43f, .22f));
            var inner = new List<CombineInstance>();
            var tips = new List<CombineInstance>();
            for (int i = 0; i < 24; i++)
            {
                float angle = i * k_Turn / 24;
                Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
                Quaternion tangent = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg + 65f);
                inner.Add(Ellipsoid(radial * .335f, tangent, new Vector3(.27f, .20f, .17f)));
                tips.Add(Ellipsoid(radial * (.367f + .012f * Mathf.Sin(i * 3f)) + Vector3.forward * .026f,
                    tangent, new Vector3(.23f, .115f, .135f)));
            }
            AddCluster(wreath, "Evergreen foliage", inner, m_Pine);
            AddCluster(wreath, "Evergreen tips", tips, m_PineTips);

            var lights = new Vector3[12];
            for (int i = 0; i < lights.Length; i++)
            {
                float angle = (i + .5f) * k_Turn / lights.Length;
                lights[i] = new Vector3(Mathf.Cos(angle) * .355f, Mathf.Sin(angle) * .355f, .111f);
            }
            AddBulbs(wreath, lights, 1, .067f, Vector3.zero);

            AddBow(wreath, new Vector3(0f, -.32f, .115f), 1f);
        }

        public void DecoratePlazaLight(Transform parent)
        {
            Transform garland = Child(parent, "Evergreen garland with gold star", Vector3.zero);
            Vector3[] boughs = Spiral(90, 2.75f, (angle, t) =>
            {
                float radius = .107f / Mathf.Max(Mathf.Abs(Mathf.Cos(angle)), Mathf.Abs(Mathf.Sin(angle))) + .052f;
                return Radial(angle, radius, Mathf.Lerp(1.23f, 3.09f, t));
            });

            var branches = new List<CombineInstance>();
            var lighterBranches = new List<CombineInstance>();
            for (int i = 0; i < boughs.Length; i += 3)
            {
                Vector3 tangent = boughs[Mathf.Min(i + 1, boughs.Length - 1)] - boughs[Mathf.Max(0, i - 1)];
                Vector3 outward = new Vector3(boughs[i].x, 0f, boughs[i].z).normalized;
                Quaternion rotation = Quaternion.LookRotation(tangent, outward);
                branches.Add(Ellipsoid(boughs[i], rotation, new Vector3(.23f, .13f, .28f)));
                lighterBranches.Add(Ellipsoid(boughs[i] + outward * .052f, rotation, new Vector3(.14f, .09f, .20f)));
            }
            AddCluster(garland, "Evergreen boughs", branches, m_Pine);
            AddCluster(garland, "Evergreen tips", lighterBranches, m_PineTips);

            for (int i = 0; i < boughs.Length; i++)
                boughs[i] += new Vector3(boughs[i].x, 0f, boughs[i].z).normalized * .102f;
            AddStrand(garland, "Garland lights", boughs, 5, .069f);

            Block(garland, "Star bracket", new Vector3(0f, 2.66f, .17f), new Vector3(.06f, .09f, .27f), m_Cord);
            Transform star = AddStar(garland, new Vector3(0f, 2.37f, .30f), Quaternion.identity, .77f);
            var outline = new Vector3[11];
            for (int i = 0; i < outline.Length; i++)
                outline[i] = StarPoint(i) * .83f + Vector3.forward * .065f;
            AddStrand(star, "Lights around the star", outline, 1, .074f);
            AddBow(garland, new Vector3(0f, 2.85f, .34f), .85f);
        }

        public void DecorateBench(Transform parent)
        {
            Transform lights = Child(parent, "Bench light strings", Vector3.zero);
            AddSwag(lights, new Vector3(-.88f, .825f, .281f), new Vector3(.88f, .825f, .281f), 3, .04f, .045f);
            AddSwag(lights, new Vector3(-.88f, .435f, -.253f), new Vector3(.88f, .435f, -.253f), 3, .063f, .048f);
        }

        public void DecorateStall(Transform parent)
        {
            Transform lights = Child(parent, "Awning light strings", Vector3.zero);
            Vector3 frontLeft = new Vector3(-1.51f, 2.335f, -1.083f);
            Vector3 frontRight = new Vector3(1.51f, 2.335f, -1.083f);
            Vector3 backLeft = new Vector3(-1.51f, 2.768f, 1.083f);
            Vector3 backRight = new Vector3(1.51f, 2.768f, 1.083f);
            AddSwag(lights, frontLeft, frontRight, 4, .18f, .065f);
            AddSwag(lights, backLeft, backRight, 4, .14f, .061f);
            AddSwag(lights, frontLeft, backLeft, 3, .095f, .055f);
            AddSwag(lights, frontRight, backRight, 3, .095f, .055f);
        }

        public void DecoratePlinth(Transform parent)
        {
            Transform lights = Child(parent, "Monument lights and gold stars", Vector3.zero);
            Vector3[] foot = Spiral(128, 1f, (angle, t) => Radial(angle, PolygonRadius(angle, 1.80f, 8) + .035f, .165f));
            AddStrand(lights, "Lights around the plinth base", foot, 4, .066f);

            Vector3[] collar = Spiral(100, 2.5f, (angle, t) =>
            {
                float surface = PolygonRadius(angle, Mathf.Lerp(.60f, .45f, t), 8) + .035f;
                return Radial(angle, surface, Mathf.Lerp(.45f, 1.57f, t));
            });
            AddStrand(lights, "Lights around the pedestal", collar, 5, .064f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 outward = Radial(k_Turn * (i + .5f) / 4f, 1f, 0f);
                AddStar(lights, outward * .55f + Vector3.up * 1.27f, Quaternion.LookRotation(outward), .33f);
            }
        }

        public void DecorateFountain(Transform parent)
        {
            Transform lights = Child(parent, "Fountain rim lights", Vector3.zero);
            Vector3[] basin = Spiral(144, 1f, (angle, t) =>
                Radial(angle, PolygonRadius(angle, 2.42f, 24) + .035f, .606f - .041f * Mathf.Abs(Mathf.Sin(angle * 6f))));
            AddStrand(lights, "Lights around the stone basin", basin, 4, .073f);

            Vector3[] upper = Spiral(72, 1f, (angle, t) => Radial(angle, PolygonRadius(angle, .95f, 16) + .033f, 1.61f));
            AddStrand(lights, "Lights around the upper rim", upper, 4, .064f);
        }

        void AddBow(Transform parent, Vector3 position, float scale)
        {
            Transform ribbon = Child(parent, "Red bow and ribbons", position);
            ribbon.localScale = Vector3.one * scale;
            var bow = new List<CombineInstance>
            {
                Ellipsoid(new Vector3(-.115f, .02f, 0f), Quaternion.Euler(0f, 0f, -23f), new Vector3(.25f, .13f, .10f)),
                Ellipsoid(new Vector3(.115f, .02f, 0f), Quaternion.Euler(0f, 0f, 23f), new Vector3(.25f, .13f, .10f)),
                Ellipsoid(new Vector3(0f, 0f, .038f), Quaternion.identity, new Vector3(.115f, .105f, .087f))
            };
            AddCluster(ribbon, "Red bow", bow, m_Ribbon);
            Block(ribbon, "Left ribbon", new Vector3(-.066f, -.126f, -.003f), new Vector3(.072f, .23f, .021f), m_Ribbon)
                .localRotation = Quaternion.Euler(0f, 0f, -22f);
            Block(ribbon, "Right ribbon", new Vector3(.063f, -.122f, .001f), new Vector3(.072f, .21f, .021f), m_Ribbon)
                .localRotation = Quaternion.Euler(0f, 0f, 24f);
        }

        Transform AddStar(Transform parent, Vector3 position, Quaternion rotation, float size)
        {
            Transform star = Child(parent, "Gold star", position);
            star.localRotation = rotation;
            star.localScale = Vector3.one * size;
            AddMesh(star, m_StarMesh, m_Brass);
            return star;
        }

        Mesh MakeStar()
        {
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            for (int face = 0; face < 2; face++)
            for (int i = 0; i < 10; i++)
            {
                int first = vertices.Count;
                vertices.Add(Vector3.forward * (face == 0 ? .12f : -.12f));
                vertices.Add(StarPoint(i + face));
                vertices.Add(StarPoint(i + 1 - face));
                indices.Add(first);
                indices.Add(first + 1);
                indices.Add(first + 2);
            }
            var mesh = new Mesh { name = "Faceted gold star" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            m_Meshes.Add(mesh);
            return mesh;
        }

        static Vector3 StarPoint(int point)
        {
            float angle = Mathf.PI * .5f + point * k_Turn / 10f;
            float radius = point % 2 == 0 ? .5f : .235f;
            return new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
        }

        static Vector3 Radial(float angle, float radius, float height) =>
            new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);

        static float PolygonRadius(float angle, float atCorner, int sides)
        {
            float sector = k_Turn / sides;
            float fromFace = Mathf.Repeat(angle, sector) - sector * .5f;
            return atCorner * Mathf.Cos(sector * .5f) / Mathf.Cos(fromFace);
        }

        void AddSwag(Transform parent, Vector3 from, Vector3 to, int scallops, float sag, float bulbSize)
        {
            var points = new Vector3[scallops * 12 + 1];
            for (int i = 0; i < points.Length; i++)
            {
                float t = (float)i / (points.Length - 1);
                points[i] = Vector3.Lerp(from, to, t) - Vector3.up * (sag * Mathf.Abs(Mathf.Sin(t * scallops * Mathf.PI)));
            }
            AddStrand(parent, "Scalloped light string", points, 4, bulbSize);
        }

        void AddStrand(Transform parent, string name, Vector3[] path, int step, float bulbSize)
        {
            DrawLine(parent, name, path, .014f, m_Cord);
            AddBulbs(parent, path, step, bulbSize, Vector3.zero);
        }

        static Vector3 ShrubSurface(float angle, float height)
        {
            float vertical = (height - .32f) / .68f;
            float radius = Mathf.Sqrt(Mathf.Max(0f, 1f - vertical * vertical))
                * (1f + .075f * Mathf.Cos(angle * 3f + height * 3f) + .035f * Mathf.Sin(angle * 5f - height * 6f));
            return new Vector3(Mathf.Cos(angle) * .73f * radius, height * .92f, Mathf.Sin(angle) * .56f * radius);
        }

        static Vector3[] Spiral(int segments, float turns, Func<float, float, Vector3> sample)
        {
            var points = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                points[i] = sample(t * k_Turn * turns, t);
            }
            return points;
        }

        void AddBulbs(Transform parent, Vector3[] path, int step, float size, Vector3 offset, bool addGlow = true)
        {
            var colours = new List<CombineInstance>[m_Bulbs.Length];
            for (int i = 0; i < colours.Length; i++)
                colours[i] = new List<CombineInstance>();

            for (int i = 0; i < path.Length; i += step)
                colours[(i / step) % colours.Length].Add(Ellipsoid(path[i] + offset, Quaternion.identity,
                    new Vector3(size, size * 1.24f, size)));

            for (int i = 0; i < colours.Length; i++)
                AddCluster(parent, "Glowing bulbs", colours[i], m_Bulbs[i]);

            if (addGlow)
                AddHalos(parent, path, step, size * 2.5f, offset);
        }

        void AddHalos(Transform parent, Vector3[] path, int step, float radius, Vector3 offset)
        {
            var vertices = new List<Vector3>();
            var corners = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            for (int i = 0; i < path.Length; i += step)
            {
                int first = vertices.Count;
                Vector3 center = path[i] + offset;
                Color colour = k_BulbColours[(i / step) % k_BulbColours.Length];
                foreach (Vector2 corner in k_HaloCorners)
                {
                    vertices.Add(center);
                    corners.Add(new Vector3(corner.x, corner.y, radius));
                    colours.Add(colour);
                }

                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                triangles.Add(first);
                triangles.Add(first + 2);
                triangles.Add(first + 3);
            }

            var mesh = new Mesh { name = "Decorative light halos" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, corners);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            // The shader expands each quad from its bulb centre in the player's view.
            Bounds bounds = mesh.bounds;
            bounds.Expand(radius * 2f);
            mesh.bounds = bounds;
            m_Meshes.Add(mesh);
            AddMesh(Child(parent, "Light halos", Vector3.zero), mesh, m_Glow);
        }

        CombineInstance Ellipsoid(Vector3 position, Quaternion rotation, Vector3 scale) => new CombineInstance
        {
            mesh = m_RoundMesh,
            transform = Matrix4x4.TRS(position, rotation, scale)
        };

        void AddCluster(Transform parent, string name, List<CombineInstance> pieces, Material material)
        {
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(pieces.ToArray());
            m_Meshes.Add(mesh);
            AddMesh(Child(parent, name, Vector3.zero), mesh, material);
        }

        Mesh MakeSurface(string name, int sides, int rows, Func<float, float, Vector3> sample)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int row = 0; row <= rows; row++)
            for (int side = 0; side < sides; side++)
                vertices.Add(sample(side * k_Turn / sides, (float)row / rows));

            for (int row = 0; row < rows; row++)
            for (int side = 0; side < sides; side++)
            {
                int a = row * sides + side;
                int b = row * sides + (side + 1) % sides;
                triangles.Add(a);
                triangles.Add(a + sides);
                triangles.Add(b + sides);
                triangles.Add(a);
                triangles.Add(b + sides);
                triangles.Add(b);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            m_Meshes.Add(mesh);
            return mesh;
        }

        static void AddMesh(Transform node, Mesh mesh, Material material, bool castsShadows = false)
        {
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castsShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        static void DrawLine(Transform parent, string name, Vector3[] points, float width, Material material)
        {
            var line = Child(parent, name, Vector3.zero).gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = material;
            line.positionCount = points.Length;
            line.SetPositions(points);
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Transform Block(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid = false)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = position;
            block.transform.localScale = size;
            if (!solid)
            {
                var collider = block.GetComponent<Collider>();
                collider.enabled = false;
                Object.Destroy(collider);
            }
            block.GetComponent<MeshRenderer>().sharedMaterial = material;
            return block.transform;
        }

        internal static Transform Child(Transform parent, string name, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        Material Material(Shader shader, Color colour)
        {
            var material = new Material(shader);
            material.SetColor("_BaseColor", colour);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", .14f);
            m_Materials.Add(material);
            return material;
        }

        public void Dispose()
        {
            foreach (var mesh in m_Meshes)
                Object.Destroy(mesh);
            foreach (var material in m_Materials)
                Object.Destroy(material);
        }
    }
}
