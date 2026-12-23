using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TL365
{
    [Serializable]
    public class GameSave
    {
        public int version = 2, day = 1;
        public List<string> flags = new List<string>(), inventory = new List<string>(), journal = new List<string>();
        public float jerrycan, toolkit = 3;
        public List<CarPart> packParts = new List<CarPart>();
        public List<float> packHealth = new List<float>();
        public List<VehicleState> vehicles = new List<VehicleState>();
    }

    /// Writes to a temp file first, so a crash mid-save cannot destroy the old save.
    public static class SaveStore
    {
        static string PathFor(int slot) => Path.Combine(Application.persistentDataPath, "save_" + slot + ".json");

        public static void Save(GameSave data, int slot)
        {
            foreach (var car in UnityEngine.Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None))
            {
                var p = car.transform.position;
                car.state.x = p.x; car.state.y = p.y; car.state.z = p.z; car.state.yaw = car.transform.eulerAngles.y;
                data.vehicles.RemoveAll(v => v.id == car.state.id);
                data.vehicles.Add(car.state);
            }
            var pack = UnityEngine.Object.FindAnyObjectByType<Pack>();
            if (pack)
            {
                data.jerrycan = pack.jerrycan; data.toolkit = pack.toolkit; data.inventory = new List<string>(pack.loot);
                data.packParts.Clear(); data.packHealth.Clear();
                foreach (var kv in pack.parts) { data.packParts.Add(kv.Key); data.packHealth.Add(kv.Value); }
            }
            string path = PathFor(slot), tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak"); else File.Move(tmp, path);
        }

        /// Call after the world has spawned its cars (same ids as when saved).
        public static void Apply(GameSave data)
        {
            foreach (var car in UnityEngine.Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None))
            {
                var v = data.vehicles.Find(x => x.id == car.state.id);
                if (v == null) continue;
                car.state = v;
                car.transform.SetPositionAndRotation(new Vector3(v.x, v.y, v.z), Quaternion.Euler(0f, v.yaw, 0f));
            }
            var pack = UnityEngine.Object.FindAnyObjectByType<Pack>();
            if (!pack) return;
            pack.jerrycan = data.jerrycan; pack.toolkit = data.toolkit;
            pack.loot.Clear(); pack.loot.AddRange(data.inventory); pack.parts.Clear();
            for (int i = 0; i < data.packParts.Count; i++) pack.parts[data.packParts[i]] = data.packHealth[i];
        }

        public static GameSave Load(int slot)
        {
            foreach (var path in new[] { PathFor(slot), PathFor(slot) + ".bak" })
            {
                try { if (File.Exists(path)) return JsonUtility.FromJson<GameSave>(File.ReadAllText(path)); }
                catch (Exception e) { Debug.LogWarning("[TL365] bad save " + path + ": " + e.Message); }
            }
            return null;
        }
    }
}
