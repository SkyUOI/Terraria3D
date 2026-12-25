"""Offline audit for literal item/UI sound references in C# source.

Scans ``src/**/*.cs`` for string literals passed to
``SoundManager.Play`` / ``SoundManager.PlayAt`` / ``LocalAssets.Sound`` and
verifies the matching ``resources/sounds/<name>.wav`` runtime asset exists.
String interpolation templates such as ``deerclops_scream_{...}`` are checked
for at least one matching imported file. This catches legacy unnormalized names
such as ``Item14`` (the vanilla file is ``Item_14.wav``) and sounds whose WAV
was never imported.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "src"
SOUNDS = ROOT / "resources" / "sounds"

CALL_PATTERN = re.compile(
    r"(?:SoundManager\.(?:Play|PlayAt)|LocalAssets\.Sound)\((?P<args>[^\n;]*)"
)
STRING_PATTERN = re.compile(r'"([^"]+)"')


def collect_references() -> dict[str, list[str]]:
    refs: dict[str, list[str]] = {}
    for path in sorted(SRC.rglob("*.cs")):
        text = path.read_text(encoding="utf-8", errors="ignore")
        for match in CALL_PATTERN.finditer(text):
            for name in STRING_PATTERN.findall(match.group("args")):
                if not name or "/" in name or "\\" in name:
                    continue
                name = name.removesuffix(".wav")
                refs.setdefault(name, []).append(str(path.relative_to(ROOT)))
    return refs


def has_sound(name: str, available: list[str]) -> bool:
    if "{" not in name and "}" not in name:
        return (SOUNDS / f"{name}.wav").exists()
    prefix = name[: name.index("{")]
    suffix = name[name.rindex("}") + 1 :]
    return any(stem.startswith(prefix) and stem.endswith(suffix) for stem in available)


def main() -> int:
    refs = collect_references()
    available = [path.stem for path in SOUNDS.glob("*.wav")]
    missing = {
        name: sorted(set(paths))
        for name, paths in refs.items()
        if not has_sound(name, available)
    }
    if missing:
        for name, paths in sorted(missing.items()):
            print(
                f"ERROR: missing resources/sounds/{name}.wav referenced by {', '.join(paths)}",
                file=sys.stderr,
            )
        print(
            f"Audio reference audit failed: {len(missing)} missing out of {len(refs)} sounds.",
            file=sys.stderr,
        )
        return 1
    print(
        f"Audio reference audit passed: {len(refs)} literal sound references all resolve."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
