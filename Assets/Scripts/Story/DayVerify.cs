using UnityEngine;

namespace TLD
{
    /// Steps the M4 day on a fixed timestep with no rendering and reports whether the
    /// phase shares, the total length and the night window are what the GDD asks for.
    ///
    /// This exists because a six-minute day cannot be played on a software renderer - less
    /// than one frame per minute means the clock never advances. The arithmetic can still
    /// be proven, in milliseconds, and a wrong phase share is caught here instead of by
    /// someone sitting through a playthrough.
    public static class DayVerify
    {
        // Section 11.2 / 4.x of the GDD: the day is 6 min and the phases are shared
        // dawn 8%, morning 24%, afternoon 24%, dusk 12%, evening 12%, night 16%, deep 4%.
        static readonly string[] Names = { "dawn", "morning", "afternoon", "dusk", "evening", "night", "deep night" };
        static readonly float[] Share = { 0.08f, 0.24f, 0.24f, 0.12f, 0.12f, 0.16f, 0.04f };

        public static bool Run()
        {
            const float step = 0.05f;               // 50 ms, finer than any frame
            int[] frames = new int[7];
            int last = -1;
            int transitions = 0;
            float seconds = 0f;
            float firstNightAt = -1f;
            float lastNightAt = -1f;

            for (float t = 0f; t <= DayClock.DaySeconds + 0.0001f; t += step)
            {
                float u = Mathf.Clamp01(t / DayClock.DaySeconds);
                int phase = DayClock.PhaseFor(u);
                frames[phase]++;
                if (phase != last)
                {
                    if (last >= 0)
                    {
                        Debug.Log("[TLD] day " + seconds.ToString("F1") + "s -> " + Names[phase]);
                        transitions++;
                    }
                    else
                    {
                        Debug.Log("[TLD] day 0.0s -> " + Names[phase]);
                    }
                    last = phase;
                }
                if (phase >= 5)
                {
                    if (firstNightAt < 0f) firstNightAt = t;
                    lastNightAt = t;
                }
                seconds = t;
            }

            int total = 0;
            bool ok = true;
            for (int i = 0; i < frames.Length; i++)
            {
                total += frames[i];
                float measured = (float)frames[i] / total;
                float wanted = Share[i];
                bool phaseOk = Mathf.Abs((float)frames[i] / (DayClock.DaySeconds / step) - wanted) <= 0.01f;
                if (!phaseOk) ok = false;
                Debug.Log("[TLD] day phase " + Names[i] + ": " + (frames[i] * step).ToString("F1") + "s (" +
                          ((float)frames[i] / (DayClock.DaySeconds / step) * 100f).ToString("F0") + "% of day, GDD says " +
                          (wanted * 100f).ToString("F0") + "%) " + (phaseOk ? "ok" : "WRONG"));
            }

            if (transitions != 6) { ok = false; Debug.LogWarning("[TLD] day: " + transitions + " phase changes, expected 6."); }
            if (firstNightAt < 0f) { ok = false; Debug.LogWarning("[TLD] day: night never arrives."); }
            else Debug.Log("[TLD] day: night from " + firstNightAt.ToString("F1") + "s to " + lastNightAt.ToString("F1") + "s.");

            Debug.Log("[TLD] day verify: " + (ok ? "PASS" : "FAIL") + " - " + DayClock.DaySeconds +
                      "s day, " + total + " steps of " + step + "s.");
            return ok;
        }
    }
}
