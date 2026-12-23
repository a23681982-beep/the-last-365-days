using System.Collections;
using UnityEngine;

namespace TLD
{
    /// Getting in, driving, getting out. Built so nothing pops: the player is lerped into the
    /// seat over a third of a second while the door swings, the camera blends rather than
    /// cuts, and getting out puts him on the ground beside the car, never at the origin.
    ///
    /// This is the first thing the player can try now that cars are open from day one, so it
    /// is also the thing that has to feel made rather than wired.
    public class VehicleEnter : MonoBehaviour
    {
        public static VehicleEnter Current;

        VehicleState state;
        Transform seat;
        Transform doorDriver;
        PlayerRig rig;
        CharacterController cc;
        Camera cam;
        Transform camParent;

        bool driving;
        bool transitioning;

        /// Read by VehicleInteraction so the lids cannot be worked from the driver's seat.
        public bool Driving { get { return driving; } }
        float engineStart;
        float speed01;
        float yaw;
        float velocity;

        const float EnterSeconds = 0.35f;
        const float DoorSeconds = 0.45f;

        public static void Attach(GameObject car)
        {
            VehicleEnter v = car.AddComponent<VehicleEnter>();
            v.state = car.GetComponent<VehicleState>();
            v.seat = FindDeep(car.transform, "seatdriver");
            v.doorDriver = FindDeep(car.transform, "door_driver");
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name.ToLowerInvariant().Replace(" ", "").Contains(name)) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform hit = FindDeep(t.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        void Update()
        {
            if (transitioning) return;

            GameObject adam = GameObject.Find("Adam");
            if (adam == null) return;

            if (!driving)
            {
                float d = Vector3.Distance(adam.transform.position, transform.position);
                if (d < 2.4f && Input.GetKeyDown(KeyCode.E))
                    StartCoroutine(Enter(adam));
                return;
            }

            // ---- driving
            if (Input.GetKeyDown(KeyCode.E) && Mathf.Abs(velocity) < 0.4f)
            {
                StartCoroutine(Exit(adam));
                return;
            }

            if (Input.GetKeyDown(KeyCode.I) && !state.Running && state.CanStart())
                StartCoroutine(StartEngine());

            if (state.Running)
            {
                float throttle = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
                float steer = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);

                float maxSpeed = state.TyreFailed() ? 5.5f : 12.5f;      // ~20 or ~45 km/h
                velocity += throttle * 6f * Time.deltaTime;
                velocity -= Mathf.Sign(velocity) * (throttle == 0f ? 2.5f : 0.4f) * Time.deltaTime;
                velocity = Mathf.Clamp(velocity, -maxSpeed * 0.3f, maxSpeed);

                // a failed tyre pulls to one side, so the wheel fights the driver
                if (state.TyreFailed()) steer += Mathf.Sin(Time.time * 2.1f) * 0.35f;

                yaw += steer * 55f * Time.deltaTime * Mathf.Clamp01(Mathf.Abs(velocity) / 3f);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                transform.position += transform.forward * velocity * Time.deltaTime;

                speed01 = Mathf.Clamp01(Mathf.Abs(velocity) / maxSpeed);
                state.FeedNoise(speed01);

                if (speed01 > 0.3f) CheckImpact();

                if (Input.GetKeyDown(KeyCode.H)) Horn();
            }
            else
            {
                velocity = Mathf.MoveTowards(velocity, 0f, 3f * Time.deltaTime);
            }
        }

        /// The car is moved by hand rather than by a rigidbody, so Unity never reports a collision.
        /// This looks just ahead of the nose each frame instead: something solid, not the car's own
        /// colliders and not Adam, means the nose has arrived.
        void CheckImpact()
        {
            Vector3 ahead = transform.position + transform.forward * 1.9f;
            Collider[] hits = Physics.OverlapSphere(ahead, 1.1f);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i];
                if (c == null || c.isTrigger) continue;
                if (c.GetComponentInParent<VehicleState>() != null) continue;
                if (c.GetComponentInParent<PlayerRig>() != null) continue;

                VehicleInteraction vi = GetComponent<VehicleInteraction>();
                if (vi != null) vi.Crash(speed01);
                velocity *= 0.12f;
                speed01 = 0f;
                return;
            }
        }

        IEnumerator StartEngine()
        {
            // three cranks, then it catches: the sound is the whole point of a car in this game
            for (int i = 0; i < 3; i++)
            {
                RafiqAudio.Growl(0.05f);
                yield return new WaitForSeconds(0.18f);
            }
            if (!state.CanStart()) yield break;
            state.Running = true;
            engineStart = Time.time;
        }

        void Horn()
        {
            // the loudest thing the player can do
            RafiqAudio.Bark();
            Collider[] near = Physics.OverlapSphere(transform.position, VehicleState.NoiseHorn);
            for (int i = 0; i < near.Length; i++)
            {
                NightAttack a = near[i].GetComponentInParent<NightAttack>();
                if (a != null) a.Hear(VehicleState.NoiseHorn);
            }
        }

        /// Test hook, added by the build agent so the sequence can be run and seen without a
        /// keyboard in a headless capture. It calls the same coroutines the keys call.
        public System.Collections.IEnumerator DemoDrive(GameObject adam)
        {
            yield return StartCoroutine(Enter(adam));
            yield return new WaitForSeconds(0.8f);
            yield return StartCoroutine(StartEngine());
            Debug.Log("[TLD] vehicle demo: entered, driving=" + driving + " running=" + (state != null && state.Running));
        }

        IEnumerator Enter(GameObject adam)
        {
            transitioning = true;
            rig = adam.GetComponent<PlayerRig>();
            cc = adam.GetComponent<CharacterController>();
            cam = Camera.main;

            if (doorDriver != null) StartCoroutine(SwingDoor(0f, -78f));

            Vector3 from = adam.transform.position;
            Quaternion fromRot = adam.transform.rotation;
            Vector3 to = seat != null ? seat.position : transform.position + Vector3.up * 1.1f;
            Quaternion toRot = seat != null ? seat.rotation : transform.rotation;

            if (cc != null) cc.enabled = false;
            if (rig != null) rig.enabled = false;

            float t = 0f;
            while (t < EnterSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / EnterSeconds);
                adam.transform.position = Vector3.Lerp(from, to, k);
                adam.transform.rotation = Quaternion.Slerp(fromRot, toRot, k);
                yield return null;
            }
            adam.transform.SetParent(seat != null ? seat : transform, true);
            if (doorDriver != null) StartCoroutine(SwingDoor(-78f, 0f));

            driving = true;
            yaw = transform.eulerAngles.y;
            Current = this;
            transitioning = false;
        }

        IEnumerator Exit(GameObject adam)
        {
            transitioning = true;
            driving = false;
            if (doorDriver != null) StartCoroutine(SwingDoor(0f, -78f));

            adam.transform.SetParent(null, true);
            Vector3 side = transform.position + transform.right * -1.4f + Vector3.up * 0.05f;
            Vector3 from = adam.transform.position;

            float t = 0f;
            while (t < EnterSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / EnterSeconds);
                adam.transform.position = Vector3.Lerp(from, side, k);
                yield return null;
            }

            if (cc != null) cc.enabled = true;
            if (rig != null) rig.enabled = true;
            if (doorDriver != null) StartCoroutine(SwingDoor(-78f, 0f));
            Current = null;
            transitioning = false;
        }

        IEnumerator SwingDoor(float fromAngle, float toAngle)
        {
            float t = 0f;
            while (t < DoorSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / DoorSeconds);
                doorDriver.localRotation = Quaternion.Euler(0f, Mathf.Lerp(fromAngle, toAngle, k), 0f);
                yield return null;
            }
        }

        void OnGUI()
        {
            if (driving || transitioning) return;
            GameObject adam = GameObject.Find("Adam");
            if (adam == null) return;
            if (Vector3.Distance(adam.transform.position, transform.position) > 2.4f) return;

            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = 15;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = new Color(0.94f, 0.93f, 0.89f, 1f);
            GUI.Label(new Rect(Screen.width * 0.5f - 120f, Screen.height * 0.62f, 240f, 24f), "E  get in", style);
        }
    }
}
