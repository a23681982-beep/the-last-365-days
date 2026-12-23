using System.Collections.Generic;
using UnityEngine;

namespace TL365
{
    public static class Hud
    {
        public static string Line = "";
        public static float Until;
        public static void Say(string s) { Line = s; Until = Time.time + 2.5f; }
    }

    /// Carried items. Parts keep their condition (0..1).
    public class Pack : MonoBehaviour
    {
        public float jerrycan;                       // litres, max 20
        public float toolkit = 3;                    // repair charges
        public readonly Dictionary<CarPart, float> parts = new Dictionary<CarPart, float>();
        public readonly List<string> loot = new List<string>();
    }

    public abstract class Interactable : MonoBehaviour
    {
        public abstract string Prompt(Pack pack);    // null = nothing to do
        public virtual float HoldSeconds => 0f;
        public virtual float NoiseRadius => 0f;
        public abstract void Use(Pack pack, GameObject who);
    }

    /// Put on Adam. Look at something within reach, hold E.
    [RequireComponent(typeof(Pack))]
    public class PlayerInteractor : MonoBehaviour
    {
        public float reach = 2.2f;
        Interactable current;
        string prompt;
        float held, nextNoise, nextStep;
        Pack pack;
        CharacterController body;

        void Awake() { pack = GetComponent<Pack>(); body = GetComponent<CharacterController>(); }
        void OnDisable() { current = null; held = 0f; }

        void Update()
        {
            Footsteps();
            Interactable found = null;
            float best = reach;
            var cam = Camera.main;
            foreach (var c in Physics.OverlapSphere(transform.position + Vector3.up, reach, ~0, QueryTriggerInteraction.Collide))
            {
                var i = c.GetComponent<Interactable>();
                if (!i || i.Prompt(pack) == null || Blocked(c)) continue;
                Vector3 to = c.transform.position - transform.position;
                float score = to.magnitude;
                if (cam && Vector3.Dot(cam.transform.forward, to.normalized) < 0.2f) score += 1f;
                if (score < best) { best = score; found = i; }
            }
            if (found != current) { current = found; held = 0f; }
            prompt = current ? current.Prompt(pack) : null;
            if (!current || !Input.GetKey(KeyCode.E)) { held = 0f; return; }
            if (current.HoldSeconds <= 0f && !Input.GetKeyDown(KeyCode.E)) return;

            held += Time.deltaTime;
            if (current.NoiseRadius > 0f && Time.time >= nextNoise)
            {
                nextNoise = Time.time + 1f;
                NoiseSystem.Emit(current.transform.position, current.NoiseRadius, gameObject, "work");
            }
            if (held >= current.HoldSeconds) { held = 0f; current.Use(pack, gameObject); }
        }

        bool Blocked(Collider target)      // no reaching through walls or the garage door
        {
            Vector3 eye = transform.position + Vector3.up * 0.5f;
            return Physics.Linecast(eye, target.bounds.center, out var h, ~0, QueryTriggerInteraction.Ignore)
                   && h.collider != target && !h.transform.IsChildOf(target.transform.root) && !h.transform.IsChildOf(transform);
        }

        void Footsteps()
        {
            if (!body || Time.time < nextStep) return;
            Vector3 v = body.velocity; v.y = 0f;
            if (v.magnitude < 0.2f) return;          // standing still is silent
            nextStep = Time.time + 0.45f;
            float r = Input.GetKey(KeyCode.LeftControl) ? NoiseSystem.Crouch : v.magnitude > 2.5f ? NoiseSystem.Run : NoiseSystem.Walk;
            NoiseSystem.Emit(transform.position, r, gameObject, "step");
        }

        void OnGUI()
        {
            var s = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Max(14, Screen.height / 40) };
            if (prompt != null)
            {
                string bar = current && current.HoldSeconds > 0f && held > 0f ? "  " + Mathf.RoundToInt(100f * held / current.HoldSeconds) + "%" : "";
                GUI.Label(new Rect(0, Screen.height * 0.58f, Screen.width, 40), "[E] " + prompt + bar, s);
            }
            if (Time.time < Hud.Until) GUI.Label(new Rect(0, Screen.height * 0.82f, Screen.width, 40), Hud.Line, s);
        }
    }
}
