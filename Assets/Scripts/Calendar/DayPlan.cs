using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TheLast365Days.Calendar
{
    /// <summary>One day of the campaign, as written in the day plan.</summary>
    [Serializable]
    public class DayPlanEntry
    {
        public int day;
        public string date = "";
        public DayType type;
        public int minutes;
        public float threat;
        public string[] cutscenes = new string[0];
        public string beats = "";
    }

    /// <summary>
    /// The 365-day plan as data, transcribed from GDD v5 Appendix B into
    /// Resources/Calendar/day_plan.txt. Nothing here is hard-coded: the plan is the file.
    /// Parsing is deliberately plain (split, TryParse, no LINQ, no exceptions inside the loop) so
    /// it behaves the same in the editor, in a player and in a test.
    /// </summary>
    public class DayPlan
    {
        readonly List<DayPlanEntry> entries = new List<DayPlanEntry>();
        readonly List<string> errors = new List<string>();

        public List<DayPlanEntry> Entries { get { return entries; } }
        public List<string> Errors { get { return errors; } }
        public int Count { get { return entries.Count; } }
        public bool Ok { get { return errors.Count == 0 && entries.Count > 0; } }

        public static DayPlan Parse(string text, string sourceName)
        {
            var plan = new DayPlan();
            if (string.IsNullOrEmpty(text))
            {
                plan.errors.Add(sourceName + ": file is empty");
                return plan;
            }

            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#", StringComparison.Ordinal)) continue;

                string[] parts = line.Split('|');
                if (parts.Length < 7)
                {
                    plan.errors.Add(sourceName + ":" + (i + 1) + ": expected 7 fields, found " + parts.Length);
                    continue;
                }

                var entry = new DayPlanEntry();
                int dayNumber;
                if (!int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out dayNumber))
                {
                    plan.errors.Add(sourceName + ":" + (i + 1) + ": day is not a number: '" + parts[0] + "'");
                    continue;
                }
                entry.day = dayNumber;
                entry.date = parts[1].Trim();

                string typeLetter = parts[2].Trim().ToUpperInvariant();
                if (typeLetter == "C") entry.type = DayType.Calm;
                else if (typeLetter == "R") entry.type = DayType.Route;
                else if (typeLetter == "H") entry.type = DayType.Hardship;
                else if (typeLetter == "S") entry.type = DayType.Story;
                else
                {
                    plan.errors.Add(sourceName + ":" + (i + 1) + ": unknown day type '" + parts[2] + "'");
                    continue;
                }

                int minutes;
                if (!int.TryParse(parts[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes))
                {
                    plan.errors.Add(sourceName + ":" + (i + 1) + ": minutes is not a number: '" + parts[3] + "'");
                    continue;
                }
                entry.minutes = minutes;

                float threat;
                if (!float.TryParse(parts[4].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out threat))
                {
                    plan.errors.Add(sourceName + ":" + (i + 1) + ": threat is not a number: '" + parts[4] + "'");
                    continue;
                }
                entry.threat = threat;

                entry.cutscenes = SplitIds(parts[5]);
                entry.beats = parts[6].Trim();

                plan.entries.Add(entry);
            }

            if (plan.entries.Count > 0)
            {
                int expected = 1;
                for (int i = 0; i < plan.entries.Count; i++)
                {
                    if (plan.entries[i].day != expected)
                    {
                        plan.errors.Add(sourceName + ": day " + plan.entries[i].day +
                                        " appears where day " + expected + " was expected");
                        break;
                    }
                    expected++;
                }
            }

            return plan;
        }

        static string[] SplitIds(string value)
        {
            if (string.IsNullOrEmpty(value)) return new string[0];
            string[] parts = value.Split(',');
            var ids = new List<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                string id = parts[i].Trim();
                if (id.Length > 0) ids.Add(id);
            }
            return ids.ToArray();
        }

        public DayPlanEntry For(int day)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].day == day) return entries[i];
            }
            return null;
        }

        public int TotalMinutes()
        {
            int total = 0;
            for (int i = 0; i < entries.Count; i++) total += entries[i].minutes;
            return total;
        }

        public int CountOf(DayType type)
        {
            int count = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].type == type) count++;
            }
            return count;
        }

        /// <summary>Day types in order, for CampaignCalendar.ValidateDayTypes.</summary>
        public List<DayType> TypeList()
        {
            var types = new List<DayType>(entries.Count);
            for (int i = 0; i < entries.Count; i++) types.Add(entries[i].type);
            return types;
        }
    }

    public static class DayPlanLibrary
    {
        static DayPlan cached;

        public static DayPlan Load(bool force = false)
        {
            if (cached != null && !force) return cached;

            TextAsset asset = Resources.Load<TextAsset>("Calendar/day_plan");
            if (asset == null)
            {
                cached = new DayPlan();
                cached.Errors.Add("Resources/Calendar/day_plan.txt is missing");
                return cached;
            }

            cached = DayPlan.Parse(asset.text, asset.name);
            return cached;
        }
    }
}
