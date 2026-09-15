#!/usr/bin/env python3
"""
tunecheck.py — every tuning value the code reads must exist in GameTuning.cs.

The game reads its numbers as `T.pass.maxDistance`, `M.sprintSpeed`, ...
If a field is renamed in Core/GameTuning.cs and one caller is forgotten, Unity
refuses to compile the project.  This script finds those before Unity does.

    python3 tools/tunecheck.py

How it works
    * GameTuning.cs is parsed: every `public class XTuning` inside GameTuning
      gives a group (`pass`, `shot`, ...) and the list of its public fields.
    * In the rest of the project we look for variables that are *typed* as a
      tuning class (GameTuning, PassTuning, MovementTuning...) and check what is
      read through them:
          GameTuning t;   t.pass.maxDistance      -> group 'pass', field 'maxDistance'
          MovementTuning M;   M.sprintSpeed       -> group 'move',  field 'sprintSpeed'
    * Anything that does not exist is reported with file and line.
    * Fields that exist but are never read are listed at the end; that list is
      informational – the tuning surface is deliberately a little ahead of the code.
"""
import re
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
TUNING = ROOT / "Assets/Scripts/Core/GameTuning.cs"


def parse_tuning():
    src = TUNING.read_text(encoding="utf-8")
    groups = {}
    for m in re.finditer(r"public\s+class\s+(\w+)", src):
        name = m.group(1)
        if name == "GameTuning":
            continue
        start = m.end()
        nxt = src.find("\n    public class", start)
        body = src[start: nxt if nxt > 0 else len(src)]
        fields = set()
        for f in re.finditer(r"public\s+(?:static\s+)?(?:readonly\s+)?[\w<>\[\],\.]+\s+([a-z]\w*)\s*(?:=|;|\{)", body):
            fields.add(f.group(1))
        groups[name] = fields
    # the property that exposes each group: `public PassTuning pass = new PassTuning();`
    props = {}
    for m in re.finditer(r"public\s+(\w+Tuning)\s+(\w+)\s*(?:=|;)", src):
        props[m.group(1)] = m.group(2)
    return groups, props


def main():
    groups, prop_of = parse_tuning()              # PassTuning -> {fields} / -> 'pass'

    problems, used = [], set()

    for f in sorted((ROOT / "Assets").rglob("*.cs")):
        if f == TUNING:
            continue
        text = f.read_text(encoding="utf-8")
        # 1. which local variables are tuning objects?
        gvars, gvarmap = set(), {}
        for m in re.finditer(r"\b(GameTuning|(\w+Tuning))\s+(\w+)\s*(?:=|;|,|\)|\{|\n)", text):
            vartype, _, var = m.groups()
            if vartype == "GameTuning":
                gvars.add(var)
            else:
                gvarmap[var] = vartype
        for m in re.finditer(r"GameTuning\.I", text):
            pass

        for ln, line in enumerate(text.splitlines(), 1):
            if line.strip().startswith("//"):
                continue
            # 2. GameTuning t;  t.<group>.<field>
            for m in re.finditer(r"\b(\w+)\.(\w+)\.(\w+)\b", line):
                obj, grp, fld = m.groups()
                if obj not in gvars:
                    continue
                cls = next((c for c, p in prop_of.items() if p == grp), None)
                if cls is None:
                    continue                      # not a tuning group: some other object
                used.add((cls, fld))
                if fld not in groups[cls]:
                    problems.append((f.relative_to(ROOT), ln, f"{grp}.{fld}", cls))
            # 3. PassTuning p;  p.<field>
            for m in re.finditer(r"\b(\w+)\.(\w+)\b", line):
                obj, fld = m.groups()
                cls = gvarmap.get(obj)
                if cls is None or obj in gvars:
                    continue
                used.add((cls, fld))
                if fld not in groups[cls]:
                    problems.append((f.relative_to(ROOT), ln, f"{prop_of[cls]}.{fld}", cls))

    print("MISMATCHES:")
    for path, ln, ref, cls in problems:
        print(f"  {path}:{ln}  {ref}  ->  {cls} has no field '{ref.split('.')[-1]}'")
    if not problems:
        print("  (none)")
    print(f"\ntotal mismatches: {len(problems)}")

    unused = [f"{prop_of[c]}.{fld}" for c, fields in sorted(groups.items())
              for fld in sorted(fields) if (c, fld) not in used]
    if unused:
        print(f"\ndeclared but not read by any file yet ({len(unused)}):")
        print("  " + ", ".join(unused))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
