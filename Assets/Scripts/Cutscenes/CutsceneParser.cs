using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TheLast365Days.Cutscenes
{
    public class CutsceneParseResult
    {
        public CutsceneDef Def;
        public readonly List<string> Errors = new List<string>();
        public bool Ok { get { return Errors.Count == 0 && Def != null; } }
    }

    /// <summary>
    /// Reads the plain-text cutscene format. The same grammar is checked outside Unity by
    /// tools/verify_cutscenes.py, so a writer can add a scene and CI validates it in seconds
    /// without an editor.
    ///
    /// Header lines come first, one per line, as `key: value`.
    /// Then one step per line, starting with a verb:
    ///   say &lt;speaker&gt;: &lt;text&gt;      wait &lt;seconds&gt;        fade &lt;seconds&gt; &lt;black|clear&gt;
    ///   cut                        camera &lt;rig&gt;         sound &lt;id&gt;
    ///   flag &lt;name&gt;                item &lt;id&gt;            journal &lt;text&gt;
    ///   title &lt;text&gt;               choice &lt;prompt&gt;      option &lt;label&gt; -&gt; &lt;flag&gt;
    /// Lines starting with # are comments; blank lines are ignored.
    /// </summary>
    public static class CutsceneParser
    {
        public static CutsceneParseResult Parse(string text, string sourceName)
        {
            var result = new CutsceneParseResult();
            if (string.IsNullOrEmpty(text))
            {
                result.Errors.Add(sourceName + ": file is empty");
                return result;
            }

            var def = ScriptableObject.CreateInstance<CutsceneDef>();
            def.name = sourceName;
            result.Def = def;

            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            bool inSteps = false;
            CutsceneStep lastChoice = null;

            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                string line = raw.Trim();
                int lineNumber = i + 1;

                if (line.Length == 0) continue;
                if (line.StartsWith("#", StringComparison.Ordinal)) continue;

                if (!inSteps && IsHeader(line))
                {
                    ApplyHeader(def, line, lineNumber, result.Errors);
                    continue;
                }

                if (!inSteps)
                {
                    inSteps = true;
                }

                // An indented option line belongs to the choice above it.
                if (line.StartsWith("option ", StringComparison.Ordinal))
                {
                    if (lastChoice == null)
                    {
                        result.Errors.Add(sourceName + ":" + lineNumber + ": option without a choice above it");
                        continue;
                    }
                    string body = line.Substring("option ".Length).Trim();
                    int arrow = body.IndexOf("->", StringComparison.Ordinal);
                    if (arrow < 0)
                    {
                        result.Errors.Add(sourceName + ":" + lineNumber + ": option needs 'label -> flag'");
                        continue;
                    }
                    string label = body.Substring(0, arrow).Trim();
                    string flagName = body.Substring(arrow + 2).Trim();
                    if (label.Length == 0 || flagName.Length == 0)
                    {
                        result.Errors.Add(sourceName + ":" + lineNumber + ": option has an empty label or flag");
                        continue;
                    }
                    var options = new List<string>(lastChoice.options);
                    options.Add(label + "|" + flagName);
                    lastChoice.options = options.ToArray();
                    continue;
                }

                CutsceneStep step = ParseStep(line, lineNumber, sourceName, result.Errors);
                if (step != null)
                {
                    def.steps.Add(step);
                    lastChoice = step.kind == CutsceneStepKind.Choice ? step : null;
                }
            }

            Validate(def, sourceName, result.Errors);
            return result;
        }

        static bool IsHeader(string line)
        {
            int colon = line.IndexOf(':');
            if (colon <= 0) return false;
            string key = line.Substring(0, colon).Trim();
            if (key.IndexOf(' ') >= 0) return false;

            string[] keys =
            {
                "id", "tier", "title", "trigger", "runtime", "interactive", "failure",
                "skippable", "autoresolve", "handoff", "sets", "awards", "journal",
                "camera", "timeline", "audio", "replayable", "save"
            };
            for (int i = 0; i < keys.Length; i++)
            {
                if (string.Equals(keys[i], key, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static void ApplyHeader(CutsceneDef def, string line, int lineNumber, List<string> errors)
        {
            int colon = line.IndexOf(':');
            string key = line.Substring(0, colon).Trim().ToLowerInvariant();
            string value = line.Substring(colon + 1).Trim();

            switch (key)
            {
                case "id":
                    def.id = value;
                    break;
                case "tier":
                    def.tier = ParseTier(value);
                    break;
                case "title":
                    def.titleKey = value;
                    break;
                case "trigger":
                    ApplyTrigger(def, value);
                    break;
                case "runtime":
                    def.runtimeSeconds = ParseFloat(value, lineNumber, errors, "runtime");
                    break;
                case "interactive":
                    def.interactive = ParseInteractive(value);
                    break;
                case "failure":
                    def.failureCost = value;
                    break;
                case "skippable":
                    def.skippable = ParseBool(value, true);
                    break;
                case "autoresolve":
                    def.autoResolveAllowed = ParseBool(value, true);
                    break;
                case "handoff":
                    def.handoffPoint = value;
                    break;
                case "sets":
                    def.setsFlags = SplitList(value);
                    break;
                case "awards":
                    def.awardsItems = SplitList(value);
                    break;
                case "journal":
                    def.journalLine = value;
                    break;
                case "camera":
                    def.cameraRig = value;
                    break;
                case "timeline":
                    def.timelineAsset = value;
                    break;
                case "audio":
                    def.audioSnapshot = value;
                    break;
                case "replayable":
                    def.replayable = ParseBool(value, true);
                    break;
                case "save":
                    def.saveStateNote = value;
                    break;
                default:
                    errors.Add("unknown header key: " + key + " (line " + lineNumber + ")");
                    break;
            }
        }

        static void ApplyTrigger(CutsceneDef def, string value)
        {
            string[] parts = value.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return;

            string kind = parts[0].ToLowerInvariant();
            string rest = parts.Length > 1 ? parts[1].Trim() : "";

            if (kind == "day")
            {
                def.triggerKind = CutsceneTriggerKind.Day;
                int day;
                if (int.TryParse(rest, NumberStyles.Integer, CultureInfo.InvariantCulture, out day))
                {
                    def.triggerDay = day;
                }
            }
            else if (kind == "flag")
            {
                def.triggerKind = CutsceneTriggerKind.Flag;
                def.triggerFlag = rest;
            }
            else if (kind == "location")
            {
                def.triggerKind = CutsceneTriggerKind.Location;
                def.triggerLocation = rest;
            }
            else if (kind == "event")
            {
                def.triggerKind = CutsceneTriggerKind.Event;
                def.triggerEvent = rest;
            }
        }

        static CutsceneStep ParseStep(string line, int lineNumber, string sourceName, List<string> errors)
        {
            string verb;
            string body;
            int space = line.IndexOf(' ');
            if (space < 0)
            {
                verb = line;
                body = "";
            }
            else
            {
                verb = line.Substring(0, space);
                body = line.Substring(space + 1).Trim();
            }

            var step = new CutsceneStep { sourceLine = lineNumber };

            switch (verb.ToLowerInvariant())
            {
                case "say":
                {
                    int colon = body.IndexOf(':');
                    if (colon <= 0)
                    {
                        errors.Add(sourceName + ":" + lineNumber + ": say needs 'speaker: text'");
                        return null;
                    }
                    step.kind = CutsceneStepKind.Say;
                    step.speaker = body.Substring(0, colon).Trim();
                    step.text = body.Substring(colon + 1).Trim();
                    if (step.text.Length == 0)
                    {
                        errors.Add(sourceName + ":" + lineNumber + ": say has no text");
                        return null;
                    }
                    return step;
                }
                case "wait":
                {
                    step.kind = CutsceneStepKind.Wait;
                    step.duration = ParseFloat(body, lineNumber, errors, "wait");
                    return step;
                }
                case "fade":
                {
                    step.kind = CutsceneStepKind.Fade;
                    string[] parts = body.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 0)
                    {
                        errors.Add(sourceName + ":" + lineNumber + ": fade needs a duration");
                        return null;
                    }
                    step.duration = ParseFloat(parts[0], lineNumber, errors, "fade");
                    step.asset = parts.Length > 1 ? parts[1].ToLowerInvariant() : "black";
                    if (step.asset != "black" && step.asset != "clear")
                    {
                        errors.Add(sourceName + ":" + lineNumber + ": fade colour must be black or clear");
                        return null;
                    }
                    return step;
                }
                case "cut":
                    step.kind = CutsceneStepKind.Cut;
                    return step;
                case "camera":
                    step.kind = CutsceneStepKind.Camera;
                    step.asset = body;
                    return step;
                case "sound":
                    step.kind = CutsceneStepKind.Sound;
                    step.asset = body;
                    return step;
                case "flag":
                    step.kind = CutsceneStepKind.Flag;
                    step.asset = body;
                    if (body.Length == 0) errors.Add(sourceName + ":" + lineNumber + ": flag has no name");
                    return step;
                case "item":
                    step.kind = CutsceneStepKind.Item;
                    step.asset = body;
                    if (body.Length == 0) errors.Add(sourceName + ":" + lineNumber + ": item has no id");
                    return step;
                case "journal":
                    step.kind = CutsceneStepKind.Journal;
                    step.text = body;
                    return step;
                case "title":
                    step.kind = CutsceneStepKind.Title;
                    step.text = body;
                    return step;
                case "choice":
                    step.kind = CutsceneStepKind.Choice;
                    step.text = body;
                    return step;
                default:
                    errors.Add(sourceName + ":" + lineNumber + ": unknown step '" + verb + "'");
                    return null;
            }
        }

        static void Validate(CutsceneDef def, string sourceName, List<string> errors)
        {
            if (string.IsNullOrEmpty(def.id))
            {
                errors.Add(sourceName + ": missing id");
            }
            else if (!CutsceneDef.IsValidId(def.id))
            {
                errors.Add(sourceName + ": id '" + def.id + "' does not follow the GDD 5.3 scheme");
            }
            else if (!CutsceneDef.IsTierAllowed(def.id, def.tier))
            {
                errors.Add(sourceName + ": tier " + def.tier + " is not allowed for id " + def.id);
            }

            if (def.steps.Count == 0)
            {
                errors.Add(sourceName + ": no steps");
            }

            for (int i = 0; i < def.steps.Count; i++)
            {
                if (def.steps[i].kind == CutsceneStepKind.Choice && def.steps[i].options.Length == 0)
                {
                    errors.Add(sourceName + ":" + def.steps[i].sourceLine + ": choice has no options");
                }
            }
        }

        static float ParseFloat(string value, int lineNumber, List<string> errors, string label)
        {
            float parsed;
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                errors.Add("line " + lineNumber + ": " + label + " is not a number: '" + value + "'");
                return 0f;
            }
            return parsed;
        }

        static bool ParseBool(string value, bool fallback)
        {
            if (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(value, "false", StringComparison.OrdinalIgnoreCase)) return false;
            if (value == "1") return true;
            if (value == "0") return false;
            return fallback;
        }

        static CutsceneTier ParseTier(string value)
        {
            if (string.Equals(value, "T2", StringComparison.OrdinalIgnoreCase)) return CutsceneTier.T2;
            if (string.Equals(value, "T3", StringComparison.OrdinalIgnoreCase)) return CutsceneTier.T3;
            return CutsceneTier.T1;
        }

        static CutsceneInteractive ParseInteractive(string value)
        {
            if (string.Equals(value, "hold", StringComparison.OrdinalIgnoreCase)) return CutsceneInteractive.Hold;
            if (string.Equals(value, "choice", StringComparison.OrdinalIgnoreCase)) return CutsceneInteractive.Choice;
            if (string.Equals(value, "quicktime", StringComparison.OrdinalIgnoreCase)) return CutsceneInteractive.QuickTime;
            return CutsceneInteractive.None;
        }

        static string[] SplitList(string value)
        {
            if (string.IsNullOrEmpty(value)) return new string[0];
            string[] parts = value.Split(',');
            var cleaned = new List<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                string item = parts[i].Trim();
                if (item.Length > 0) cleaned.Add(item);
            }
            return cleaned.ToArray();
        }
    }
}
