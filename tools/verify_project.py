#!/usr/bin/env python3
"""Static checks for the Unity project. Runs on a plain runner with no Unity install.

Fails loudly when something in the repo would make the CI build fail late and
expensively: a manifest the editor cannot resolve, a build method that does not
exist, editor-only code leaking into runtime assemblies, a Unity version that
disagrees with the workflow, or a workflow that slid back onto the broken .ulf
licensing route.
"""
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
errors = []
notes = []


def fail(message):
    errors.append(message)


def read(path):
    with open(os.path.join(ROOT, path), "r", encoding="utf-8") as handle:
        return handle.read()


def require(path):
    if not os.path.isfile(os.path.join(ROOT, path)):
        fail("missing file: " + path)
        return None
    return read(path)


# ---- Unity version ------------------------------------------------------------
version_text = require("ProjectSettings/ProjectVersion.txt")
version = None
if version_text:
    match = re.search(r"^m_EditorVersion:\s*(\S+)\s*$", version_text, re.MULTILINE)
    if not match:
        fail("ProjectSettings/ProjectVersion.txt has no m_EditorVersion line")
    else:
        version = match.group(1)

workflow_path = ".github/workflows/unity-build.yml"
workflow = require(workflow_path)
if workflow and version:
    declared = re.search(r"UNITY_VERSION:\s*(\S+)", workflow)
    if not declared:
        fail("workflow has no UNITY_VERSION pin")
    elif declared.group(1) != version:
        fail("workflow UNITY_VERSION %s != ProjectVersion.txt %s" % (declared.group(1), version))
    image = re.search(r"UNITY_IMAGE:\s*(\S+)", workflow)
    if not image:
        fail("workflow has no UNITY_IMAGE pin")
    elif version not in image.group(1):
        fail("UNITY_IMAGE %s does not match Unity version %s" % (image.group(1), version))

# ---- licensing route ----------------------------------------------------------
if workflow:
    # The email and password route was tried on the runner and Unity refused it
    # ("Unity rejected the account credentials, or wants a second factor"), so the
    # licence file is the route that has to be there. A workflow with no licence
    # source at all cannot activate a seat and is a real failure.
    if not re.search(r"secrets\.UNITY_LICENSE", workflow):
        fail("workflow does not pass UNITY_LICENSE: a Personal seat will not activate "
             "from the runner without the licence file")

# ---- package manifest ---------------------------------------------------------
manifest_text = require("Packages/manifest.json")
if manifest_text:
    try:
        manifest = json.loads(manifest_text)
    except ValueError as error:
        fail("Packages/manifest.json is not valid JSON: %s" % error)
        manifest = None
    if manifest is not None:
        dependencies = manifest.get("dependencies", {})
        required_modules = [
            "com.unity.modules.physics",
            "com.unity.modules.imgui",
            "com.unity.modules.jsonserialize",
        ]
        for module in required_modules:
            if module not in dependencies:
                fail("Packages/manifest.json is missing " + module)
        for name, value in dependencies.items():
            if not isinstance(value, str) or not value:
                fail("package %s has an empty version" % name)

# ---- build method -------------------------------------------------------------
if workflow:
    methods = re.findall(r"buildMethod:\s*(\S+)", workflow)
    if not methods:
        fail("workflow declares no buildMethod")
    for method in methods:
        parts = method.split(".")
        if len(parts) < 4:
            fail("buildMethod %s is not Namespace.Class.Method" % method)
            continue
        method_name = parts[-1]
        class_name = parts[-2]
        namespace = ".".join(parts[:-2])
        found = False
        for directory, _, files in os.walk(os.path.join(ROOT, "Assets")):
            if os.sep + "Editor" not in directory + os.sep:
                continue
            for name in files:
                if not name.endswith(".cs"):
                    continue
                body = open(os.path.join(directory, name), encoding="utf-8").read()
                if ("namespace " + namespace) in body and ("class " + class_name) in body:
                    if ("public static void " + method_name) in body:
                        found = True
        if not found:
            fail("buildMethod %s not found under Assets/Editor" % method)

# ---- runtime code must not reference the editor -------------------------------
runtime_files = []
for directory, _, files in os.walk(os.path.join(ROOT, "Assets")):
    if os.sep + "Editor" in directory + os.sep:
        continue
    for name in files:
        if name.endswith(".cs"):
            runtime_files.append(os.path.join(directory, name))

if not runtime_files:
    fail("no runtime scripts found under Assets/")

for path in runtime_files:
    body = open(path, encoding="utf-8").read()
    relative = os.path.relpath(path, ROOT)
    if re.search(r"\busing\s+UnityEditor\b", body) or re.search(r"\bUnityEditor\.", body):
        fail("%s references UnityEditor, which does not exist in a player build" % relative)
    if "#if UNITY_EDITOR" in body:
        notes.append("%s uses #if UNITY_EDITOR (allowed, just noting it)" % relative)

# ---- very cheap syntax sanity ------------------------------------------------
for path in runtime_files + [
    os.path.join(ROOT, "Assets", "Editor", "BuildScript.cs"),
]:
    body = open(path, encoding="utf-8").read()
    relative = os.path.relpath(path, ROOT)
    if body.count("{") != body.count("}"):
        fail("%s has unbalanced braces (%d vs %d)" %
             (relative, body.count("{"), body.count("}")))
    if body.count("(") != body.count(")"):
        fail("%s has unbalanced parentheses" % relative)

shader = require("Assets/Resources/TL365Kit.shader")
if shader:
    if "Shader \"TL365/Kit\"" not in shader:
        fail("Assets/Resources/TL365Kit.shader does not declare Shader \"TL365/Kit\"")
    if "CGPROGRAM" not in shader or "ENDCG" not in shader:
        fail("Assets/Resources/TL365Kit.shader is missing its CGPROGRAM block")
elif shader is None:
    fail("the custom shader must live in Assets/Resources so it ships in the player")

# ---- cutscene data ------------------------------------------------------------
import subprocess

cutscene_check = os.path.join(ROOT, "tools", "verify_cutscenes.py")
if os.path.isfile(cutscene_check):
    result = subprocess.run([sys.executable, cutscene_check], capture_output=True, text=True)
    for line in result.stdout.strip().splitlines():
        print("  " + line)
    if result.returncode != 0:
        fail("cutscene files failed validation (see above)")

day_plan_check = os.path.join(ROOT, "tools", "verify_day_plan.py")
if os.path.isfile(day_plan_check):
    result = subprocess.run([sys.executable, day_plan_check], capture_output=True, text=True)
    for line in result.stdout.strip().splitlines():
        print("  " + line)
    if result.returncode != 0:
        fail("the day plan failed validation (see above)")

# ---- report ------------------------------------------------------------------
print("Unity version pin : %s" % (version or "unknown"))
print("Runtime scripts   : %d" % len(runtime_files))
for note in notes:
    print("note: " + note)

if errors:
    print("\nFAILED - the build would break on these:")
    for error in errors:
        print("  - " + error)
    sys.exit(1)

print("\nOK - project layout is consistent with the CI workflow")
