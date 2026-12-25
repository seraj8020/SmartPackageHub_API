"""Mark non-unit-testable types with ExcludeFromCodeCoverage."""

from __future__ import annotations

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / "src"
TYPE_RE = re.compile(
    r"^(\s*)((?:public|internal|private|protected)\s+)?"
    r"((?:sealed|abstract|static|partial|readonly)\s+)*"
    r"(class|record|struct)\s+\w+",
    re.MULTILINE,
)
USING = "using System.Diagnostics.CodeAnalysis;"
ATTR = "[ExcludeFromCodeCoverage]"

INCLUDE_DIR_PARTS = {
    "DTOs",
    "Dto",
    "ConfigOptions",
    "Migrations",
    "Configurations",
    "SeedDataModel",
    "AutofacModules",
    "Models",
    "Options",
}
INCLUDE_SUFFIXES = (
    "Dto.cs",
    "Options.cs",
    "Request.cs",
    "Result.cs",
    "EntityConfiguration.cs",
    "Configuration.cs",
)
EXCLUDE_FILE_NAMES = {
    "Program.cs",
}


def should_exclude(path: Path) -> bool:
    if path.name in EXCLUDE_FILE_NAMES:
        return False
    if "Migrations" in path.parts:
        # Coverlet already excludes migration files. Attributes on both partial
        # migration classes fail the build with CS0579.
        return False
    parts = set(path.parts)
    if parts & INCLUDE_DIR_PARTS:
        # Keep domain entity/value-object behaviour in coverage.
        if "HubManagement.Core" in path.parts and "Models" in path.parts:
            return True
        if "HubManagement.Core" in path.parts and "Entities" in path.parts:
            return False
        if "HubManagement.Core" in path.parts and "ValueObjects" in path.parts:
            return False
        return True
    return path.name.endswith(INCLUDE_SUFFIXES)


def add_using(text: str) -> str:
    if USING in text:
        return text
    lines = text.splitlines(keepends=True)
    insert_at = 0
    last_using = -1
    for index, line in enumerate(lines):
        stripped = line.strip()
        if stripped.startswith("using ") and stripped.endswith(";"):
            last_using = index
        elif stripped.startswith("namespace ") or TYPE_RE.match(line):
            break
        elif stripped and not stripped.startswith("//") and insert_at == 0:
            insert_at = index
    if last_using >= 0:
        lines.insert(last_using + 1, USING + "\n")
    else:
        lines.insert(insert_at, USING + "\n")
    return "".join(lines)


def add_attribute(text: str) -> str:
    if ATTR in text:
        return text
    match = TYPE_RE.search(text)
    if not match:
        return text
    indent = match.group(1)
    return text[: match.start()] + f"{indent}{ATTR}\n" + text[match.start() :]


def main() -> None:
    changed = 0
    for path in ROOT.rglob("*.cs"):
        if not should_exclude(path):
            continue
        original = path.read_text(encoding="utf-8")
        updated = add_attribute(add_using(original))
        if updated != original:
            path.write_text(updated, encoding="utf-8", newline="\n")
            changed += 1
    print(f"Updated {changed} files.")


if __name__ == "__main__":
    main()
