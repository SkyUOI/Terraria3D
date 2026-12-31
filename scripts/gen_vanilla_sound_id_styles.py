#!/usr/bin/env python3
"""Generate ``src/audio/VanillaSoundIdStyles.cs`` from vanilla ``SoundID.cs``.

Extracts every ``LegacySoundStyle`` field (legacy 2D SFX fields and trackable
styles) with the exact volume, pitch variance, SoundType, variation count,
trackable path index range and max-instance count from vanilla 1.4.6.2.

Usage:
    python scripts/gen_vanilla_sound_id_styles.py
"""

from __future__ import annotations

import math
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOUND_ID_CS = ROOT / "vanilla-source/decompiled/Terraria/ID/SoundID.cs"
CATALOG_CS = ROOT / "src/audio/VanillaLegacySoundCatalog.cs"
OUTPUT_CS = ROOT / "src/audio/VanillaSoundIdStyles.cs"

_FIELD_RE = re.compile(r"public static readonly LegacySoundStyle (\w+)\s*=\s*([^;]+);")
_CREATE_RE = re.compile(r"CreateTrackable\(([^)]*)\)")
_LEGACY_RE = re.compile(r"new LegacySoundStyle\(([^)]*)\)")
_CHAIN_RE = re.compile(
    r"\.(WithVolume|WithPitchVariance|WithVolumePerceived|AsAmbient|AsSound|AsMusic)\(([^)]*)\)"
)


def _parse_float(raw: str) -> float:
    expr = raw.strip().replace("f", "").replace("F", "")
    expr = expr.replace("/", "/")
    return float(eval(expr, {"__builtins__": {}}, {}))


def _format_float(value: float) -> str:
    if abs(value - round(value)) < 1e-9:
        return f"{round(value)}f"
    text = f"{value:.7g}"
    if "e" in text or "E" in text:
        text = f"{value:.9f}".rstrip("0").rstrip(".")
    return text + "f"


def _apply_chain(base: dict[str, object], chain: str) -> dict[str, object]:
    info = dict(base)
    for method, raw_args in _CHAIN_RE.findall(chain):
        args = raw_args.strip()
        if method == "WithVolume":
            info["volume"] = _parse_float(args)
        elif method == "WithPitchVariance":
            info["pitch_variance"] = _parse_float(args)
        elif method == "WithVolumePerceived":
            # SoundStyle.WithVolumePerceived: Math.Pow(volume, 1.6609f)
            info["volume"] = math.pow(_parse_float(args), 1.6609)
        elif method == "AsAmbient":
            info["sound_type"] = "Ambient"
        elif method == "AsSound":
            info["sound_type"] = "Sound"
        elif method == "AsMusic":
            info["sound_type"] = "Music"
        else:  # pragma: no cover - exhaustive above
            raise ValueError(f"Unsupported LegacySoundStyle chain {method}")
    return info


def parse_fields() -> tuple[list[dict[str, object]], list[str]]:
    if not SOUND_ID_CS.exists():
        raise SystemExit(f"Vanilla source not found: {SOUND_ID_CS}")
    source = SOUND_ID_CS.read_text(encoding="utf-8-sig")
    raw_fields = _FIELD_RE.findall(source)
    if not raw_fields:
        raise SystemExit("No LegacySoundStyle fields found in SoundID.cs")

    expressions = {name: expr.strip() for name, expr in raw_fields}
    resolved: dict[str, dict[str, object]] = {}
    expanding: set[str] = set()
    trackable_paths: list[str] = []
    # Vanilla static field initializers run in textual declaration order, which
    # defines the flat trackable SoundID.TrackableLegacySoundCount path order.
    path_base_by_field: dict[str, tuple[int, int]] = {}
    path_count = 0
    for name, expr in raw_fields:
        create = _CREATE_RE.search(expr)
        if create is None:
            continue
        args = [part.strip() for part in create.group(1).split(",")]
        sound_name = args[0].strip().strip('"')
        idx = 1
        variations = 1
        if idx < len(args) and args[idx].isdigit():
            variations = int(args[idx])
            idx += 1
        idx += 1  # SoundType or SoundStyleDefaults argument (handled below)
        if idx < len(args) and args[idx].isdigit():
            idx += 1
        path_base_by_field[name] = (path_count, variations)
        if variations == 1:
            trackable_paths.append(sound_name)
        else:
            trackable_paths.extend(
                f"{sound_name}_{variation}" for variation in range(variations)
            )
        path_count += variations

    def resolve(name: str) -> dict[str, object]:
        if name in resolved:
            return resolved[name]
        if name in expanding:
            raise ValueError(f"Cyclic SoundID field reference: {name}")
        expr = expressions.get(name)
        if expr is None:
            raise ValueError(f"Unknown SoundID field reference: {name}")
        expanding.add(name)
        info: dict[str, object]
        create = _CREATE_RE.search(expr)
        legacy = _LEGACY_RE.search(expr)
        alias = re.match(r"^([A-Za-z_]\w*)(\..+)?$", expr)
        if create is not None:
            args = [part.strip() for part in create.group(1).split(",")]
            sound_name = args[0].strip().strip('"')
            idx = 1
            variations = 1
            if idx < len(args) and args[idx].isdigit():
                variations = int(args[idx])
                idx += 1
            volume = 1.0
            pitch_variance = 0.0
            sound_type = "Sound"
            max_instances = 0
            if idx < len(args) and args[idx] == "ItemDefaults":
                # SoundStyleDefaults ItemDefaults = (1f, 0.06f, Sound)
                volume = 1.0
                pitch_variance = 0.06
                idx += 1
            if idx < len(args) and args[idx].startswith("SoundType."):
                sound_type = args[idx].split(".", 1)[1]
                idx += 1
            if idx < len(args) and args[idx].isdigit():
                max_instances = int(args[idx])
                idx += 1
            if idx != len(args):
                raise ValueError(f"Unparsed CreateTrackable args in {name}: {args}")
            base_style, expected_variations = path_base_by_field[name]
            assert variations == expected_variations
            info = {
                "field": name,
                "sound": sound_name,
                "sound_id": 42,
                "base_style": base_style,
                "variations": variations,
                "volume": volume,
                "pitch_variance": pitch_variance,
                "sound_type": sound_type,
                "max_instances": max_instances,
            }
            chain_start = create.end()
        elif legacy is not None:
            args = [part.strip() for part in legacy.group(1).split(",")]
            sound_id = int(args[0])
            style = int(args[1])
            sound_type = "Sound"
            if len(args) >= 3:
                sound_type = args[2].split(".")[-1]
            info = {
                "field": name,
                "sound": "",
                "sound_id": sound_id,
                "base_style": style,
                "variations": 1,
                "volume": 1.0,
                "pitch_variance": 0.0,
                "sound_type": sound_type,
                "max_instances": 0,
            }
            chain_start = legacy.end()
        elif alias is not None:
            ref = alias.group(1)
            info = dict(resolve(ref))
            info["field"] = name
            chain_start = 0
            # Chain applies to the alias reference expression only.
            chain_match = re.match(r"^[A-Za-z_]\w*(.*)$", expr)
            chain_text = chain_match.group(1) if chain_match else ""
            result = _apply_chain(info, chain_text)
            result["field"] = name
            resolved[name] = result
            expanding.remove(name)
            return result
        else:
            raise ValueError(f"Unsupported SoundID expression for {name}: {expr}")
        chain = expr[chain_start:]
        info = _apply_chain(info, chain)
        info["field"] = name
        resolved[name] = info
        expanding.remove(name)
        return info

    fields: list[dict[str, object]] = []
    for name, _ in raw_fields:
        fields.append(resolve(name))
    return fields, trackable_paths


def validate_catalog_paths(trackable_paths: list[str]) -> None:
    if not CATALOG_CS.exists():
        return
    text = CATALOG_CS.read_text(encoding="utf-8")
    match = re.search(r"TrackableSounds\s*=\s*\[(.*?)\];", text, re.DOTALL)
    if not match:
        return
    catalog_paths = re.findall(r'"([^"]+)"', match.group(1))
    if catalog_paths != trackable_paths:
        for index, (expected, actual) in enumerate(zip(trackable_paths, catalog_paths)):
            if expected != actual:
                raise SystemExit(
                    "TrackableSounds order mismatch at "
                    f"{index}: SoundID.cs={expected!r}, catalog={actual!r}"
                )
        raise SystemExit(
            "TrackableSounds length mismatch: "
            f"SoundID.cs={len(trackable_paths)}, catalog={len(catalog_paths)}"
        )


def render(fields: list[dict[str, object]]) -> str:
    lines = [
        "using System;",
        "using System.Collections.Generic;",
        "",
        "namespace Terraria3D.audio;",
        "",
        "/// <summary>",
        "/// Generated from vanilla Terraria 1.4.6.2 <c>ID/SoundID.cs</c> by",
        "/// <c>scripts/gen_vanilla_sound_id_styles.py</c>. Captures each",
        "/// <c>LegacySoundStyle</c> field's legacy sound type/style, variation count,",
        "/// volume, pitch variance, SoundType and max tracked instances.",
        "/// </summary>",
        "public static class VanillaSoundIdStyles",
        "{",
        "    public readonly record struct Style(",
        "        string Field,",
        "        string SoundName,",
        "        int SoundId,",
        "        int BaseStyle,",
        "        int Variations,",
        "        float Volume,",
        "        float PitchVariance,",
        "        string SoundType,",
        "        int MaxInstances);",
        "",
        "    private static readonly Dictionary<string, Style> ByField = new(StringComparer.Ordinal)",
        "    {",
    ]
    for info in fields:
        lines.append(
            '        ["{field}"] = new("{field}", "{sound}", {sound_id}, {base_style}, '
            '{variations}, {volume}, {pitch}, "{stype}", {max_instances}),'.format(
                field=info["field"],
                sound=info["sound"],
                sound_id=info["sound_id"],
                base_style=info["base_style"],
                variations=info["variations"],
                volume=_format_float(float(info["volume"])),
                pitch=_format_float(float(info["pitch_variance"])),
                stype=info["sound_type"],
                max_instances=info["max_instances"],
            )
        )
    lines.extend(
        [
            "    };",
            "",
            "    private static readonly Dictionary<string, Style> UniqueTrackableBySoundName =",
            "        BuildUniqueTrackableBySoundName();",
            "",
            "    private static Dictionary<string, Style> BuildUniqueTrackableBySoundName()",
            "    {",
            "        var counts = new Dictionary<string, int>(StringComparer.Ordinal);",
            "        foreach (Style style in ByField.Values)",
            "        {",
            "            if (style.SoundId != 42 || string.IsNullOrEmpty(style.SoundName)) continue;",
            "            counts[style.SoundName] = counts.TryGetValue(style.SoundName, out int count)",
            "                ? count + 1 : 1;",
            "        }",
            "        var unique = new Dictionary<string, Style>(StringComparer.Ordinal);",
            "        foreach (Style style in ByField.Values)",
            "        {",
            "            if (style.SoundId != 42 || string.IsNullOrEmpty(style.SoundName)) continue;",
            "            if (counts[style.SoundName] == 1) unique[style.SoundName] = style;",
            "        }",
            "        return unique;",
            "    }",
            "",
            "    public static int Count => ByField.Count;",
            "",
            "    public static IReadOnlyDictionary<string, Style> All => ByField;",
            "",
            "    public static bool TryGet(string fieldName, out Style style) =>",
            "        ByField.TryGetValue(fieldName, out style);",
            "",
            "    public static bool TryFindTrackableBySoundName(string soundName, out Style style) =>",
            "        UniqueTrackableBySoundName.TryGetValue(soundName, out style);",
            "",
            "    public static Style Get(string fieldName) => ByField[fieldName];",
            "}",
            "",
        ]
    )
    return "\n".join(lines)


def main() -> int:
    fields, trackable_paths = parse_fields()
    validate_catalog_paths(trackable_paths)
    OUTPUT_CS.write_text(render(fields), encoding="utf-8")
    print(
        f"Wrote {OUTPUT_CS.relative_to(ROOT)}: {len(fields)} SoundID fields, "
        f"{len(trackable_paths)} trackable paths."
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
