using System.Collections.Generic;
using UnityEngine;

namespace TheLast365Days.Cutscenes
{
    /// <summary>
    /// Loads every cutscene text file in Resources/Cutscenes, parses it, and keeps them by id.
    /// Files use the .txt extension because that is what Unity imports as a TextAsset on every
    /// platform; the content inside is the cutscene format documented in CutsceneParser.
    /// </summary>
    public static class CutsceneLibrary
    {
        static readonly Dictionary<string, CutsceneDef> byId = new Dictionary<string, CutsceneDef>();
        static readonly List<string> errors = new List<string>();
        static bool loaded;

        public static List<string> Errors
        {
            get
            {
                Load();
                return errors;
            }
        }

        public static void Load(bool force = false)
        {
            if (loaded && !force) return;
            loaded = true;
            byId.Clear();
            errors.Clear();

            TextAsset[] assets = Resources.LoadAll<TextAsset>("Cutscenes");
            for (int i = 0; i < assets.Length; i++)
            {
                TextAsset asset = assets[i];
                CutsceneParseResult parsed = CutsceneParser.Parse(asset.text, asset.name);

                for (int e = 0; e < parsed.Errors.Count; e++)
                {
                    errors.Add(parsed.Errors[e]);
                }

                if (parsed.Def == null) continue;
                if (string.IsNullOrEmpty(parsed.Def.id)) continue;

                if (byId.ContainsKey(parsed.Def.id))
                {
                    errors.Add(asset.name + ": duplicate id " + parsed.Def.id);
                    continue;
                }

                byId.Add(parsed.Def.id, parsed.Def);
            }
        }

        public static CutsceneDef Get(string id)
        {
            Load();
            CutsceneDef def;
            return byId.TryGetValue(id, out def) ? def : null;
        }

        public static IEnumerable<CutsceneDef> All
        {
            get
            {
                Load();
                return byId.Values;
            }
        }

        public static int Count
        {
            get
            {
                Load();
                return byId.Count;
            }
        }
    }
}
