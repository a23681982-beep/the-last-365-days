using System;
using UnityEngine;

namespace TL365
{
    /// Replaces the one-day DayClock: 365 days, length by day type, no light pop at night.
    public class DayCycle : MonoBehaviour
    {
        public int day = 1;
        [Range(0, 1)] public float time01;
        public char dayType = 'S';          // C R H S  (set piece: minutes = 7)
        public float minutes = 7f;
        public Light sun;
        public Gradient sunColour;          // fill in the Inspector
        public AnimationCurve sunIntensity = new AnimationCurve(
            new Keyframe(0, 0.3f), new Keyframe(0.2f, 1.1f), new Keyframe(0.45f, 1.3f),
            new Keyframe(0.68f, 0.6f), new Keyframe(0.8f, 0.05f), new Keyframe(1, 0.03f));
        public Func<int, (char type, float minutes)> Lookup;   // connect to DayPlanLibrary
        public event Action<int> DayStarted;

        void Start() => Begin(day);

        public void Begin(int d)
        {
            day = Mathf.Clamp(d, 1, 365); time01 = 0f; Vehicle.CurrentDay = day;
            if (Lookup != null) (dayType, minutes) = Lookup(day);
            DayStarted?.Invoke(day);
        }

        public void Sleep() { if (time01 >= 0.68f && day < 365) Begin(day + 1); }

        void Update()
        {
            time01 += Time.deltaTime / (Mathf.Max(3f, minutes) * 60f);
            if (time01 >= 1f) { if (day < 365) Begin(day + 1); else time01 = 1f; }
            if (!sun) return;
            // Elevation is continuous: rises, sets at 0.8, then stays under the horizon.
            float elevation = time01 < 0.8f ? Mathf.Sin(time01 / 0.8f * Mathf.PI) * 58f + 3f
                                            : Mathf.Lerp(3f, -15f, (time01 - 0.8f) / 0.08f);
            sun.transform.rotation = Quaternion.Euler(elevation, Mathf.Lerp(100f, 260f, time01), 0f);
            sun.intensity = sunIntensity.Evaluate(time01);
            if (sunColour != null) sun.color = sunColour.Evaluate(time01);
        }
    }
}
