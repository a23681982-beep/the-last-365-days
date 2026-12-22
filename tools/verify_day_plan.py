#!/usr/bin/env python3
"""Validate the 365-day plan against the numbers the GDD states, without Unity.

Appendix C of the GDD publishes the totals the day table must produce. This checks the data
file still produces them, so an edit to a day cannot quietly break the campaign maths.
"""
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLAN = os.path.join(ROOT, "Assets", "Resources", "Calendar", "day_plan.txt")

TOTAL_DAYS = 365
TOTAL_MINUTES = 1620
TYPE_COUNTS = {"C": 88, "H": 34, "R": 149, "S": 94}
TYPE_MINUTES = {"C": 264, "H": 170, "R": 596, "S": 590}
TYPE_LENGTH = {"C": (3, 3), "R": (4, 4), "H": (5, 5), "S": (6, 7)}
CHAPTER_MINUTES = [20, 51, 94, 117, 152, 164, 169, 58, 205, 221, 234, 135]
CHAPTER_RANGES = [(1, 3), (4, 14), (15, 35), (36, 60), (61, 95), (96, 130),
                  (131, 170), (171, 185), (186, 230), (231, 280), (281, 335), (336, 365)]

errors = []

if not os.path.isfile(PLAN):
    print("day plan missing: " + PLAN)
    sys.exit(1)

rows = []
with open(PLAN, encoding="utf-8") as handle:
    for number, line in enumerate(handle, start=1):
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        cells = [c.strip() for c in line.split("|")]
        if len(cells) < 7:
            errors.append("line %d: expected 7 fields, found %d" % (number, len(cells)))
            continue
        try:
            rows.append({
                "day": int(cells[0]),
                "type": cells[2].upper(),
                "minutes": int(cells[3]),
                "threat": float(cells[4]),
                "cutscenes": [c for c in cells[5].split(",") if c],
            })
        except ValueError:
            errors.append("line %d: day, minutes or threat is not a number" % number)

if len(rows) != TOTAL_DAYS:
    errors.append("expected %d days, found %d" % (TOTAL_DAYS, len(rows)))

for index, row in enumerate(rows, start=1):
    if row["day"] != index:
        errors.append("day %d appears at position %d" % (row["day"], index))
        break

total_minutes = sum(r["minutes"] for r in rows)
if total_minutes != TOTAL_MINUTES:
    errors.append("total minutes is %d, the GDD says %d" % (total_minutes, TOTAL_MINUTES))

for letter, expected in TYPE_COUNTS.items():
    actual = sum(1 for r in rows if r["type"] == letter)
    if actual != expected:
        errors.append("type %s count is %d, the GDD says %d" % (letter, actual, expected))

for letter, expected in TYPE_MINUTES.items():
    actual = sum(r["minutes"] for r in rows if r["type"] == letter)
    if actual != expected:
        errors.append("type %s minutes total %d, the GDD says %d" % (letter, actual, expected))

for row in rows:
    low, high = TYPE_LENGTH.get(row["type"], (0, 99))
    if not low <= row["minutes"] <= high:
        errors.append("day %d: %s day is %d minutes, allowed %d-%d"
                      % (row["day"], row["type"], row["minutes"], low, high))

for number, (first, last) in enumerate(CHAPTER_RANGES):
    actual = sum(r["minutes"] for r in rows if first <= r["day"] <= last)
    expected = CHAPTER_MINUTES[number]
    if actual != expected:
        errors.append("chapter %d (days %d-%d): %d minutes, the GDD says %d"
                      % (number + 1, first, last, actual, expected))

for index in range(1, len(rows)):
    if rows[index]["type"] == "H" and rows[index - 1]["type"] == "H":
        errors.append("day %d: two Hardship days in a row" % rows[index]["day"])

for index, row in enumerate(rows):
    if row["type"] != "H":
        continue
    window = rows[index + 1:index + 4]
    if not any(r["type"] == "C" for r in window):
        errors.append("day %d: Hardship day has no Calm day within three days after it" % row["day"])

for number, (first, last) in enumerate(CHAPTER_RANGES[1:], start=2):
    days = [r for r in rows if first <= r["day"] <= last]
    calm = sum(1 for r in days if r["type"] == "C")
    if days and calm / len(days) < 0.1:
        errors.append("chapter %d: only %d percent Calm days, minimum is 10"
                      % (number, round(100 * calm / len(days))))

cutscene_dir = os.path.join(ROOT, "Assets", "Resources", "Cutscenes")
authored = set()
if os.path.isdir(cutscene_dir):
    for name in os.listdir(cutscene_dir):
        if not name.endswith(".txt"):
            continue
        for line in open(os.path.join(cutscene_dir, name), encoding="utf-8"):
            if line.lower().startswith("id:"):
                authored.add(line.split(":", 1)[1].strip())
                break

referenced = set()
for row in rows:
    referenced.update(row["cutscenes"])
missing = sorted(referenced - authored)

print("days: %d, minutes: %d" % (len(rows), total_minutes))
print("cutscenes referenced: %d, authored: %d, still to write: %d"
      % (len(referenced), len(authored), len(missing)))

if errors:
    print("\nDAY PLAN VALIDATION FAILED")
    for error in errors:
        print("  - " + error)
    sys.exit(1)

print("day plan validation OK")
