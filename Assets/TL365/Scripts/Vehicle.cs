using UnityEngine;

namespace TL365
{
    [RequireComponent(typeof(Rigidbody))]
    public class Vehicle : MonoBehaviour
    {
        public VehicleState state = new VehicleState();
        public WheelCollider[] wheels = new WheelCollider[4];   // FL, FR, RL, RR
        public Transform[] wheelMeshes = new Transform[4];
        public float motorTorque = 900f, brakeTorque = 2500f, maxSteer = 32f;
        [Tooltip("GDD decision: first day a car may move. 37 = the old ambulance (proposal), 69 = original plan.")]
        public int firstDrivableDay = 37;
        public static int CurrentDay = 37;

        public bool EngineOn { get; private set; }
        public bool Occupied => driver != null;
        public float SpeedKmh => body.linearVelocity.magnitude * 3.6f;   // Unity 6 API

        Rigidbody body;
        GameObject driver;
        Behaviour[] paused;
        CharacterController driverBody;
        float nextNoise, enteredAt, steer;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.mass = 1300f;
            body.centerOfMass = new Vector3(0f, 0.25f, 0f);
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        public void Enter(GameObject who)
        {
            if (Occupied) return;
            driver = who; enteredAt = Time.time;
            driverBody = who.GetComponent<CharacterController>();
            var list = new System.Collections.Generic.List<Behaviour>();
            foreach (var b in who.GetComponents<MonoBehaviour>())      // pauses PlayerRig, interactor, etc.
                if (b.enabled) { b.enabled = false; list.Add(b); }
            paused = list.ToArray();
            if (driverBody) driverBody.enabled = false;
            foreach (var r in who.GetComponentsInChildren<Renderer>()) r.enabled = false;
            who.transform.SetParent(transform, true);
            Noise(NoiseSystem.CarDoor, "door");
        }

        void Exit()
        {
            EngineOn = false;
            var who = driver; driver = null;
            who.transform.SetParent(null, true);
            Vector3 side = transform.position - transform.right * 1.8f;
            if (Physics.CheckSphere(side + Vector3.up, 0.35f)) side = transform.position + transform.right * 1.8f;
            who.transform.SetPositionAndRotation(side + Vector3.up * 0.1f, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            foreach (var r in who.GetComponentsInChildren<Renderer>()) r.enabled = true;
            if (driverBody) driverBody.enabled = true;
            foreach (var b in paused) if (b) b.enabled = true;
            Noise(NoiseSystem.CarDoor, "door");
        }

        void Update()
        {
            if (!Occupied) return;
            if (Input.GetKeyDown(KeyCode.E) && Time.time > enteredAt + 0.3f && SpeedKmh < 5f) { Exit(); return; }
            if (Input.GetKeyDown(KeyCode.R)) ToggleEngine();
            if (Input.GetKeyDown(KeyCode.H) && state.Works(CarPart.Battery)) Noise(NoiseSystem.Horn, "horn");
        }

        void ToggleEngine()
        {
            if (EngineOn) { EngineOn = false; return; }
            string why = "Not yet: you still need to learn this (story lock).";
            if (CurrentDay >= firstDrivableDay && state.CanStart(out why)) { EngineOn = true; Noise(NoiseSystem.EngineStart, "start"); }
            else { Noise(NoiseSystem.CrankFail, "crank"); Hud.Say(why); }
        }

        void FixedUpdate()
        {
            float throttle = EngineOn && Occupied ? Input.GetAxis("Vertical") : 0f;
            float turn = Occupied ? Input.GetAxis("Horizontal") : 0f;
            bool handbrake = !Occupied || Input.GetKey(KeyCode.Space);
            bool flat = !state.Works(CarPart.Tyres);
            float speed01 = Mathf.Clamp01(SpeedKmh / 70f);

            steer = Mathf.MoveTowards(steer, turn, 3f * Time.fixedDeltaTime);
            float angle = steer * Mathf.Lerp(maxSteer, maxSteer * 0.35f, speed01);
            if (flat && SpeedKmh > 2f) angle -= 4f;                      // pulls to the left

            bool over = SpeedKmh >= state.TopSpeedKmh();
            bool reversing = Vector3.Dot(body.linearVelocity, transform.forward) * throttle < -0.5f;
            float brake = handbrake ? brakeTorque
                        : reversing ? brakeTorque * (0.2f + 0.8f * state.Get(CarPart.Brakes))
                        : over ? 300f : EngineOn ? 0f : 200f;
            for (int i = 0; i < wheels.Length; i++)
            {
                if (!wheels[i]) continue;
                if (i < 2) wheels[i].steerAngle = angle;
                else wheels[i].motorTorque = over || reversing ? 0f : throttle * motorTorque * state.Get(CarPart.Engine);
                wheels[i].brakeTorque = brake;
                if (wheelMeshes.Length > i && wheelMeshes[i])
                {
                    wheels[i].GetWorldPose(out var p, out var q);
                    wheelMeshes[i].SetPositionAndRotation(p, q);
                }
            }

            if (!EngineOn) return;
            if (!state.Tick(Time.fixedDeltaTime, speed01, throttle)) { EngineOn = false; Hud.Say("The engine dies."); }
            if (Time.time >= nextNoise)
            {
                nextNoise = Time.time + 0.5f;
                float r = SpeedKmh > 3f ? NoiseSystem.Driving : NoiseSystem.Idle;
                Noise(flat && SpeedKmh > 3f ? r * NoiseSystem.FlatTyreMultiplier : r, "engine");
            }
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (!Occupied || !cam) return;
            Vector3 eye = transform.position + Vector3.up * 1.6f;
            Vector3 want = eye - transform.forward * 6f + Vector3.up;
            Vector3 dir = want - eye;
            float best = dir.magnitude;
            foreach (var h in Physics.SphereCastAll(eye, 0.25f, dir.normalized, best, ~0, QueryTriggerInteraction.Ignore))
                if (h.distance > 0f && !h.transform.IsChildOf(transform)) best = Mathf.Min(best, h.distance);
            cam.transform.position = Vector3.Lerp(cam.transform.position, eye + dir.normalized * best, 1f - Mathf.Exp(-8f * Time.deltaTime));
            cam.transform.LookAt(eye);
        }

        void OnCollisionEnter(Collision c)
        {
            float v = c.relativeVelocity.magnitude;
            if (v < 4f) return;
            state.Crash(v);
            Noise(Mathf.Min(NoiseSystem.Horn, v * 5f), "crash");
        }

        void Noise(float radius, string tag) => NoiseSystem.Emit(transform.position, radius, gameObject, tag);
    }
}
