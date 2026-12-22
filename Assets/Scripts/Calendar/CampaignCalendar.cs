using System.Collections.Generic;
using UnityEngine;

namespace TheLast365Days.Calendar
{
    public enum DayPhase
    {
        Dawn = 0,
        Morning = 1,
        Afternoon = 2,
        Dusk = 3,
        Evening = 4,
        Night = 5,
        DeepNight = 6
    }

    [System.Serializable]
    public class Chapter
    {
        public int number;
        public string name;
        public int firstDay;
        public int lastDay;
        public string season;
        public float realMinutes;
    }

    /// <summary>
    /// The 365-day spine from GDD 3.3-3.6: chapters, phases, and the rules a day table must
    /// satisfy. Pure logic with no scene dependency, so it can be reasoned about and tested
    /// before any level exists.
    /// </summary>
    public static class CampaignCalendar
    {
        public const int TotalDays = 365;

        // Phase shares inside a day, GDD 3.3. They sum to 1.
        public static readonly float[] PhaseShares = { 0.08f, 0.24f, 0.24f, 0.12f, 0.12f, 0.16f, 0.04f };

        static readonly Chapter[] chapters =
        {
            new Chapter { number = 1, name = "Awakening", firstDay = 1, lastDay = 3, season = "Spring", realMinutes = 20f },
            new Chapter { number = 2, name = "First Nights", firstDay = 4, lastDay = 14, season = "Spring", realMinutes = 51f },
            new Chapter { number = 3, name = "The Signal", firstDay = 15, lastDay = 35, season = "Spring", realMinutes = 94f },
            new Chapter { number = 4, name = "The Hospital", firstDay = 36, lastDay = 60, season = "Spring", realMinutes = 117f },
            new Chapter { number = 5, name = "The Highway", firstDay = 61, lastDay = 95, season = "Spring to Summer", realMinutes = 153f },
            new Chapter { number = 6, name = "The Forest", firstDay = 96, lastDay = 130, season = "Summer", realMinutes = 164f },
            new Chapter { number = 7, name = "The Bunker", firstDay = 131, lastDay = 170, season = "Summer", realMinutes = 169f },
            new Chapter { number = 8, name = "The Loss", firstDay = 171, lastDay = 185, season = "Summer to Autumn", realMinutes = 58f },
            new Chapter { number = 9, name = "Alone", firstDay = 186, lastDay = 230, season = "Autumn", realMinutes = 205f },
            new Chapter { number = 10, name = "The Truth", firstDay = 231, lastDay = 280, season = "Autumn to Winter", realMinutes = 221f },
            new Chapter { number = 11, name = "The Final Journey", firstDay = 281, lastDay = 335, season = "Winter", realMinutes = 234f },
            new Chapter { number = 12, name = "The Gate", firstDay = 336, lastDay = 365, season = "Winter", realMinutes = 135f }
        };

        public static Chapter[] Chapters
        {
            get { return chapters; }
        }

        public static Chapter ChapterFor(int day)
        {
            int clamped = Mathf.Clamp(day, 1, TotalDays);
            for (int i = 0; i < chapters.Length; i++)
            {
                if (clamped >= chapters[i].firstDay && clamped <= chapters[i].lastDay) return chapters[i];
            }
            return chapters[chapters.Length - 1];
        }

        /// <summary>Where a normalised day (0 at dawn, 1 at the end of deep night) falls.</summary>
        public static DayPhase PhaseFor(float normalised)
        {
            float value = Mathf.Clamp01(normalised);
            float running = 0f;
            for (int i = 0; i < PhaseShares.Length; i++)
            {
                running += PhaseShares[i];
                if (value < running) return (DayPhase)i;
            }
            return DayPhase.DeepNight;
        }

        public static float PhaseStart(DayPhase phase)
        {
            float running = 0f;
            for (int i = 0; i < (int)phase && i < PhaseShares.Length; i++)
            {
                running += PhaseShares[i];
            }
            return running;
        }

        public static float TotalRealMinutes()
        {
            float total = 0f;
            for (int i = 0; i < chapters.Length; i++) total += chapters[i].realMinutes;
            return total;
        }

        /// <summary>
        /// The rules from GDD 3.6 that a written day table has to satisfy: no two Hardship days
        /// in a row; a Calm day within three days after every Hardship day; every chapter after
        /// the first has at least ten percent Calm days.
        /// </summary>
        public static List<string> ValidateDayTypes(IList<DayType> dayTypes)
        {
            var issues = new List<string>();
            if (dayTypes == null || dayTypes.Count == 0)
            {
                issues.Add("day table is empty");
                return issues;
            }

            if (dayTypes.Count != TotalDays)
            {
                issues.Add("day table has " + dayTypes.Count + " days, expected " + TotalDays);
            }

            for (int i = 1; i < dayTypes.Count; i++)
            {
                if (dayTypes[i] == DayType.Hardship && dayTypes[i - 1] == DayType.Hardship)
                {
                    issues.Add("day " + (i + 1) + ": two Hardship days in a row");
                }
            }

            for (int i = 0; i < dayTypes.Count; i++)
            {
                if (dayTypes[i] != DayType.Hardship) continue;

                bool calmSoon = false;
                for (int j = i + 1; j <= i + 3 && j < dayTypes.Count; j++)
                {
                    if (dayTypes[j] == DayType.Calm)
                    {
                        calmSoon = true;
                        break;
                    }
                }
                if (!calmSoon)
                {
                    issues.Add("day " + (i + 1) + ": Hardship day has no Calm day within three days after it");
                }
            }

            for (int c = 1; c < chapters.Length; c++)
            {
                Chapter chapter = chapters[c];
                int calm = 0;
                int total = 0;
                for (int day = chapter.firstDay; day <= chapter.lastDay && day <= dayTypes.Count; day++)
                {
                    total++;
                    if (dayTypes[day - 1] == DayType.Calm) calm++;
                }
                if (total > 0 && (float)calm / total < 0.1f)
                {
                    issues.Add("chapter " + chapter.number + " (" + chapter.name + "): only " +
                               Mathf.RoundToInt(100f * calm / total) + " percent Calm days, minimum is 10");
                }
            }

            return issues;
        }
    }
}
