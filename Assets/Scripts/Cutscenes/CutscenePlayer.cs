using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TheLast365Days.Cutscenes
{
    /// <summary>
    /// Plays a CutsceneDef. Skipping is always allowed for skippable scenes and never loses state:
    /// flags, items and journal lines still apply, which is GDD 5.1 rule 2.
    ///
    /// Rendering here is deliberately plain IMGUI so it compiles and runs on any target with no
    /// font assets, no Timeline package and no Cinemachine. The T1 production layer replaces the
    /// drawing, not the data or the state rules.
    /// </summary>
    public class CutscenePlayer : MonoBehaviour
    {
        public static CutscenePlayer Instance { get; private set; }

        public bool IsPlaying { get { return running; } }
        public string LastCue { get { return lastCue; } }

        CutsceneDef current;
        bool running;
        bool skipRequested;
        bool waitingForChoice;
        int chosenOption = -1;
        Action completed;
        string lastCue = "";

        string speaker = "";
        string line = "";
        bool showLine;

        float fadeAlpha;
        Color fadeColor = Color.black;

        string titleText = "";
        bool showTitle;
        CutsceneStep activeChoice;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public bool Play(CutsceneDef def, Action onComplete)
        {
            if (running || def == null) return false;
            StartCoroutine(Run(def, onComplete));
            return true;
        }

        public void Skip()
        {
            if (!running || current == null) return;
            if (!current.skippable) return;
            skipRequested = true;
        }

        public void Choose(int optionIndex)
        {
            if (!waitingForChoice) return;
            chosenOption = optionIndex;
            waitingForChoice = false;
        }

        IEnumerator Run(CutsceneDef def, Action onComplete)
        {
            running = true;
            current = def;
            completed = onComplete;
            skipRequested = false;

            int index = 0;
            for (; index < def.steps.Count; index++)
            {
                // FIXES 3: skipping must not lose a Ledger decision, so a Choice step always
                // runs even when the player has asked to skip the rest.
                if (skipRequested && def.steps[index].kind == CutsceneStepKind.Choice) skipRequested = false;
                if (skipRequested) break;
                yield return Execute(def.steps[index]);
            }

            if (skipRequested)
            {
                ApplyRemainingState(def, index);
            }

            ApplyDefinitionEffects(def);

            showLine = false;
            showTitle = false;
            fadeAlpha = 0f;
            waitingForChoice = false;
            running = false;
            current = null;

            if (completed != null)
            {
                Action callback = completed;
                completed = null;
                callback();
            }
        }

        IEnumerator Execute(CutsceneStep step)
        {
            switch (step.kind)
            {
                case CutsceneStepKind.Say:
                {
                    speaker = step.speaker;
                    line = step.text;
                    showLine = true;
                    float hold = step.duration > 0f ? step.duration : EstimateSeconds(step.text);
                    yield return WaitOrSkip(hold);
                    showLine = false;
                    break;
                }
                case CutsceneStepKind.Wait:
                    yield return WaitOrSkip(step.duration);
                    break;
                case CutsceneStepKind.Fade:
                {
                    float target = step.asset == "clear" ? 0f : 1f;
                    float from = fadeAlpha;
                    float elapsed = 0f;
                    while (elapsed < step.duration && !skipRequested)
                    {
                        elapsed += Time.deltaTime;
                        fadeAlpha = Mathf.Lerp(from, target, step.duration <= 0f ? 1f : elapsed / step.duration);
                        yield return null;
                    }
                    fadeAlpha = target;
                    break;
                }
                case CutsceneStepKind.Cut:
                    showLine = false;
                    showTitle = false;
                    break;
                case CutsceneStepKind.Camera:
                    lastCue = "camera:" + step.asset;
                    break;
                case CutsceneStepKind.Sound:
                    lastCue = "sound:" + step.asset;
                    break;
                case CutsceneStepKind.Flag:
                    GameFlags.Set(step.asset);
                    break;
                case CutsceneStepKind.Item:
                    Inventory.Add(step.asset);
                    break;
                case CutsceneStepKind.Journal:
                    Journal.Add(step.text);
                    break;
                case CutsceneStepKind.Title:
                    titleText = step.text;
                    showTitle = true;
                    yield return WaitOrSkip(2.5f);
                    showTitle = false;
                    break;
                case CutsceneStepKind.Choice:
                {
                    activeChoice = step;
                    chosenOption = -1;
                    waitingForChoice = true;
                    while (waitingForChoice && !skipRequested)
                    {
                        yield return null;
                    }
                    if (chosenOption >= 0 && chosenOption < step.options.Length)
                    {
                        string chosen = step.options[chosenOption];
                        int bar = chosen.IndexOf('|');
                        if (bar >= 0)
                        {
                            GameFlags.Set(chosen.Substring(bar + 1));
                        }
                    }
                    waitingForChoice = false;
                    activeChoice = null;
                    break;
                }
            }
        }

        IEnumerator WaitOrSkip(float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds && !skipRequested)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        /// <summary>Skipping must not lose state (GDD 5.1 rule 2): apply what the player skipped past.</summary>
        void ApplyRemainingState(CutsceneDef def, int fromIndex)
        {
            for (int i = fromIndex; i < def.steps.Count; i++)
            {
                CutsceneStep step = def.steps[i];
                if (step.kind == CutsceneStepKind.Flag) GameFlags.Set(step.asset);
                else if (step.kind == CutsceneStepKind.Item) Inventory.Add(step.asset);
                else if (step.kind == CutsceneStepKind.Journal) Journal.Add(step.text);
            }
        }

        void ApplyDefinitionEffects(CutsceneDef def)
        {
            if (def.setsFlags != null)
            {
                for (int i = 0; i < def.setsFlags.Length; i++) GameFlags.Set(def.setsFlags[i]);
            }
            if (def.awardsItems != null)
            {
                for (int i = 0; i < def.awardsItems.Length; i++) Inventory.Add(def.awardsItems[i]);
            }
            if (!string.IsNullOrEmpty(def.journalLine))
            {
                Journal.Add(def.journalLine);
            }
        }

        static float EstimateSeconds(string text)
        {
            if (string.IsNullOrEmpty(text)) return 1.2f;
            int words = text.Split(' ').Length;
            float seconds = words * 0.32f;
            if (seconds < 1.4f) seconds = 1.4f;
            if (seconds > 9f) seconds = 9f;
            return seconds;
        }

        void OnGUI()
        {
            float scale = Screen.height / 720f;
            if (scale < 1f) scale = 1f;

            if (fadeAlpha > 0.001f)
            {
                var previous = GUI.color;
                GUI.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, fadeAlpha);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = previous;
            }

            if (showTitle)
            {
                var title = new GUIStyle(GUI.skin.label);
                title.fontSize = Mathf.RoundToInt(44f * scale);
                title.alignment = TextAnchor.MiddleCenter;
                title.fontStyle = FontStyle.Bold;
                title.normal.textColor = Color.white;
                GUI.Label(new Rect(0f, Screen.height * 0.42f, Screen.width, 64f * scale), titleText, title);
            }

            if (showLine)
            {
                var box = new GUIStyle(GUI.skin.box);
                var text = new GUIStyle(GUI.skin.label);
                text.fontSize = Mathf.RoundToInt(21f * scale);
                text.alignment = TextAnchor.UpperLeft;
                text.wordWrap = true;
                text.normal.textColor = Color.white;

                float width = Screen.width * 0.8f;
                float height = 96f * scale;
                var rect = new Rect((Screen.width - width) * 0.5f, Screen.height - height - 40f * scale, width, height);
                GUI.Box(rect, "", box);

                var nameRect = new Rect(rect.x + 14f * scale, rect.y + 8f * scale, rect.width - 28f * scale, 22f * scale);
                var nameStyle = new GUIStyle(text);
                nameStyle.fontStyle = FontStyle.Bold;
                nameStyle.normal.textColor = new Color(0.93f, 0.82f, 0.5f);
                GUI.Label(nameRect, speaker.ToUpperInvariant(), nameStyle);

                var lineRect = new Rect(rect.x + 14f * scale, rect.y + 32f * scale, rect.width - 28f * scale, rect.height - 40f * scale);
                GUI.Label(lineRect, line, text);
            }

            if (waitingForChoice && activeChoice != null)
            {
                CutsceneStep step = activeChoice;
                if (step != null)
                {
                    float width = Screen.width * 0.6f;
                    float height = 56f * scale;
                    float top = Screen.height * 0.62f;

                    var prompt = new GUIStyle(GUI.skin.label);
                    prompt.fontSize = Mathf.RoundToInt(20f * scale);
                    prompt.alignment = TextAnchor.MiddleCenter;
                    prompt.normal.textColor = Color.white;
                    GUI.Label(new Rect(0f, top - 34f * scale, Screen.width, 30f * scale), step.text, prompt);

                    for (int i = 0; i < step.options.Length; i++)
                    {
                        string label = step.options[i];
                        int bar = label.IndexOf('|');
                        if (bar >= 0) label = label.Substring(0, bar);

                        var buttonRect = new Rect((Screen.width - width) * 0.5f, top + i * (height + 8f * scale), width, height);
                        if (GUI.Button(buttonRect, label))
                        {
                            Choose(i);
                        }
                    }
                }
            }

            if (running && current != null && current.skippable)
            {
                var skipStyle = new GUIStyle(GUI.skin.label);
                skipStyle.fontSize = Mathf.RoundToInt(14f * scale);
                skipStyle.alignment = TextAnchor.UpperRight;
                skipStyle.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
                GUI.Label(new Rect(Screen.width - 150f * scale, 12f * scale, 138f * scale, 22f * scale), "skip  [Esc]", skipStyle);

                if (Input.GetKeyDown(KeyCode.Escape)) Skip();
            }
        }

    }
}
