using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheLast365Days.Cutscenes
{
    /// <summary>Tier from GDD 5.1: T1 full, T2 short, T3 sting.</summary>
    public enum CutsceneTier
    {
        T1 = 0,
        T2 = 1,
        T3 = 2
    }

    /// <summary>What starts a cutscene (GDD 5.2: day / flag / location / event).</summary>
    public enum CutsceneTriggerKind
    {
        Day = 0,
        Flag = 1,
        Location = 2,
        Event = 3
    }

    /// <summary>GDD 5.2 interactive: none | hold | choice | quicktime.</summary>
    public enum CutsceneInteractive
    {
        None = 0,
        Hold = 1,
        Choice = 2,
        QuickTime = 3
    }

    /// <summary>One authored beat inside a cutscene.</summary>
    public enum CutsceneStepKind
    {
        Say = 0,
        Wait = 1,
        Fade = 2,
        Cut = 3,
        Camera = 4,
        Sound = 5,
        Flag = 6,
        Item = 7,
        Journal = 8,
        Choice = 9,
        Title = 10
    }

    /// <summary>A single step. One class with a kind, so the text format and the asset stay flat.</summary>
    [Serializable]
    public class CutsceneStep
    {
        public CutsceneStepKind kind;
        public string speaker = "";
        public string text = "";
        public float duration;
        public string asset = "";
        public string[] options = new string[0];
        public int sourceLine;
    }

    /// <summary>
    /// The data contract from GDD 5.2, plus the authored steps that make it playable.
    /// Cutscenes are data: the story can be written, reviewed and validated without opening Unity.
    /// </summary>
    [CreateAssetMenu(menuName = "The Last 365 Days/Cutscene", fileName = "Cutscene")]
    public class CutsceneDef : ScriptableObject
    {
        [Header("Identity")]
        public string id = "";
        public CutsceneTier tier = CutsceneTier.T1;
        public string titleKey = "";

        [Header("Trigger")]
        public CutsceneTriggerKind triggerKind = CutsceneTriggerKind.Day;
        public int triggerDay;
        public string triggerFlag = "";
        public string triggerLocation = "";
        public string triggerEvent = "";

        [Header("Production")]
        public string cameraRig = "";
        public string timelineAsset = "";
        public string audioSnapshot = "";
        public float runtimeSeconds;

        [Header("Interaction")]
        public CutsceneInteractive interactive = CutsceneInteractive.None;
        public string failureCost = "";
        public bool skippable = true;
        public bool autoResolveAllowed = true;
        public string handoffPoint = "";

        [Header("Effects")]
        public string[] setsFlags = new string[0];
        public string[] awardsItems = new string[0];
        public string journalLine = "";

        [Header("Bookkeeping")]
        public bool replayable = true;
        public string saveStateNote = "";

        [Header("Authored steps")]
        public List<CutsceneStep> steps = new List<CutsceneStep>();

        /// <summary>Prefix rule from GDD 5.3: P, S, A, TH, E, Q, D, R, K, V.</summary>
        public static bool IsValidId(string candidate)
        {
            if (string.IsNullOrEmpty(candidate)) return false;

            string[] prefixes = { "TH", "P", "S", "A", "E", "Q", "D", "R", "K", "V" };
            for (int i = 0; i < prefixes.Length; i++)
            {
                string prefix = prefixes[i];
                if (!candidate.StartsWith(prefix, StringComparison.Ordinal)) continue;
                if (candidate.Length <= prefix.Length) continue;

                bool digitsOnly = true;
                for (int c = prefix.Length; c < candidate.Length; c++)
                {
                    if (!char.IsDigit(candidate[c]))
                    {
                        digitsOnly = false;
                        break;
                    }
                }
                if (digitsOnly) return true;
            }
            return false;
        }

        /// <summary>
        /// Which tiers an id may use. GDD 5.3 fixes most of them, but says S is T1 for the
        /// landmark scenes and T2 for the rest, and K is T2 unless a death is witnessed.
        /// </summary>
        public static bool IsTierAllowed(string candidate, CutsceneTier tier)
        {
            if (string.IsNullOrEmpty(candidate)) return false;

            if (candidate.StartsWith("P", StringComparison.Ordinal)) return tier == CutsceneTier.T1;
            if (candidate.StartsWith("A", StringComparison.Ordinal)) return tier == CutsceneTier.T1;
            if (candidate.StartsWith("E", StringComparison.Ordinal)) return tier == CutsceneTier.T1;
            if (candidate.StartsWith("D", StringComparison.Ordinal)) return tier == CutsceneTier.T3;
            if (candidate.StartsWith("R", StringComparison.Ordinal)) return tier == CutsceneTier.T3;
            if (candidate.StartsWith("S", StringComparison.Ordinal))
            {
                return tier == CutsceneTier.T1 || tier == CutsceneTier.T2;
            }
            if (candidate.StartsWith("K", StringComparison.Ordinal))
            {
                return tier == CutsceneTier.T1 || tier == CutsceneTier.T2;
            }
            if (candidate.StartsWith("TH", StringComparison.Ordinal)) return tier == CutsceneTier.T2;
            if (candidate.StartsWith("Q", StringComparison.Ordinal)) return tier == CutsceneTier.T2;
            if (candidate.StartsWith("V", StringComparison.Ordinal)) return tier == CutsceneTier.T2;
            return true;
        }

        /// <summary>P01-P12 are the prologue and are always T1 (GDD 5.3).</summary>
        public static CutsceneTier TierForId(string candidate)
        {
            if (string.IsNullOrEmpty(candidate)) return CutsceneTier.T1;
            if (candidate.StartsWith("P", StringComparison.Ordinal)) return CutsceneTier.T1;
            if (candidate.StartsWith("TH", StringComparison.Ordinal)) return CutsceneTier.T2;
            if (candidate.StartsWith("D", StringComparison.Ordinal)) return CutsceneTier.T3;
            if (candidate.StartsWith("R", StringComparison.Ordinal)) return CutsceneTier.T3;
            if (candidate.StartsWith("Q", StringComparison.Ordinal)) return CutsceneTier.T2;
            if (candidate.StartsWith("K", StringComparison.Ordinal)) return CutsceneTier.T2;
            if (candidate.StartsWith("V", StringComparison.Ordinal)) return CutsceneTier.T2;
            if (candidate.StartsWith("E", StringComparison.Ordinal)) return CutsceneTier.T1;
            return CutsceneTier.T1;
        }
    }
}
