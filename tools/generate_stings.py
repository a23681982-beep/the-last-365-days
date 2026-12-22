#!/usr/bin/env python3
"""Generate D (discovery) and R (reward) sting scenes from the day plan's beats column.

These are 3-10 second T3 beats with no dialogue and no branching: a push-in, a caption, a flag,
sometimes an item. Hand-authoring 400 of them is waste; generating them from the plan keeps the
plan as the single source of truth.

Rules:
- Never overwrite a hand-authored scene. A file without the GENERATED marker is left alone.
- Every generated file goes through the same parser and verify step as hand-written ones.
- A beat that reads like a note to the team (not prose for a player) is still generated, but it
  is listed in docs/sting-review.md so a writer can fix the caption rather than ship it.
"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLAN = os.path.join(ROOT, "Assets", "Resources", "Calendar", "day_plan.txt")
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "Cutscenes")
REVIEW = os.path.join(ROOT, "docs", "sting-review.md")
MARKER = "# GENERATED from the day plan"

NOTE_MARKERS = [
    "reward:", "journal", "todo", "tbd", "(see", "learns", "teaches", "lesson",
    "tutorial", "unlock", "player", "should", "first ", "ledger #",
    "defend or flee", "share rations or refuse", "or refuse", "carry him",
    "trade, steal", "or put him down", "learns ", "lesson ",
]

THIRD_PERSON_VERBS = {
    "wakes", "walks", "searches", "crosses", "meets", "finds", "repairs", "cooks",
    "climbs", "hears", "leaves", "trades", "fishes", "crawls", "hides", "holds",
    "draws", "writes", "reads", "digs", "builds", "drives", "rides", "runs",
    "escapes", "fights", "waits", "listens", "takes", "opens", "closes", "checks",
    "moves", "follows", "reaches", "returns", "spends", "loses", "sits", "stands",
    "watches", "calls", "answers", "signals", "buries", "marks", "counts", "tracks",
    "starts", "ends", "sees", "shows", "tells", "asks", "gives", "gets", "puts",
    "keeps", "tries", "turns", "sets", "cuts", "makes", "says", "works",
}


def slug(text, limit=4):
    cleaned = text.replace("'s", " ").replace("\u2019s", " ")
    words = re.findall(r"[a-z0-9]+", cleaned.lower())
    return "_".join(words[:limit]) if words else ""


def first_sentence(beat, limit=110):
    text = beat.strip()
    match = re.match(r"(.+?[.!?])(\s|$)", text)
    if match:
        text = match.group(1)
    text = text.rstrip(".")
    if len(text) > limit:
        cut = text[:limit].rsplit(" ", 1)[0]
        text = cut.rstrip(",;:") + "..."
    return text


def needs_review(beat):
    lowered = beat.lower()
    for marker in NOTE_MARKERS:
        if marker in lowered:
            return "designer note phrasing: " + marker
    first = re.findall(r"[A-Za-z']+", beat)
    if first and first[0].lower() in THIRD_PERSON_VERBS:
        return "opens with stage direction: " + first[0]
    if len(beat) > 190:
        return "long summary rather than a caption"
    return None


def reward_item(beat):
    lowered = beat.lower()
    index = lowered.find("reward:")
    if index < 0:
        return ""
    tail = beat[index + len("reward:"):].strip()
    tail = re.split(r"[.;]", tail)[0]
    return slug(tail, 3)


def reward_caption(beat):
    """A reward sting reads best as what was found, not as what the player did."""
    lowered = beat.lower()
    index = lowered.find("reward:")
    if index < 0:
        return ""
    tail = beat[index + len("reward:"):].strip()
    tail = re.split(r"[.;]", tail)[0].strip()
    if not tail:
        return ""
    return "Found: " + tail


def sting_body(cutscene_id, day, kind, caption, item):
    lines = []
    lines.append(MARKER + " (day %d). Edit freely; delete the marker line to protect the file." % day)
    lines.append("")
    lines.append("id: " + cutscene_id)
    lines.append("tier: T3")
    lines.append("title: " + cutscene_id + "_" + ("Discovery" if kind == "D" else "Reward"))
    lines.append("trigger: day %d" % day)
    lines.append("runtime: 6")
    lines.append("interactive: none")
    lines.append("skippable: true")
    lines.append("autoresolve: true")
    lines.append("camera: %s" % ("discovery_push_in" if kind == "D" else "reward_inspect"))
    lines.append("audio: %s" % ("sting_low" if kind == "D" else "sting_warm"))
    lines.append("sets: %s_day_%03d" % ("discovered" if kind == "D" else "rewarded", day))
    lines.append("")
    lines.append("fade 0.3 clear")
    lines.append("title " + caption.replace("|", "/"))
    lines.append("wait 3.0")
    if item:
        lines.append("item " + item)
    lines.append("flag %s_day_%03d" % ("discovered" if kind == "D" else "rewarded", day))
    lines.append("fade 0.4 black")
    return "\n".join(lines) + "\n"


def main():
    force = "--force" in sys.argv
    if not os.path.isfile(PLAN):
        print("day plan missing: " + PLAN)
        return 1

    rows = []
    with open(PLAN, encoding="utf-8") as handle:
        for line in handle:
            line = line.strip()
            if not line or line.startswith("#"):
                continue
            cells = [c.strip() for c in line.split("|")]
            if len(cells) < 7:
                continue
            rows.append(cells)

    generated = 0
    skipped_existing = 0
    review = []

    for cells in rows:
        day = int(cells[0])
        cutscenes = [c for c in cells[5].split(",") if c]
        beat = cells[6]
        caption = first_sentence(beat)
        reason = needs_review(beat)

        for cutscene_id in cutscenes:
            kind = cutscene_id[:1]
            if kind not in ("D", "R"):
                continue
            if not cutscene_id[1:].isdigit():
                continue

            path = os.path.join(OUT_DIR, cutscene_id + ".txt")
            if os.path.isfile(path):
                existing = open(path, encoding="utf-8").read(200)
                if not existing.startswith(MARKER) or not force:
                    skipped_existing += 1
                    continue

            item = reward_item(beat) if kind == "R" else ""
            if kind == "R":
                reward = reward_caption(beat)
                if reward:
                    caption_for_file = reward
                else:
                    caption_for_file = caption
            else:
                caption_for_file = caption
            with open(path, "w", encoding="utf-8") as handle:
                handle.write(sting_body(cutscene_id, day, kind, caption_for_file, item))
            generated += 1

            if reason:
                review.append((cutscene_id, day, reason, caption))

    with open(REVIEW, "w", encoding="utf-8") as handle:
        handle.write("# Sting captions to review\n\n")
        handle.write("Generated from the day plan's beats column by `tools/generate_stings.py`.\n")
        handle.write("Each line is a caption a player would actually read, where the source beat\n")
        handle.write("reads like a note to the team. Fix the caption in the generated file, or fix\n")
        handle.write("the beat in the day plan and regenerate.\n\n")
        handle.write("Flagged: %d\n\n" % len(review))
        handle.write("| Scene | Day | Why | Caption as generated |\n|---|---|---|---|\n")
        for cutscene_id, day, reason, caption in review:
            handle.write("| %s | %d | %s | %s |\n" % (cutscene_id, day, reason, caption.replace("|", "/")))

    print("generated: %d, left alone (existing or hand-authored): %d, flagged for review: %d"
          % (generated, skipped_existing, len(review)))
    print("review list: docs/sting-review.md")
    return 0


if __name__ == "__main__":
    sys.exit(main())
