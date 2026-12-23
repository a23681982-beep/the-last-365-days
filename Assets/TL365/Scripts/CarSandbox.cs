using UnityEngine;

namespace TL365
{
    /// Drop on an empty GameObject in an EMPTY scene and press Play: a greybox test of the car system.
    public class CarSandbox : MonoBehaviour
    {
        public int cars = 9, seed = 7;

        void Start()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 30f;
            if (!Camera.main) new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>().gameObject.AddComponent<AudioListener>();
            if (!FindAnyObjectByType<Light>())
            {
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(40, -30, 0);
            }

            var adam = new GameObject("Adam");
            adam.transform.position = new Vector3(0, 1, -6);
            var cc = adam.AddComponent<CharacterController>(); cc.height = 1.8f; cc.radius = 0.3f;
            adam.AddComponent<PlayerInteractor>();
            adam.AddComponent<SandboxWalk>();

            var rng = new System.Random(seed);
            var plan = VehicleState.Plan(cars, rng);
            for (int i = 0; i < cars; i++)
            {
                var pos = i == 0 ? new Vector3(-12, 1, 8) : new Vector3((i - 1) * 4f - 12f, 1, 16);
                Build(VehicleState.Create("car" + i, plan[i], rng), pos);
                if (i == 0) Garage(pos);
            }
            for (int i = 0; i < 4; i++)
            {
                var h = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                h.name = "Hollow"; DestroyImmediate(h.GetComponent<Collider>());
                h.transform.position = new Vector3(20 + i * 6, 1.1f, 30);
                h.AddComponent<CharacterController>(); h.AddComponent<Hollow>();
            }
            Hollow.Touched += OnTouched;
        }

        void OnDestroy() => Hollow.Touched -= OnTouched;
        static void OnTouched(Hollow h, GameObject who) => Hud.Say("It found you.");

        static void Garage(Vector3 c)
        {
            Wall(c + new Vector3(-2, 0.5f, 0), new Vector3(0.2f, 3, 7));
            Wall(c + new Vector3(2, 0.5f, 0), new Vector3(0.2f, 3, 7));
            Wall(c + new Vector3(0, 0.5f, 3.5f), new Vector3(4, 3, 0.2f));
            Wall(c + new Vector3(0, 0.5f, -3.5f), new Vector3(3.8f, 3, 0.2f)).AddComponent<GarageDoor>();
        }

        static GameObject Wall(Vector3 p, Vector3 size)
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.transform.position = p; w.transform.localScale = size; return w;
        }

        static void Build(VehicleState state, Vector3 pos)
        {
            var root = new GameObject(state.id + "_" + state.condition);
            root.transform.position = pos;
            var shell = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shell.transform.SetParent(root.transform, false);
            shell.transform.localPosition = new Vector3(0, 0.35f, 0);
            shell.transform.localScale = new Vector3(1.8f, 0.7f, 4f);
            shell.GetComponent<Renderer>().material.color =
                state.condition == CarCondition.Intact ? new Color(0.2f, 0.45f, 0.25f) :
                state.condition == CarCondition.Half ? new Color(0.55f, 0.45f, 0.25f) : new Color(0.18f, 0.15f, 0.14f);
            var rb = root.AddComponent<Rigidbody>();
            var car = root.AddComponent<Vehicle>();
            car.state = state; rb.mass = 1300f;

            for (int i = 0; i < 4; i++)
            {
                var w = new GameObject("WheelCollider" + i);
                w.transform.SetParent(root.transform, false);
                w.transform.localPosition = new Vector3(i % 2 == 0 ? -0.85f : 0.85f, 0.15f, i < 2 ? 1.35f : -1.35f);
                var wc = w.AddComponent<WheelCollider>(); wc.radius = 0.34f; wc.suspensionDistance = 0.18f;
                var spring = wc.suspensionSpring; spring.spring = 30000f; spring.damper = 4000f; wc.suspensionSpring = spring;
                car.wheels[i] = wc;
            }
            Point(car, PointKind.Door, new Vector3(-1.2f, 0.4f, 0.2f));
            Point(car, PointKind.Hood, new Vector3(0, 0.4f, 2.4f));
            Point(car, PointKind.Trunk, new Vector3(0, 0.4f, -2.4f));
            Point(car, PointKind.Wheel, new Vector3(1.2f, 0.2f, 1.35f));
            Point(car, PointKind.FuelCap, new Vector3(1.2f, 0.4f, -1.2f));
        }

        static void Point(Vehicle car, PointKind kind, Vector3 local)
        {
            var go = new GameObject(kind.ToString());
            go.transform.SetParent(car.transform, false);
            go.transform.localPosition = local;
            var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = Vector3.one * 0.7f;
            var p = go.AddComponent<VehiclePoint>(); p.kind = kind; p.car = car;
        }
    }

    public class SandboxWalk : MonoBehaviour
    {
        CharacterController cc; float yaw;
        void Awake() => cc = GetComponent<CharacterController>();
        void Update()
        {
            yaw += Input.GetAxis("Mouse X") * 2f;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            var move = transform.right * Input.GetAxis("Horizontal") + transform.forward * Input.GetAxis("Vertical");
            float speed = Input.GetKey(KeyCode.LeftShift) ? 4.2f : 1.6f;
            cc.SimpleMove(Vector3.ClampMagnitude(move, 1f) * speed);
            var cam = Camera.main;
            if (cam) { cam.transform.position = transform.position - transform.forward * 3.5f + Vector3.up * 2f; cam.transform.LookAt(transform.position + Vector3.up); }
        }
    }
}
