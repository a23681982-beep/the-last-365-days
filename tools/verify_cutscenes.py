#!/usr/bin/env python3
"""Validate every cutscene text file without Unity.

The cutscene format is plain text on purpose: a writer can add a scene and this check runs in
the ten-second verify job, long before a twenty-minute Unity build would tell us the same thing.
It mirrors CutsceneParser.cs; if the grammar changes, change both.
"""
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CUTSCENE_DIR = os.path.join(ROOT, "Assets", "Resources", "Cutscenes")

HEADER_KEYS = {
    "id", "tier", "title", "trigger", "runtime", "interactive", "failure",
    "skippable", "autoresolve", "handoff", "sets", "awards", "journal",
    "camera", "timeline", "audio", "replayable", "save",
}
STEP_VERBS = {
    "say", "wait", "fade", "cut", "camera", "sound", "flag", "item",
    "journal", "title", "choice", "option",
}
# GDD 5.3 fixes most tiers; S is T1 for the landmark scenes and T2 for the rest,
# and K is T2 unless a death is witnessed, so those accept a range.
TIER_PREFIX = {
    "TH": ("T2",), "P": ("T1",), "S": ("T1", "T2"), "A": ("T1",), "E": ("T1",),
    "Q": ("T2",), "D": ("T3",), "R": ("T3",), "K": ("T1", "T2"), "V": ("T2",),
}
REQUIRED = {"id", "tier", "title", "trigger"}

errors = []
checked = 0


def tier_for(cutscene_id):
    for prefix in ("TH", "P", "S", "A", "E", "Q", "D", "R", "K", "V"):
        if cutscene_id.startswith(prefix) and cutscene_id[len(prefix):].isdigit():
            return TIER_PREFIX[prefix]
    return None


def check_file(path):
    global checked
    checked += 1
    name = os.path.basename(path)
    header = {}
    steps = []
    choices_without_options = []
    current_choice = None

    with open(path, encoding="utf-8") as handle:
        lines = handle.read().splitlines()

    in_steps = False
    for number, raw in enumerate(lines, start=1):
        line = raw.strip()
        if not line or line.startswith("#"):
            continue

        if not in_steps:
            key, sep, value = line.partition(":")
            if sep and " " not in key.strip() and key.strip().lower() in HEADER_KEYS:
                header[key.strip().lower()] = value.strip()
                continue
            in_steps = True

        verb = line.split(" ", 1)[0].lower()
        if verb not in STEP_VERBS:
            errors.append("%s:%d: unknown step '%s'" % (name, number, verb))
            continue

        if verb == "option":
            if current_choice is None:
                errors.append("%s:%d: option without a choice above it" % (name, number))
                continue
            body = line[len("option"):].strip()
            if "->" not in body:
                errors.append("%s:%d: option needs 'label -> flag'" % (name, number))
                continue
            label, _, flag = body.partition("->")
            if not label.strip() or not flag.strip():
                errors.append("%s:%d: option has an empty label or flag" % (name, number))
            current_choice["options"] += 1
            continue

        if verb == "say":
            body = line[len("say"):].strip()
            if ":" not in body or not body.split(":", 1)[1].strip():
                errors.append("%s:%d: say needs 'speaker: text'" % (name, number))
            steps.append("say")
            current_choice = None
            continue

        if verb in ("wait", "fade"):
            parts = line.split()
            if len(parts) < 2:
                errors.append("%s:%d: %s needs a duration" % (name, number, verb))
            else:
                try:
                    float(parts[1])
                except ValueError:
                    errors.append("%s:%d: %s duration is not a number" % (name, number, verb))
            steps.append(verb)
            current_choice = None
            continue

        if verb == "choice":
            current_choice = {"line": number, "options": 0}
            choices_without_options.append(current_choice)
            steps.append(verb)
            continue

        steps.append(verb)
        current_choice = None

    for key in REQUIRED:
        if key not in header:
            errors.append("%s: missing '%s:' header" % (name, key))

    cutscene_id = header.get("id", "")
    if cutscene_id:
        allowed = tier_for(cutscene_id)
        if allowed is None:
            errors.append("%s: id '%s' does not follow the GDD 5.3 scheme" % (name, cutscene_id))
        elif header.get("tier") and header["tier"].upper() not in allowed:
            errors.append("%s: tier %s is not allowed for id %s (allowed: %s)"
                          % (name, header["tier"], cutscene_id, ", ".join(allowed)))

    if not steps:
        errors.append("%s: no steps" % name)

    for choice in choices_without_options:
        if choice["options"] == 0:
            errors.append("%s:%d: choice has no options" % (name, choice["line"]))


def main():
    if not os.path.isdir(CUTSCENE_DIR):
        print("no cutscene directory yet: " + CUTSCENE_DIR)
        return 0

    files = sorted(
        os.path.join(CUTSCENE_DIR, name)
        for name in os.listdir(CUTSCENE_DIR)
        if name.endswith(".txt")
    )
    if not files:
        print("no cutscene files yet")
        return 0

    seen = {}
    for path in files:
        with open(path, encoding="utf-8") as handle:
            for line in handle:
                if line.lower().startswith("id:"):
                    cutscene_id = line.split(":", 1)[1].strip()
                    if cutscene_id in seen:
                        errors.append("%s: duplicate id %s (also in %s)"
                                      % (os.path.basename(path), cutscene_id,
                                         os.path.basename(seen[cutscene_id])))
                    else:
                        seen[cutscene_id] = path
                    break
        check_file(path)

    print("cutscenes checked: %d" % checked)
    if errors:
        print("\nCUTSCENE VALIDATION FAILED")
        for error in errors:
            print("  - " + error)
        return 1
    print("cutscene validation OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
