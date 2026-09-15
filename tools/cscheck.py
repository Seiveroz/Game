#!/usr/bin/env python3
"""
cscheck.py — syntax check every C# file in the Unity project.

There is no C# compiler in this sandbox, and the game has to be *correct* the
first time it is opened in Unity, so this is the safety net: it parses each file
with tree-sitter (a real C# grammar) and reports anything that does not parse.

    python3 tools/cscheck.py                    # the whole project
    python3 tools/cscheck.py Assets/Scripts/AI  # one folder
    python3 tools/cscheck.py Assets/Scripts/AI/PlayerBrain.cs

Exit code 0 = every file parses, 1 = at least one problem.
Requires: pip install tree_sitter tree_sitter_c_sharp
"""
import sys
import pathlib

try:
    from tree_sitter import Language, Parser
    import tree_sitter_c_sharp
except ImportError:
    # never report success when the checker could not run: exit code 2 means
    # "could not check", which is different from "checked, all good".
    print("cscheck: cannot check anything, the parser is missing.  Install it with:\n"
          "    pip install --break-system-packages tree_sitter tree_sitter_c_sharp")
    sys.exit(2)

LANG = Language(tree_sitter_c_sharp.language())
PARSER = Parser(LANG)

ROOT = pathlib.Path(__file__).resolve().parent.parent
TARGETS = sys.argv[1:] or ["Assets"]


def files():
    for t in TARGETS:
        p = (ROOT / t) if not pathlib.Path(t).is_absolute() else pathlib.Path(t)
        if p.is_file() and p.suffix == ".cs":
            yield p
        elif p.is_dir():
            yield from sorted(p.rglob("*.cs"))


def first_error(node):
    """Deepest ERROR / MISSING node, if any."""
    best = None
    stack = [node]
    while stack:
        n = stack.pop()
        if n.type == "ERROR" or n.is_missing:
            if best is None or n.start_byte < best.start_byte:
                best = n
        stack.extend(n.children)
    return best


def main():
    bad = 0
    total = 0
    for f in files():
        total += 1
        src = f.read_bytes()
        tree = PARSER.parse(src)
        err = first_error(tree.root_node)
        if err is None:
            continue
        bad += 1
        line = src[:err.start_byte].count(b"\n") + 1
        snippet = src[err.start_byte:err.end_byte][:70]
        print(f"{f.relative_to(ROOT)}")
        print(f"   line {line}:{err.start_point[1] + 1}  {err.type} -> {snippet!r}")
    print(f"\nchecked {total} files, {bad} with problems")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
