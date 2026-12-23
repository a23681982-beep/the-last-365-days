using UnityEngine;

namespace TLD
{
    /// Traffic, built from primitives so it can exist tonight rather than after an asset
    /// pipeline. Three shapes - a saloon, a van and a taxi - with glass, lights and wheels,
    /// moving in two lanes with a visible driver at the wheel, plus parked cars along both
    /// kerbs.
    ///
    /// The street model already carries tarpaulin-covered car shapes in its mesh, so the
    /// parked cars here are deliberately mixed with those rather than replacing them: a row
    /// of identical parked boxes reads worse than a few cars and the covered shapes the
    /// street was authored with.
    public class Traffic : MonoBehaviour
    {
        public const int MovingCars = 10;
        public const int ParkedCars = 8;

        static float LaneOffset = 3.0f;

        public static void Build()
        {
            GameObject root = new GameObject("Traffic");
            Traffic t = root.AddComponent<Traffic>();
            t.BuildCars(root.transform);
        }

        void BuildCars(Transform root)
        {
            float halfRoad = 5.5f * WorldBootstrap.StreetWidthScale;
            float kerb = 5.46f * WorldBootstrap.StreetWidthScale;

            // two lanes, one each way, and a parking lane inside each kerb
            float lanePlus = halfRoad * 0.45f;      // +z lane, traffic runs towards -x
            float laneMinus = -halfRoad * 0.45f;    // -z lane, traffic runs towards +x
            LaneOffset = lanePlus;

            int built = 0;
            for (int i = 0; i < MovingCars; i++)
            {
                bool plusLane = (i % 2) == 0;
                float z = plusLane ? lanePlus : laneMinus;
                int dir = plusLane ? -1 : 1;
                float x = Mathf.Lerp(-55f, 55f, (i + 0.5f) / MovingCars) + Random.Range(-3f, 3f);
                float speed = Random.Range(4.5f, 7.5f);

                GameObject car = BuildCar(root, "Car" + i, CarKindFor(i), new Vector3(x, 0f, z),
                                          dir > 0 ? 90f : -90f, false);
                TrafficCar mover = car.AddComponent<TrafficCar>();
                mover.speed = speed;
                mover.dir = dir;
                mover.laneZ = z;
                built++;
            }

            for (int i = 0; i < ParkedCars; i++)
            {
                bool plusSide = (i % 2) == 0;
                float z = plusSide ? kerb - 1.15f : -(kerb - 1.15f);
                float x = Random.Range(-40f, 45f);
                BuildCar(root, "Parked" + i, CarKindFor(i + 3), new Vector3(x, 0f, z),
                         plusSide ? 90f : -90f, true);
                built++;
            }

            BuildReflection(root);

            Debug.Log("[TLD] Traffic: " + built + " cars (" + MovingCars + " moving, " + ParkedCars +
                      " parked), lanes at " + lanePlus.ToString("F2") + " and " + laneMinus.ToString("F2"));
        }

        /// A street with no reflection probe cannot have cars that read as cars: car paint is
        /// mostly what it reflects. One realtime probe over the carriageway, refreshed on a
        /// timer rather than every frame, at 128 so it costs little.
        void BuildReflection(Transform root)
        {
            GameObject go = new GameObject("StreetReflection");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 2.2f, 0f);
            ReflectionProbe probe = go.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution = 128;
            probe.hdr = true;
            probe.boxProjection = true;
            probe.size = new Vector3(130f, 14f, 26f);
            probe.center = Vector3.zero;
            probe.importance = 1;
            probe.farClipPlane = 260f;
            probe.nearClipPlane = 0.3f;
            probe.cullingMask = ~0;

            StreetReflection refresher = go.AddComponent<StreetReflection>();
            refresher.probe = probe;
            Debug.Log("[TLD] reflection probe: realtime, 128, box " + probe.size.ToString("F1"));
        }

        static int CarKindFor(int i)
        {
            int k = i % 3;
            return k;      // 0 saloon, 1 van, 2 taxi
        }

        /// A car out of boxes and cylinders. Length runs along local Z, so a car with yaw 0
        /// faces +Z and the driver sits on the left of the cabin.
        static GameObject BuildCar(Transform root, string name, int kind, Vector3 position,
                                   float yaw, bool parked)
        {
            GameObject car = new GameObject(name);
            car.transform.SetParent(root, false);
            car.transform.position = position;
            car.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            float length = kind == 1 ? 5.2f : 4.3f;
            float width = kind == 1 ? 2.1f : 1.85f;
            float bodyH = kind == 1 ? 1.15f : 0.72f;
            float bodyY = kind == 1 ? 0.82f : 0.62f;

            Color paint;
            if (kind == 2) paint = new Color(0.72f, 0.60f, 0.12f, 1f);          // taxi yellow
            else if (kind == 1) paint = new Color(0.52f, 0.53f, 0.55f, 1f);     // van grey
            else
            {
                Color[] colours =
                {
                    new Color(0.16f, 0.18f, 0.22f, 1f),
                    new Color(0.44f, 0.44f, 0.46f, 1f),
                    new Color(0.30f, 0.12f, 0.12f, 1f),
                    new Color(0.18f, 0.24f, 0.30f, 1f)
                };
                paint = colours[Random.Range(0, colours.Length)];
            }

            // Car paint is mostly reflection: high metallic, high smoothness, so the probe
            // puts the buildings and the sky on the bodywork.
            Material body = CarMaterial("CarPaint_" + name, paint, 0.92f);
            Material glass = CarMaterial("CarGlass_" + name, new Color(0.08f, 0.10f, 0.12f, 1f), 0.85f);
            Material tyre = CarMaterial("CarTyre", new Color(0.05f, 0.05f, 0.05f, 1f), 0.1f);
            Material chrome = CarMaterial("CarChrome", new Color(0.55f, 0.56f, 0.58f, 1f), 0.75f);

            Box(car.transform, "body", new Vector3(0f, bodyY, 0f), new Vector3(width, bodyH, length), body);
            // cabin
            float cabinH = kind == 1 ? 0.95f : 0.62f;
            float cabinLen = kind == 1 ? length * 0.55f : length * 0.45f;
            float cabinY = bodyY + bodyH * 0.5f + cabinH * 0.5f;
            Box(car.transform, "cabin", new Vector3(0f, cabinY, kind == 1 ? -length * 0.10f : 0.10f),
                new Vector3(width * 0.92f, cabinH, cabinLen), body);
            // glass band around the cabin
            Box(car.transform, "glassFront", new Vector3(0f, cabinY + 0.02f, (kind == 1 ? -length * 0.10f : 0.10f) + cabinLen * 0.5f + 0.01f),
                new Vector3(width * 0.80f, cabinH * 0.62f, 0.03f), glass);
            Box(car.transform, "glassBack", new Vector3(0f, cabinY + 0.02f, (kind == 1 ? -length * 0.10f : 0.10f) - cabinLen * 0.5f - 0.01f),
                new Vector3(width * 0.80f, cabinH * 0.62f, 0.03f), glass);
            Box(car.transform, "glassSideL", new Vector3(width * 0.46f, cabinY + 0.02f, kind == 1 ? -length * 0.10f : 0.10f),
                new Vector3(0.03f, cabinH * 0.58f, cabinLen * 0.86f), glass);
            Box(car.transform, "glassSideR", new Vector3(-width * 0.46f, cabinY + 0.02f, kind == 1 ? -length * 0.10f : 0.10f),
                new Vector3(0.03f, cabinH * 0.58f, cabinLen * 0.86f), glass);

            // wheels
            float wheelR = 0.33f;
            float wheelY = wheelR;
            float axle = length * 0.32f;
            Cylinder(car.transform, "wheelFL", new Vector3(width * 0.5f, wheelY, axle), wheelR, 0.18f, tyre);
            Cylinder(car.transform, "wheelFR", new Vector3(-width * 0.5f, wheelY, axle), wheelR, 0.18f, tyre);
            Cylinder(car.transform, "wheelRL", new Vector3(width * 0.5f, wheelY, -axle), wheelR, 0.18f, tyre);
            Cylinder(car.transform, "wheelRR", new Vector3(-width * 0.5f, wheelY, -axle), wheelR, 0.18f, tyre);

            // lights
            Material head = CarMaterial("CarHead_" + name, new Color(0.95f, 0.92f, 0.80f, 1f), 0.6f);
            head.EnableKeyword("_EMISSION");
            head.SetColor("_EmissionColor", new Color(0.9f, 0.85f, 0.65f, 1f));
            Material tail = CarMaterial("CarTail_" + name, new Color(0.45f, 0.06f, 0.05f, 1f), 0.6f);
            tail.EnableKeyword("_EMISSION");
            tail.SetColor("_EmissionColor", new Color(0.55f, 0.05f, 0.04f, 1f));
            Box(car.transform, "headL", new Vector3(width * 0.32f, bodyY, length * 0.5f), new Vector3(0.28f, 0.16f, 0.06f), head);
            Box(car.transform, "headR", new Vector3(-width * 0.32f, bodyY, length * 0.5f), new Vector3(0.28f, 0.16f, 0.06f), head);
            Box(car.transform, "tailL", new Vector3(width * 0.32f, bodyY, -length * 0.5f), new Vector3(0.24f, 0.14f, 0.06f), tail);
            Box(car.transform, "tailR", new Vector3(-width * 0.32f, bodyY, -length * 0.5f), new Vector3(0.24f, 0.14f, 0.06f), tail);
            // bumpers
            Box(car.transform, "bumperF", new Vector3(0f, wheelY + 0.06f, length * 0.5f), new Vector3(width * 0.98f, 0.16f, 0.10f), chrome);
            Box(car.transform, "bumperB", new Vector3(0f, wheelY + 0.06f, -length * 0.5f), new Vector3(width * 0.98f, 0.16f, 0.10f), chrome);

            // A driver, visible through the glass. A library body seated, not an empty car.
            if (!parked) AddDriver(car.transform, kind == 1 ? 1.05f : 0.98f, bodyY + bodyH * 0.5f, length);

            // A door on the driver's side, hinged at its front edge, and a seat to sit in.
            // Only parked cars get the enter/exit system: a car that drives off with Adam
            // inside would leave the camera standing on the pavement.
            if (parked)
            {
                GameObject doorPivot = new GameObject("doorPivot");
                doorPivot.transform.SetParent(car.transform, false);
                doorPivot.transform.localPosition = new Vector3(width * 0.5f + 0.02f,
                                                                bodyY + 0.02f,
                                                                cabinLen * 0.5f + (kind == 1 ? -length * 0.10f : 0.10f));
                Box(doorPivot.transform, "door", new Vector3(0f, 0f, -cabinLen * 0.45f),
                    new Vector3(0.06f, cabinH * 0.92f, cabinLen * 0.90f), body);

                GameObject seat = new GameObject("seat");
                seat.transform.SetParent(car.transform, false);
                seat.transform.localPosition = new Vector3(0.42f, bodyY + bodyH * 0.5f - 0.42f, length * 0.10f);
                seat.transform.localRotation = Quaternion.identity;

                CarEnter enter = car.AddComponent<CarEnter>();
                enter.seat = seat.transform;
                enter.doorPivot = doorPivot.transform;
            }

            // A collider so Adam can walk into it rather than through it.
            BoxCollider bc = car.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, bodyY, 0f);
            bc.size = new Vector3(width, bodyH + cabinH, length);

            return car;
        }

        static void AddDriver(Transform car, float scale, float seatY, float length)
        {
            GameObject[] bodies = Resources.LoadAll<GameObject>("People");
            if (bodies == null || bodies.Length == 0) return;
            GameObject prefab = bodies[Random.Range(0, bodies.Length)];
            if (prefab == null) return;

            GameObject driver = Instantiate(prefab) as GameObject;
            driver.name = "Driver";
            driver.transform.SetParent(car, false);
            // left-hand drive: the driver sits on the +x side of the cabin, behind the glass
            driver.transform.localPosition = new Vector3(0.42f, seatY - 0.42f, length * 0.10f);
            driver.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            driver.transform.localScale = new Vector3(scale, scale, scale);

            Animation anim = driver.GetComponentInChildren<Animation>();
            if (anim != null) anim.enabled = false;   // seated: hold the bind pose

            Renderer[] rs = driver.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                rs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static Material CarMaterial(string name, Color colour, float gloss)
        {
            Material m = new Material(Shader.Find("Standard"));
            m.name = name;
            m.color = colour;
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", gloss > 0.5f ? 0.82f : 0.1f);
            m.enableInstancing = true;
            return m;
        }

        static void Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static void Cylinder(Transform parent, string name, Vector3 localPos, float radius, float width, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            // the cylinder's axis is Y, so turn it onto the axle
            go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            go.transform.localScale = new Vector3(radius * 2f, width * 0.5f, radius * 2f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }

    /// Moves one car along its lane and wraps it at the end of the street. Cars in the same
    /// lane keep their spacing because they all run at their own speed only while there is
    /// room ahead; if the car in front is close, this one slows to match it.
    public class TrafficCar : MonoBehaviour
    {
        public float speed = 5f;
        public int dir = 1;
        public float laneZ;

        static readonly System.Collections.Generic.List<TrafficCar> all =
            new System.Collections.Generic.List<TrafficCar>();

        const float MinX = -62f, MaxX = 62f;

        void OnEnable() { all.Add(this); }
        void OnDisable() { all.Remove(this); }

        void Update()
        {
            float dt = Time.deltaTime;
            float step = speed;

            // following distance: look at the cars ahead in the same lane and direction
            float nearest = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                TrafficCar other = all[i];
                if (other == this || other.dir != dir) continue;
                if (Mathf.Abs(other.laneZ - laneZ) > 0.5f) continue;
                float gap = (other.transform.position.x - transform.position.x) * dir;
                if (gap > 0f && gap < nearest) nearest = gap;
            }
            if (nearest < 9f) step = Mathf.Min(step, speed * Mathf.Clamp01((nearest - 3f) / 6f));

            Vector3 p = transform.position;
            p.x += dir * step * dt;
            if (p.x > MaxX) p.x = MinX;
            if (p.x < MinX) p.x = MaxX;
            transform.position = p;
        }
    }
}
