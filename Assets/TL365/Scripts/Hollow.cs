using UnityEngine;

namespace TL365
{
    /// Blind enemy: it only knows the last place it heard something, plus touch.
    [RequireComponent(typeof(CharacterController))]
    public class Hollow : MonoBehaviour, IHearNoise
    {
        public enum State { Dormant, Investigate, Listen }
        public float walkSpeed = 0.9f, rushSpeed = 3.2f, touchRange = 1.1f, listenSeconds = 6f;
        public State state = State.Dormant;

        CharacterController body;
        Vector3 target;
        float urgency, timer, nextTouch;

        public static event System.Action<Hollow, GameObject> Touched;

        Transform player;

        void Awake() => body = GetComponent<CharacterController>();
        void OnEnable() => NoiseSystem.Register(this);
        void OnDisable() => NoiseSystem.Unregister(this);

        public void Hear(Noise noise, float strength)
        {
            // A weak sound never overrides a stronger one that is still being followed.
            if (state == State.Investigate && strength < urgency) return;
            target = noise.Position;
            urgency = strength;
            state = State.Investigate;
        }

        void Update()
        {
            Vector3 move = Vector3.zero;
            if (state == State.Investigate)
            {
                Vector3 to = target - transform.position; to.y = 0f;
                if (to.magnitude < 0.8f) { state = State.Listen; timer = listenSeconds; }
                else
                {
                    var dir = to.normalized;
                    move = dir * Mathf.Lerp(walkSpeed, rushSpeed, urgency);
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 6f * Time.deltaTime);
                }
            }
            else if (state == State.Listen)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f) { state = State.Dormant; urgency = 0f; }
            }
            body.SimpleMove(move);
            Touch();
        }

        void Touch()
        {
            if (!player) { var p = FindAnyObjectByType<PlayerInteractor>(); if (p) player = p.transform; else return; }
            if (player.parent || Time.time < nextTouch) return;            // parent = sitting in a car
            if ((player.position - transform.position).sqrMagnitude > touchRange * touchRange) return;
            nextTouch = Time.time + 2f;
            Touched?.Invoke(this, player.gameObject);
        }
    }
}
