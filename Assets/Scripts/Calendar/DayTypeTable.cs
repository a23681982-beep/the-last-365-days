using System;
using UnityEngine;

namespace TheLast365Days.Calendar
{
    /// <summary>GDD 3.2 / 3.6: the five kinds of day.</summary>
    public enum DayType
    {
        Calm = 0,
        Route = 1,
        Hardship = 2,
        Story = 3,
        StorySetPiece = 4
    }

    [Serializable]
    public class DayTypeRule
    {
        public DayType type;
        public float realMinutes;
        public int minBeats;

        /// <summary>How many in-game minutes pass per real minute (GDD 3.2).</summary>
        public float ClockScale
        {
            get { return realMinutes <= 0f ? 0f : 1440f / realMinutes; }
        }

        public float RealSeconds
        {
            get { return realMinutes * 60f; }
        }
    }

    /// <summary>
    /// The day length table. GDD 3.2 is explicit that these live in data, never hard-coded at
    /// call sites: Calm 3 real minutes (480x), Route 4 (360x), Hardship 5 (288x),
    /// Story 6 (240x), Story set piece 7 (205.7x).
    /// </summary>
    [CreateAssetMenu(menuName = "The Last 365 Days/Day Type Table", fileName = "DayTypeTable")]
    public class DayTypeTable : ScriptableObject
    {
        public DayTypeRule[] rules = DefaultRules();

        public static DayTypeRule[] DefaultRules()
        {
            return new[]
            {
                new DayTypeRule { type = DayType.Calm, realMinutes = 3f, minBeats = 2 },
                new DayTypeRule { type = DayType.Route, realMinutes = 4f, minBeats = 3 },
                new DayTypeRule { type = DayType.Hardship, realMinutes = 5f, minBeats = 3 },
                new DayTypeRule { type = DayType.Story, realMinutes = 6f, minBeats = 4 },
                new DayTypeRule { type = DayType.StorySetPiece, realMinutes = 7f, minBeats = 4 }
            };
        }

        public DayTypeRule For(DayType type)
        {
            if (rules != null)
            {
                for (int i = 0; i < rules.Length; i++)
                {
                    if (rules[i] != null && rules[i].type == type) return rules[i];
                }
            }
            DayTypeRule[] fallback = DefaultRules();
            for (int i = 0; i < fallback.Length; i++)
            {
                if (fallback[i].type == type) return fallback[i];
            }
            return fallback[0];
        }
    }
}
