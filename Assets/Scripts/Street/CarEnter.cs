using System.Collections;
using UnityEngine;

namespace TLD
{
    /// Getting into and out of a car, without a teleport.
    ///
    /// There is no car-entry performance in the project: the library ships walk, idle and run
    /// only, so this is a staged sequence rather than a mocap clip - the door swings open on
    /// its hinge, Adam is carried into the seat over half a second with the camera staying on
    /// him, the door shuts, and the same in reverse to get out. It is honest movement rather
    /// than a cut, and when a real enter/exit clip arrives it replaces the middle of this
    /// coroutine and nothing else.
    public class CarEnter : MonoBehaviour
    {
        public Transform seat;
        public Transform doorPivot;
        public float doorOpenAngle = 62f;

        bool occupied;
        bool busy;
        bool doorOpen;
        float doorAngle;

        Transform player;
        PlayerRig rig;
        CharacterController controller;
        Vector3 seatRestorePos;
        Quaternion seatRestoreRot;

        public static CarEnter Nearest(Vector3 from, float maxDistance)
        {
            CarEnter best = null;
            float bestD = maxDistance;
            CarEnter[] all = Object.FindObjectsByType<CarEnter>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].occupied) continue;
                float d = Vector3.Distance(from, all[i].transform.position);
                if (d < bestD) { bestD = d; best = all[i]; }
            }
            return best;
        }

        /// -tldEnterCar: walk the whole sequence without a keyboard, so it can be seen and
        /// logged in a headless capture. Puts Adam beside the nearest car and gets him in,
        /// waits, and gets him out.
        public static IEnumerator Demo(GameObject adam)
        {
            yield return new WaitForSeconds(4f);
            CarEnter car = Nearest(adam.transform.position, 200f);
            if (car == null) { Debug.Log("[TLD] car demo: no car found"); yield break; }

            Vector3 beside = car.transform.position + car.transform.right * 1.9f + Vector3.up * 0.2f;
            adam.transform.position = beside;
            adam.transform.rotation = Quaternion.LookRotation(-car.transform.right, Vector3.up);
            yield return new WaitForSeconds(1.5f);

            car.busy = true;
            yield return car.StartCoroutine(car.EnterCar());
            yield return new WaitForSeconds(2.5f);
            yield return car.StartCoroutine(car.ExitCar());
            Debug.Log("[TLD] car demo: finished, occupied=" + car.occupied);
        }

        void Update()
        {
            if (busy) return;
            if (player == null)
            {
                GameObject adam = GameObject.Find("Adam");
                if (adam == null) return;
                player = adam.transform;
                rig = adam.GetComponent<PlayerRig>();
                controller = adam.GetComponent<CharacterController>();
            }

            float distance = Vector3.Distance(player.position, transform.position);
            if (distance > 2.6f) return;

            if (Input.GetKeyDown(KeyCode.E))
            {
                if (!occupied) StartCoroutine(EnterCar());
                else StartCoroutine(ExitCar());
            }
        }

        IEnumerator EnterCar()
        {
            busy = true;
            if (rig != null) rig.enabled = false;
            if (controller != null) controller.enabled = false;

            yield return StartCoroutine(SwingDoor(true, 0.45f));

            Vector3 from = player.position;
            Quaternion fromRot = player.rotation;
            Vector3 to = seat.position;
            Quaternion toRot = seat.rotation;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.55f;
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                player.position = Vector3.Lerp(from, to, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.12f;
                player.rotation = Quaternion.Slerp(fromRot, toRot, e);
                yield return null;
            }
            player.position = to;
            player.rotation = toRot;
            player.SetParent(transform, true);
            occupied = true;

            yield return StartCoroutine(SwingDoor(false, 0.35f));
            busy = false;
            Debug.Log("[TLD] car: entered");
        }

        IEnumerator ExitCar()
        {
            busy = true;
            yield return StartCoroutine(SwingDoor(true, 0.40f));

            player.SetParent(null, true);
            Vector3 from = player.position;
            Vector3 to = transform.position + transform.right * 1.9f + Vector3.up * 0.2f;
            Quaternion fromRot = player.rotation;
            Quaternion toRot = Quaternion.LookRotation(transform.right, Vector3.up);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.55f;
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                player.position = Vector3.Lerp(from, to, e);
                player.rotation = Quaternion.Slerp(fromRot, toRot, e);
                yield return null;
            }
            player.position = to;
            occupied = false;

            yield return StartCoroutine(SwingDoor(false, 0.40f));

            if (controller != null) controller.enabled = true;
            if (rig != null) rig.enabled = true;
            busy = false;
            Debug.Log("[TLD] car: exited");
        }

        IEnumerator SwingDoor(bool open, float seconds)
        {
            float target = open ? doorOpenAngle : 0f;
            float start = doorAngle;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / Mathf.Max(0.05f, seconds);
                doorAngle = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
                if (doorPivot != null) doorPivot.localRotation = Quaternion.Euler(0f, -doorAngle, 0f);
                yield return null;
            }
            doorAngle = target;
            doorOpen = open;
        }

        void OnGUI()
        {
            if (busy || player == null) return;
            if (Vector3.Distance(player.position, transform.position) > 2.6f) return;
            if (StingDirector.Playing) return;
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = Mathf.Max(11, Mathf.RoundToInt(Screen.height * 0.022f));
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = new Color(0.96f, 0.94f, 0.88f, 0.92f);
            GUI.Label(new Rect(0f, Screen.height * 0.60f, Screen.width, 24f),
                      occupied ? "[E]  get out" : "[E]  get in", style);
        }
    }
}
