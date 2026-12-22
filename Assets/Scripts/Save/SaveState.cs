using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TheLast365Days.Save
{
    /// <summary>
    /// One save slot. Everything here is plain serialisable data so JsonUtility can write it
    /// without any custom serialiser, and so a save can be inspected and diffed as text.
    /// </summary>
    [Serializable]
    public class SaveState
    {
        public int version = 1;
        public int day = 1;
        public float dayProgress;
        public int chapter = 1;
        public List<string> flags = new List<string>();
        public List<string> inventory = new List<string>();
        public List<string> journal = new List<string>();
        public List<string> seenCutscenes = new List<string>();
        public List<string> sketchbookPages = new List<string>();
        public string savedAtUtc = "";
    }

    public static class SaveSystem
    {
        public static string PathFor(int slot)
        {
            return Path.Combine(Application.persistentDataPath, "save_" + slot + ".json");
        }

        public static bool Save(SaveState state, int slot)
        {
            if (state == null) return false;
            try
            {
                state.savedAtUtc = DateTime.UtcNow.ToString("o");
                string json = JsonUtility.ToJson(state, true);
                File.WriteAllText(PathFor(slot), json);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError("[TL365] save failed: " + exception.Message);
                return false;
            }
        }

        public static SaveState Load(int slot)
        {
            string path = PathFor(slot);
            if (!File.Exists(path)) return null;
            try
            {
                string json = File.ReadAllText(path);
                SaveState state = JsonUtility.FromJson<SaveState>(json);
                return state;
            }
            catch (Exception exception)
            {
                Debug.LogError("[TL365] load failed: " + exception.Message);
                return null;
            }
        }

        public static bool Delete(int slot)
        {
            string path = PathFor(slot);
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }
    }
}
