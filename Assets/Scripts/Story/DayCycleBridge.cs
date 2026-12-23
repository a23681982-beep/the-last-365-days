using System;
using UnityEngine;
using TheLast365Days.Calendar;

namespace TLD
{
    /// FIXES 4: the 365 days, wired. The pack's DayCycle owns the day number, the day type and
    /// the length of the day, and reads both from the plan that has been sitting in
    /// Resources/Calendar/day_plan.txt since the beginning and was never consulted.
    ///
    /// Our DayClock stays the thing that dresses the light - sun angle, fog, lamps, sky
    /// exposure - but it stops counting time and follows the cycle instead, so there is one
    /// clock and not two.
    public class DayCycleBridge : MonoBehaviour
    {
        public static int CurrentDay = 1;
        public static char CurrentType = 'S';
        public static float CurrentMinutes = 7f;

        TL365.DayCycle cycle;

        public static void Build()
        {
            GameObject go = new GameObject("DayCycle");
            DayCycleBridge bridge = go.AddComponent<DayCycleBridge>();
            bridge.Init(go);
        }

        void Init(GameObject go)
        {
            cycle = go.AddComponent<TL365.DayCycle>();
            cycle.day = 1;
            cycle.sun = RenderSettings.sun;
            cycle.Lookup = Lookup;
            cycle.sunColour = SunGradient();

            // Our clock stops counting; the cycle counts.
            DayClock.ExternalTime = true;
            DayClock.ExternalTime01 = 0f;

            var first = Lookup(1);
            CurrentType = first.type;
            CurrentMinutes = first.minutes;
            Debug.Log("[TLD] day cycle: 365 days from the plan. Day 1 is type " + CurrentType +
                      ", " + CurrentMinutes.ToString("F0") + " minutes. Sun " +
                      (cycle.sun == null ? "MISSING" : "assigned"));
        }

        /// The plan's own day type and minutes for a day number. Falls back to a 7-minute story
        /// day when the plan has no entry, and says so once.
        static (char type, float minutes) Lookup(int day)
        {
            DayPlan plan = DayPlanLibrary.Load();
            for (int i = 0; i < plan.Entries.Count; i++)
            {
                DayPlanEntry e = plan.Entries[i];
                if (e.day != day) continue;
                char t = 'S';
                if (e.type == DayType.Calm) t = 'C';
                else if (e.type == DayType.Route) t = 'R';
                else if (e.type == DayType.Hardship) t = 'H';
                return (t, Mathf.Clamp(e.minutes, 3f, 7f));
            }
            return ('S', 7f);
        }

        /// Warm at both ends, neutral at noon, cold after dark. The pack's cycle evaluates this
        /// against time01, so the colour follows the sun instead of being set once.
        static Gradient SunGradient()
        {
            Gradient g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.58f, 0.34f), 0.00f),   // dawn, 3500K
                    new GradientColorKey(new Color(1.00f, 0.86f, 0.72f), 0.22f),   // morning
                    new GradientColorKey(new Color(1.00f, 0.97f, 0.92f), 0.45f),   // noon, 5500K
                    new GradientColorKey(new Color(1.00f, 0.72f, 0.44f), 0.70f),   // sunset, 2800K
                    new GradientColorKey(new Color(0.55f, 0.66f, 0.95f), 0.82f),   // dusk
                    new GradientColorKey(new Color(0.42f, 0.52f, 0.80f), 1.00f)    // night, moonlight
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 1f)
                });
            return g;
        }

        void Update()
        {
            if (cycle == null) return;
            DayClock.ExternalTime01 = cycle.time01;
            if (cycle.day != CurrentDay)
            {
                CurrentDay = cycle.day;
                var t = Lookup(CurrentDay);
                CurrentType = t.type;
                CurrentMinutes = t.minutes;
                Debug.Log("[TLD] day " + CurrentDay + " begins: type " + CurrentType + ", " +
                          CurrentMinutes.ToString("F0") + " minutes");
            }
        }
    }
}
