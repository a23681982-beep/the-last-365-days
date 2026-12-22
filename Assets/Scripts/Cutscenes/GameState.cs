using System.Collections.Generic;

namespace TheLast365Days.Cutscenes
{
    /// <summary>Story flags. Cutscenes set these; gameplay reads them.</summary>
    public static class GameFlags
    {
        static readonly HashSet<string> flags = new HashSet<string>();

        public static bool Has(string flag)
        {
            return !string.IsNullOrEmpty(flag) && flags.Contains(flag);
        }

        public static void Set(string flag)
        {
            if (!string.IsNullOrEmpty(flag)) flags.Add(flag);
        }

        public static void Clear()
        {
            flags.Clear();
        }

        public static int Count { get { return flags.Count; } }

        public static List<string> Snapshot()
        {
            return new List<string>(flags);
        }

        public static void Restore(IEnumerable<string> values)
        {
            flags.Clear();
            if (values == null) return;
            foreach (string value in values)
            {
                if (!string.IsNullOrEmpty(value)) flags.Add(value);
            }
        }
    }

    /// <summary>What the player is carrying.</summary>
    public static class Inventory
    {
        static readonly List<string> items = new List<string>();

        public static void Add(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            if (!items.Contains(itemId)) items.Add(itemId);
        }

        public static bool Has(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && items.Contains(itemId);
        }

        public static int Count { get { return items.Count; } }

        public static List<string> Snapshot()
        {
            return new List<string>(items);
        }

        public static void Restore(IEnumerable<string> values)
        {
            items.Clear();
            if (values == null) return;
            foreach (string value in values)
            {
                if (!string.IsNullOrEmpty(value)) items.Add(value);
            }
        }
    }

    /// <summary>Adam's journal: one line per entry, in the order they happened.</summary>
    public static class Journal
    {
        static readonly List<string> lines = new List<string>();

        public static void Add(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            lines.Add(line);
        }

        public static int Count { get { return lines.Count; } }

        public static List<string> Snapshot()
        {
            return new List<string>(lines);
        }

        public static void Restore(IEnumerable<string> values)
        {
            lines.Clear();
            if (values == null) return;
            foreach (string value in values)
            {
                if (!string.IsNullOrEmpty(value)) lines.Add(value);
            }
        }
    }
}
