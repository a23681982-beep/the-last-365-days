#!/usr/bin/env python3
"""Prove a Unity build actually produced a runnable player.

The build action can exit 0 in odd cases (and a custom build method is only
trusted to exit non-zero if it says so), so this check reads what the build
left behind instead of trusting the exit code.
"""
import json
import os
import sys

target = sys.argv[1] if len(sys.argv) > 1 else "build/WebGL"
errors = []

if not os.path.isdir(target):
    errors.append("build output directory %s does not exist" % target)
else:
    report_path = os.path.join(target, "build-report.json")
    if not os.path.isfile(report_path):
        # The action may hand the build method a slightly different output path;
        # find where the player actually landed instead of failing on a path guess.
        for directory, _, files in os.walk("build"):
            if "build-report.json" in files:
                target = directory
                report_path = os.path.join(directory, "build-report.json")
                print("note: found the build in %s" % directory)
                break
    if not os.path.isfile(report_path):
        errors.append("%s has no build-report.json - the build method never ran" % target)
    else:
        with open(report_path, encoding="utf-8") as handle:
            report = json.load(handle)
        print("build report: %s" % json.dumps(report, indent=2))
        if report.get("result") != "Succeeded":
            errors.append("build result was %s" % report.get("result"))
        if report.get("totalErrors"):
            errors.append("Unity reported %s compile/build errors - the project does not compile"
                          % report.get("totalErrors"))

    if not os.path.isfile(os.path.join(target, "BUILD_OK.txt")):
        errors.append("%s/BUILD_OK.txt is missing" % target)

    if "WebGL" in target:
        if not os.path.isfile(os.path.join(target, "index.html")):
            errors.append("%s/index.html is missing - no playable web player" % target)
        build_dir = os.path.join(target, "Build")
        has_payload = False
        if os.path.isdir(build_dir):
            for name in os.listdir(build_dir):
                if name.endswith(".wasm") or name.endswith(".data") or name.endswith(".unityweb"):
                    has_payload = True
        if not has_payload:
            errors.append("%s/Build has no wasm/data payload" % target)

if errors:
    print("\nBUILD CHECK FAILED")
    for error in errors:
        print("  - " + error)
    print("\nThe project did not produce a runnable player. Do not ship this build.")
    sys.exit(1)

print("\nBUILD CHECK PASSED - runnable player present in " + target)
