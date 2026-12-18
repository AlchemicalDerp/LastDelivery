using System.Collections.Generic;
using LastDelivery.Vehicles;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static LastDelivery.EditorTools.EditorAssetUtil;
using static LastDelivery.EditorTools.GreyboxKit;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Builds the greybox 1946 Marlowe Six: a fastback-era four-door made of boxes, with dentable
    /// body panels, breakable windows, lamps, plates, a driver's head for when someone's at the wheel,
    /// and every vehicle component wired up. The real model replaces the boxes when assets arrive;
    /// the colliders, wheel mounts and part hit boxes stay.
    /// </summary>
    public static class VehicleKit
    {
        public const string MeshFolder = "Assets/Art/Greybox/Meshes";
        public const string DentBoxPath = MeshFolder + "/DentBox.asset";

        public struct Materials
        {
            public Material paint, chrome, glass, tyre, interior, headlamp, tailLamp, plate, hat, skin;
            public Material hole, steam, smoke, shards, tyreSmoke, spray;

            public static Materials Create()
            {
                var dot = SoftDotTexture();
                return new Materials
                {
                    paint = Lit("CarBlackPaint", new Color(0.015f, 0.015f, 0.018f), 0.88f, 0.5f),
                    chrome = Lit("Chrome", new Color(0.7f, 0.7f, 0.72f), 0.85f, 1f),
                    glass = Glass("CarGlass", new Color(0.35f, 0.42f, 0.45f, 0.28f)),
                    tyre = Lit("Tyre", new Color(0.02f, 0.02f, 0.02f), 0.3f),
                    interior = Lit("CarInterior", new Color(0.12f, 0.08f, 0.06f), 0.25f),
                    headlamp = Emissive("Headlight", Color.white, new Color(1f, 0.9f, 0.72f), 10f),
                    tailLamp = Emissive("TailLamp", new Color(0.35f, 0.02f, 0.02f), new Color(1f, 0.08f, 0.04f), 1f),
                    plate = Lit("PlateEnamel", new Color(0.78f, 0.7f, 0.42f), 0.4f),
                    hat = Lit("Felt", new Color(0.09f, 0.08f, 0.07f), 0.15f),
                    skin = Lit("Skin", new Color(0.62f, 0.45f, 0.36f), 0.35f),
                    hole = TransparentParticle("BulletHole", dot, new Color(0f, 0f, 0f, 0.95f)),
                    steam = TransparentParticle("Steam", dot, new Color(0.85f, 0.88f, 0.9f, 0.35f)),
                    smoke = TransparentParticle("EngineSmoke", dot, new Color(0.08f, 0.08f, 0.08f, 0.6f)),
                    shards = TransparentParticle("GlassShard", dot, new Color(0.8f, 0.9f, 0.95f, 0.8f)),
                    tyreSmoke = TransparentParticle("TyreSmoke", dot, new Color(0.7f, 0.7f, 0.68f, 0.3f)),
                    spray = TransparentParticle("RoadSpray", dot, new Color(0.75f, 0.8f, 0.85f, 0.22f)),
                };
            }
        }

        /// <summary>A unit cube with each face cut into a grid, so it can dent smoothly.</summary>
        public static Mesh DentBox()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(DentBoxPath);
            if (existing != null)
                return existing;
            const int n = 8;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            Vector3[] faceNormals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var normal in faceNormals)
            {
                Vector3 u = Mathf.Abs(normal.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, normal);
                Vector3 v = Vector3.Cross(normal, u);
                int start = vertices.Count;
                for (int y = 0; y <= n; y++)
                for (int x = 0; x <= n; x++)
                {
                    float fu = x / (float)n - 0.5f, fv = y / (float)n - 0.5f;
                    vertices.Add(normal * 0.5f + u * fu + v * fv);
                    normals.Add(normal);
                    uvs.Add(new Vector2(x / (float)n, y / (float)n));
                }
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int a = start + y * (n + 1) + x;
                    int b = a + 1, c = a + n + 1, d = c + 1;
                    // Unity's front face is the side cross(b - a, c - a) points to; u × v is the normal.
                    triangles.AddRange(new[] { a, b, c, b, d, c });
                }
            }
            var mesh = new Mesh { name = "DentBox" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            EnsureFolder(MeshFolder);
            AssetDatabase.CreateAsset(mesh, DentBoxPath);
            return mesh;
        }

        /// <summary>
        /// Builds a sedan with its origin on the ground between the axles, facing +Z.
        /// </summary>
        public static VehicleController BuildSedan(string name, Transform parent, Vector3 position, float yaw,
            VehicleDefinition definition, Materials m, Color paint, string plate, bool headlightShadows)
        {
            int layer = ProjectSetup.VehiclesLayer;
            var root = new GameObject(name) { layer = layer };
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var t = root.transform;
            var spec = definition != null ? definition.ToSpec() : VehicleSpec.Default;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = spec.body.mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var dent = DentBox();
            var panels = new List<MeshFilter>();
            var painted = new List<Renderer>();
            MeshFilter Panel(string label, Vector3 center, Vector3 size, Material material, bool paintIt = true)
            {
                var go = new GameObject(label) { layer = layer };
                go.transform.SetParent(t, false);
                go.transform.localPosition = center;
                go.transform.localScale = size;
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = dent;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                panels.Add(filter);
                if (paintIt)
                    painted.Add(renderer);
                return filter;
            }
            GameObject Trim(string label, Vector3 center, Vector3 size, Material material, Transform under = null)
            {
                var go = Box(label, under != null ? under : t, center, size, material, layer, collider: false, isStatic: false);
                return go;
            }

            // ---- Body panels (dent) -------------------------------------------------------
            Panel("Body", new Vector3(0f, 0.68f, -0.03f), new Vector3(1.78f, 0.6f, 4.9f), m.paint);
            foreach (float side in new[] { -1f, 1f })
            {
                string s = side < 0 ? "Left" : "Right";
                Panel($"Front Fender ({s})", new Vector3(side * 0.86f, 0.72f, 1.6f), new Vector3(0.26f, 0.56f, 1.5f), m.paint);
                Panel($"Rear Fender ({s})", new Vector3(side * 0.86f, 0.72f, -1.55f), new Vector3(0.26f, 0.56f, 1.4f), m.paint);
            }
            Panel("Hood", new Vector3(0f, 1.02f, 1.62f), new Vector3(1.3f, 0.12f, 1.6f), m.paint);
            Panel("Trunk Lid", new Vector3(0f, 1.0f, -1.95f), new Vector3(1.6f, 0.08f, 1.0f), m.paint);
            Panel("Roof", new Vector3(0f, 1.53f, -0.35f), new Vector3(1.58f, 0.07f, 1.9f), m.paint);
            Panel("Grille", new Vector3(0f, 0.72f, 2.47f), new Vector3(0.9f, 0.5f, 0.06f), m.chrome, paintIt: false);

            // Pillars hold the roof up; the windows sit between them.
            var pillarZ = new[] { (0.66f, "A"), (-0.27f, "B"), (-1.27f, "C") };
            foreach (float side in new[] { -1f, 1f })
                foreach (var (z, letter) in pillarZ)
                {
                    var pillar = Trim($"{letter} Pillar ({(side < 0 ? "Left" : "Right")})", new Vector3(side * 0.76f, 1.25f, z),
                        new Vector3(0.07f, 0.52f, letter == "C" ? 0.22f : 0.08f), m.paint);
                    painted.Add(pillar.GetComponent<Renderer>());
                }

            // ---- Trim, lamps, interior ----------------------------------------------------
            Trim("Front Bumper", new Vector3(0f, 0.46f, 2.56f), new Vector3(1.96f, 0.14f, 0.12f), m.chrome);
            Trim("Rear Bumper", new Vector3(0f, 0.46f, -2.54f), new Vector3(1.96f, 0.14f, 0.12f), m.chrome);
            foreach (float side in new[] { -1f, 1f })
                Trim($"Running Board ({(side < 0 ? "Left" : "Right")})", new Vector3(side * 0.95f, 0.4f, 0.03f), new Vector3(0.18f, 0.05f, 1.75f), m.tyre);
            Trim("Front Seat", new Vector3(0f, 0.72f, -0.05f), new Vector3(1.4f, 0.2f, 0.6f), m.interior);
            Trim("Front Seat Back", new Vector3(0f, 1.0f, -0.33f), new Vector3(1.4f, 0.55f, 0.14f), m.interior);
            Trim("Rear Seat Back", new Vector3(0f, 1.0f, -1.2f), new Vector3(1.4f, 0.55f, 0.14f), m.interior);
            Trim("Dashboard", new Vector3(0f, 1.02f, 0.6f), new Vector3(1.5f, 0.18f, 0.2f), m.interior);
            var wheel = Primitive(PrimitiveType.Cylinder, "Steering Wheel", t, new Vector3(-0.38f, 1.12f, 0.42f),
                new Vector3(0.38f, 0.012f, 0.38f), m.tyre, layer, collider: false, isStatic: false);
            wheel.transform.localRotation = Quaternion.Euler(-62f, 0f, 0f);

            var lamps = new List<Light>();
            var tailLamps = new List<Renderer>();
            foreach (float side in new[] { -1f, 1f })
            {
                Primitive(PrimitiveType.Sphere, "Headlamp", t, new Vector3(side * 0.86f, 1.05f, 2.28f),
                    new Vector3(0.26f, 0.26f, 0.14f), m.headlamp, layer, collider: false, isStatic: false);
                var beam = new GameObject("Headlight Beam").AddComponent<Light>();
                beam.transform.SetParent(t, false);
                beam.transform.localPosition = new Vector3(side * 0.86f, 1.05f, 2.4f);
                beam.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
                beam.type = LightType.Spot;
                beam.spotAngle = 50f;
                beam.innerSpotAngle = 24f;
                beam.range = 60f;
                // Bright enough to light the road 10-20 m ahead on dark asphalt; 30 lit nothing you could see.
                beam.intensity = 220f;
                beam.color = new Color(1f, 0.88f, 0.7f);
                beam.shadows = headlightShadows && side < 0 ? LightShadows.Soft : LightShadows.None;
                lamps.Add(beam);
                var tail = Trim("Tail Lamp", new Vector3(side * 0.86f, 0.95f, -2.27f), new Vector3(0.1f, 0.16f, 0.06f), m.tailLamp);
                tailLamps.Add(tail.GetComponent<Renderer>());
            }

            // Plates. TODO(history): plate size, colours and lettering for 1948 New York.
            var plates = new List<TextMesh>();
            foreach (var (z, facing) in new[] { (2.63f, 0f), (-2.61f, 180f) })
            {
                var backing = Trim(z > 0 ? "Front Plate" : "Rear Plate", new Vector3(0f, z > 0 ? 0.62f : 0.66f, z),
                    new Vector3(0.32f, 0.15f, 0.012f), m.plate);
                var text = new GameObject("Plate Text") { layer = layer };
                text.transform.SetParent(t, false);
                text.transform.localPosition = backing.transform.localPosition + new Vector3(0f, 0f, Mathf.Sign(z) * 0.008f);
                // TextMesh reads toward -Z of its transform; turn it to face out of the car.
                text.transform.localRotation = Quaternion.Euler(0f, facing + 180f, 0f);
                var mesh = text.AddComponent<TextMesh>();
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                mesh.font = font;
                mesh.text = plate;
                mesh.anchor = TextAnchor.MiddleCenter;
                mesh.alignment = TextAlignment.Center;
                mesh.fontSize = 48;
                mesh.characterSize = 0.012f;
                mesh.color = new Color(0.08f, 0.08f, 0.1f);
                var textRenderer = text.GetComponent<MeshRenderer>();
                textRenderer.sharedMaterial = font.material;
                textRenderer.shadowCastingMode = ShadowCastingMode.Off;
                plates.Add(mesh);
            }

            // ---- Glass --------------------------------------------------------------------
            var shards = Particles(t, "Glass Shards", m.shards, world: true, max: 300, lifetime: 1.2f, speed: 0f, size: 0.03f, gravity: 1f);
            var windows = new List<VehicleGlass>();
            VehicleGlass Window(string label, Vector3 center, Vector3 size, float tilt)
            {
                var pane = Box(label, t, center, size, m.glass, ProjectSetup.GlassLayer, collider: true, isStatic: false);
                pane.transform.localRotation = Quaternion.Euler(tilt, 0f, 0f);
                pane.GetComponent<Collider>().isTrigger = true;
                pane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var glass = pane.AddComponent<VehicleGlass>();
                glass.Configure(pane.GetComponent<Renderer>(), shards);
                windows.Add(glass);
                return glass;
            }
            Window("Windshield", new Vector3(0f, 1.25f, 0.7f), new Vector3(1.45f, 0.5f, 0.02f), -18f);
            Window("Rear Window", new Vector3(0f, 1.25f, -1.36f), new Vector3(1.35f, 0.44f, 0.02f), 24f);
            foreach (float side in new[] { -1f, 1f })
            {
                string s = side < 0 ? "Left" : "Right";
                Window($"Front Door Window ({s})", new Vector3(side * 0.785f, 1.24f, 0.2f), new Vector3(0.02f, 0.46f, 0.85f), 0f);
                Window($"Rear Door Window ({s})", new Vector3(side * 0.785f, 1.24f, -0.77f), new Vector3(0.02f, 0.46f, 0.92f), 0f);
            }

            // ---- Physics hull and hit boxes -----------------------------------------------
            Hull(t, "Hull (body)", new Vector3(0f, 0.68f, -0.03f), new Vector3(1.98f, 0.6f, 4.9f), VehiclePartKind.Body);
            Hull(t, "Hull (hood: engine)", new Vector3(0f, 0.9f, 1.63f), new Vector3(1.3f, 0.38f, 1.58f), VehiclePartKind.Engine);
            Hull(t, "Hull (grille: radiator)", new Vector3(0f, 0.72f, 2.48f), new Vector3(0.9f, 0.5f, 0.1f), VehiclePartKind.Radiator);
            Hull(t, "Hull (roof)", new Vector3(0f, 1.53f, -0.35f), new Vector3(1.58f, 0.08f, 1.9f), VehiclePartKind.Body);
            foreach (float side in new[] { -1f, 1f })
                foreach (var (z, letter) in pillarZ)
                    Hull(t, $"Hull ({letter} pillar)", new Vector3(side * 0.76f, 1.25f, z), new Vector3(0.07f, 0.52f, letter == "C" ? 0.22f : 0.08f), VehiclePartKind.Body);

            // ---- Wheels -------------------------------------------------------------------
            float halfBase = spec.body.wheelbase * 0.5f;
            float halfTrack = spec.body.track * 0.5f;
            float radius = spec.suspension.wheelRadius;
            // Mounts sit where the settled car's wheel centre is (rest - sag) below, the tyre on the ground.
            float sag = spec.body.mass * 9.81f * 0.25f / spec.suspension.springRate;
            float mountHeight = radius + spec.suspension.restLength - sag;
            var wheelSet = new VehicleController.Wheel[4];
            string[] labels = { "FL", "FR", "RL", "RR" };
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2, left = i % 2 == 0;
                float x = left ? -halfTrack : halfTrack;
                float z = front ? halfBase : -halfBase;
                var mount = new GameObject($"Mount {labels[i]}") { layer = layer }.transform;
                mount.SetParent(t, false);
                mount.localPosition = new Vector3(x, mountHeight, z);

                var visual = new GameObject($"Wheel {labels[i]}") { layer = layer }.transform;
                visual.SetParent(t, false);
                visual.localPosition = new Vector3(left ? -0.8f : 0.8f, radius, z);
                var tyre = Primitive(PrimitiveType.Cylinder, "Tyre", visual, Vector3.zero, new Vector3(radius * 2f, 0.11f, radius * 2f), m.tyre, layer, collider: false, isStatic: false);
                tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                var hub = Primitive(PrimitiveType.Cylinder, "Hubcap", visual, new Vector3(left ? -0.01f : 0.01f, 0f, 0f), new Vector3(0.36f, 0.112f, 0.36f), m.chrome, layer, collider: false, isStatic: false);
                hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                // A white bar across the hub so the spin is visible.
                Box("Spin Marker", visual, new Vector3(left ? -0.012f : 0.012f, 0f, 0f), new Vector3(0.226f, 0.06f, radius * 1.7f), m.plate, layer, collider: false, isStatic: false);

                // Bullets find the tyre; nothing else does.
                var hit = new GameObject($"Tyre Hit Box {labels[i]}") { layer = ProjectSetup.VehiclePartsLayer };
                hit.transform.SetParent(t, false);
                hit.transform.localPosition = new Vector3(left ? -0.8f : 0.8f, radius, z);
                var sphere = hit.AddComponent<SphereCollider>();
                sphere.radius = radius;
                hit.AddComponent<VehiclePart>().Set(VehiclePartKind.Tire, i);

                wheelSet[i] = new VehicleController.Wheel { mount = mount, visual = visual, front = front, left = left };
            }

            // ---- People and doors ---------------------------------------------------------
            var seat = new GameObject("Driver Seat").transform;
            seat.SetParent(t, false);
            seat.localPosition = new Vector3(-0.38f, 0.55f, -0.05f);
            var proxy = new GameObject("Driver (head and hat)") { layer = layer };
            proxy.transform.SetParent(t, false);
            Primitive(PrimitiveType.Sphere, "Head", proxy.transform, new Vector3(-0.38f, 1.3f, -0.12f), Vector3.one * 0.24f, m.skin, layer, collider: false, isStatic: false);
            Primitive(PrimitiveType.Cylinder, "Hat Brim", proxy.transform, new Vector3(-0.38f, 1.43f, -0.12f), new Vector3(0.42f, 0.012f, 0.42f), m.hat, layer, collider: false, isStatic: false);
            Primitive(PrimitiveType.Cylinder, "Hat Crown", proxy.transform, new Vector3(-0.38f, 1.49f, -0.12f), new Vector3(0.26f, 0.06f, 0.26f), m.hat, layer, collider: false, isStatic: false);
            var driverDoor = new GameObject("Driver Door (outside)").transform;
            driverDoor.SetParent(t, false);
            driverDoor.localPosition = new Vector3(-1.5f, 0.05f, 0.05f);
            var passengerDoor = new GameObject("Passenger Door (outside)").transform;
            passengerDoor.SetParent(t, false);
            passengerDoor.localPosition = new Vector3(1.5f, 0.05f, 0.05f);

            // ---- Effects ------------------------------------------------------------------
            var steam = Particles(t, "Radiator Steam", m.steam, world: true, max: 200, lifetime: 1.4f, speed: 1.4f, size: 0.6f, gravity: -0.05f);
            steam.transform.localPosition = new Vector3(0f, 1.05f, 2.3f);
            steam.transform.localRotation = Quaternion.Euler(-80f, 0f, 0f);
            var smoke = Particles(t, "Engine Smoke", m.smoke, world: true, max: 200, lifetime: 2f, speed: 1.0f, size: 0.7f, gravity: -0.03f);
            smoke.transform.localPosition = new Vector3(0f, 1.1f, 1.6f);
            smoke.transform.localRotation = Quaternion.Euler(-80f, 0f, 0f);
            var tyreSmoke = Particles(t, "Tyre Smoke", m.tyreSmoke, world: true, max: 400, lifetime: 1.6f, speed: 0f, size: 0.9f, gravity: -0.02f);
            var spray = Particles(t, "Road Spray", m.spray, world: true, max: 400, lifetime: 0.6f, speed: 0f, size: 0.5f, gravity: 1f);
            foreach (var ps in new[] { tyreSmoke, spray })
            {
                var emission = ps.emission;
                emission.rateOverTime = 0f;
            }

            // ---- Components ---------------------------------------------------------------
            var tune = root.AddComponent<VehicleTune>();
            tune.Configure(painted.ToArray(), plates.ToArray());
            var so = new SerializedObject(tune);
            so.FindProperty("paint").colorValue = paint;
            so.FindProperty("plate").stringValue = plate;
            so.ApplyModifiedPropertiesWithoutUndo();

            // The controller goes on first: VehicleDamage requires one, and adding damage first would
            // have Unity add a blank controller that GetComponent then finds instead of this one.
            var controller = root.AddComponent<VehicleController>();
            var damage = root.AddComponent<VehicleDamage>();
            damage.Configure(panels.ToArray(), windows.ToArray(), steam, smoke, m.hole);

            controller.Configure(definition, wheelSet, seat, driverDoor, passengerDoor, proxy, lamps.ToArray(), tailLamps.ToArray());
            root.AddComponent<VehicleAudio>();
            root.AddComponent<VehicleEffects>().Configure(tyreSmoke, spray);
            return controller;
        }

        static void Hull(Transform parent, string name, Vector3 center, Vector3 size, VehiclePartKind kind)
        {
            var go = new GameObject(name) { layer = ProjectSetup.VehiclesLayer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            go.AddComponent<VehiclePart>().Set(kind);
        }

        static ParticleSystem Particles(Transform parent, string name, Material material, bool world, int max,
            float lifetime, float speed, float size, float gravity)
        {
            var ps = FoundationSceneBuilder.CreateParticles(parent, name, material);
            ps.gameObject.layer = ProjectSetup.VehiclesLayer;
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = max;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.gravityModifier = gravity;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.15f;
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            var growth = ps.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.6f));
            return ps;
        }
    }
}
