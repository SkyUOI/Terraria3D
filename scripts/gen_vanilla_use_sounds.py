#!/usr/bin/env python3
"""Update ``useSound`` metadata in resources/data/vanilla/items.json from Item.cs.

Extracts the final ``Item.UseSound`` assignment for every vanilla item by
simulating ``Item.SetDefaultsN`` (and the helper methods it delegates to) using
the small statement interpreter shared with ``gen_vanilla_auto_reuse.py``.
SoundID fields are resolved through ``ID/SoundID.cs`` to the flat runtime asset
base name (``Item_<style>`` for ``LegacySoundStyle(2, style)`` or the
``CreateTrackable`` base name), plus ``useSoundVariants`` for variation pools.

Usage:
    python scripts/gen_vanilla_use_sounds.py
"""

from __future__ import annotations

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCRIPTS = Path(__file__).resolve().parent
if str(SCRIPTS) not in sys.path:
    sys.path.insert(0, str(SCRIPTS))

import gen_vanilla_auto_reuse as base

ITEM_CS = ROOT / "vanilla-source" / "decompiled" / "Terraria" / "Item.cs"
ITEM_ID_CS = ROOT / "vanilla-source" / "decompiled" / "Terraria" / "ID" / "ItemID.cs"
SOUND_ID_CS = ROOT / "vanilla-source" / "decompiled" / "Terraria" / "ID" / "SoundID.cs"
ITEMS_JSON = ROOT / "resources/data/vanilla/items.json"

_UNKNOWN = object()


def _parse_float_expr(raw: str, default: float) -> float:
    if not raw:
        return default
    cleaned = raw.strip().replace("f", "").replace("F", "")
    try:
        return float(eval(cleaned, {"__builtins__": {}}, {}))
    except (SyntaxError, TypeError, ValueError, ZeroDivisionError, NameError):
        return default


def parse_sound_id_assets() -> dict[str, tuple[str, int, float, float]]:
    """Map SoundID fields to (runtime sound base, variants, volume, pitch variance)."""
    source = SOUND_ID_CS.read_text(encoding="utf-8-sig")
    expressions: dict[str, str] = {}
    for match in re.finditer(
        r"public static readonly LegacySoundStyle (\w+)\s*=\s*([^;]+);",
        source,
    ):
        expressions[match.group(1)] = match.group(2)
    assets: dict[str, tuple[str, int, float, float]] = {}
    for _ in range(4):
        progressed = False
        for field, expr in expressions.items():
            if field in assets:
                continue
            volume = 1.0
            pitch_variance = 0.06 if "ItemDefaults" in expr else 0.0
            vol_match = re.search(r"\.WithVolume\(([^)]+)\)", expr)
            if vol_match:
                volume = _parse_float_expr(vol_match.group(1), 1.0)
            pv_match = re.search(r"\.WithPitchVariance\(([^)]+)\)", expr)
            if pv_match:
                pitch_variance = _parse_float_expr(pv_match.group(1), 0.0)
            legacy = re.search(r"new LegacySoundStyle\((\d+),\s*(\d+)", expr)
            if legacy:
                sound_type, style = int(legacy.group(1)), int(legacy.group(2))
                if sound_type == 2:
                    assets[field] = (f"Item_{style}", 1, volume, pitch_variance)
                    progressed = True
                continue
            trackable = re.search(r'CreateTrackable\("([^"]+)"(?:,\s*(\d+))?', expr)
            if trackable:
                name = trackable.group(1)
                variants = int(trackable.group(2) or 1)
                assets[field] = (name, variants, volume, pitch_variance)
                progressed = True
                continue
            alias = re.fullmatch(r"\s*(\w+)(?:\.\w+\([^)]*\))*\s*", expr)
            if alias and alias.group(1) in assets:
                assets[field] = assets[alias.group(1)]
                progressed = True
        if not progressed:
            break
    return assets


def eval_value(tokens: list[str], env: dict[str, object]) -> object:
    compact = "".join(tokens)
    if compact == "null":
        return None
    field = re.fullmatch(r"SoundID\.(\w+)", compact)
    if field:
        return ("SoundID", field.group(1))
    if compact in ("true", "false"):
        return compact == "true"
    if re.fullmatch(r"-?\d+", compact):
        return int(compact)
    value = base.eval_tokens(tokens, env)
    return _UNKNOWN if value is None else value


class UseSoundInterpreter(base.Interpreter):
    def __init__(self, lines: list[str], is_food: set[int]):
        previous_fields = base.TRACKED_FIELDS
        base.TRACKED_FIELDS = ("UseSound",)
        try:
            super().__init__(lines, is_food)
            self._collect_use_sound_helpers()
        finally:
            base.TRACKED_FIELDS = previous_fields

    def _collect_use_sound_helpers(self) -> None:
        """Parse SetDefaultsN plus helpers that assign or forward UseSound."""
        excluded = {
            "ResetStats",
            "OnCreated",
            "ChangeItemType",
            "Prefix",
            "Clone",
        }
        relevant: set[str] = set()
        for name, overloads in self.methods.items():
            if (
                name.startswith("SetDefaults")
                or name == "SetFoodDefaults"
                or name in excluded
            ):
                continue
            for _, body in overloads:
                if re.search(r"(?<![\w.])(?:this\.)?UseSound\s*=", "\n".join(body)):
                    relevant.add(name)
        changed = True
        while changed:
            changed = False
            if not relevant:
                break
            helper_pattern = re.compile(
                r"\b(?:" + "|".join(re.escape(h) for h in sorted(relevant)) + r")\s*\("
            )
            for name, overloads in self.methods.items():
                if (
                    name in relevant
                    or name.startswith("SetDefaults")
                    or name == "SetFoodDefaults"
                    or name in excluded
                ):
                    continue
                for _, body in overloads:
                    if helper_pattern.search("\n".join(body)):
                        relevant.add(name)
                        changed = True
                        break
        self.asts = {}
        for name in (
            *base.DEFAULTS_FUNCTIONS,
            "SetFoodDefaults",
            *sorted(relevant),
        ):
            for params, body in self.methods.get(name, []):
                self.asts.setdefault(name, []).append(
                    (params, base.parse_method_body(body))
                )

    def resolve_use_sound(self, item_id: int) -> object:
        simulation = base.Simulation(item_type=item_id, state={"UseSound": None})
        # base.Simulation.state is typed dict[str, bool] but Python allows object.
        self._run_defaults(simulation, item_id)
        return simulation.state.get("UseSound")

    def _exec_statement(
        self, simulation: base.Simulation, node: tuple, env: dict[str, object]
    ) -> str | None:
        kind = node[0]
        if kind == "assign":
            _, field, op, rhs = node
            if field == "UseSound" and op == "=":
                value = eval_value(rhs, env)
                simulation.state[field] = None if value is _UNKNOWN else value
                return None
        if kind == "if":
            # Conditions with `type == ItemID.X` cannot be evaluated by the
            # shared evaluator; fall back to the boolean simulator for those
            # branches and custom evaluation for simple expressions.
            _, condition, then_branch, else_branch = node
            result = eval_value(condition, env)
            if result is _UNKNOWN or result is None:
                result = False
            if result and then_branch is not None:
                return self._exec_statement(simulation, then_branch, env)
            if not result and else_branch is not None:
                return self._exec_statement(simulation, else_branch, env)
            return None
        return super()._exec_statement(simulation, node, env)


def load_internal_ids() -> dict[int, str]:
    items = json.loads(ITEMS_JSON.read_text(encoding="utf-8"))["items"]
    mapping: dict[int, str] = {}
    for name, entry in items.items():
        m = re.fullmatch(r"Item_(\d+)", entry.get("icon", ""))
        if m:
            mapping.setdefault(int(m.group(1)), name)
    return mapping


def _escape_json_text(text: str) -> str:
    """Match the legacy HTML-safe serializer used by the vanilla item pack."""
    for raw, escaped in (
        ("'", "\\u0027"),
        ("+", "\\u002B"),
        ("&", "\\u0026"),
        ("<", "\\u003C"),
        (">", "\\u003E"),
    ):
        text = text.replace(raw, escaped)
    return re.sub(r"\\u([0-9a-fA-F]{4})", lambda m: "\\u" + m.group(1).upper(), text)


def serialize_items_pack(data: dict) -> str:
    """Serialize items.json without reformatting the compact root tables."""
    lines = [
        "{",
        f'  "schemaVersion": {data["schemaVersion"]},',
        '  "rarityByNumericId": ['
        + ",".join(str(x) for x in data["rarityByNumericId"])
        + "],",
        '  "expertNumericIds": ['
        + ",".join(str(x) for x in data["expertNumericIds"])
        + "],",
        '  "items": {',
    ]
    items = list(data["items"].items())
    for idx, (name, entry) in enumerate(items):
        block = _escape_json_text(
            json.dumps({name: entry}, indent=2, ensure_ascii=True)
        ).splitlines()[1:-1]
        for line in block:
            lines.append("  " + line)
        if idx < len(items) - 1:
            lines[-1] += ","
    lines.extend(["  }", "}"])
    return "\n".join(lines)


def update_items_pack(metadata: dict[str, tuple[str, int, float, float]]) -> bool:
    data = json.loads(ITEMS_JSON.read_text(encoding="utf-8"))
    items: dict[str, dict] = data["items"]
    changed = False
    for name, entry in items.items():
        desired = metadata.get(name)
        if desired is None:
            for key in (
                "useSound",
                "useSoundVariants",
                "useSoundVolume",
                "useSoundPitchVariance",
            ):
                if key in entry:
                    entry.pop(key, None)
                    changed = True
            continue
        sound, variants, volume, pitch_variance = desired
        wanted: dict[str, object] = {"useSound": sound}
        if variants != 1:
            wanted["useSoundVariants"] = variants
        if abs(volume - 1.0) > 1e-6:
            wanted["useSoundVolume"] = round(volume, 4)
        if abs(pitch_variance - 0.0) > 1e-6:
            wanted["useSoundPitchVariance"] = round(pitch_variance, 4)
        for key in (
            "useSoundVariants",
            "useSoundVolume",
            "useSoundPitchVariance",
        ):
            if key not in wanted and key in entry:
                entry.pop(key, None)
                changed = True
        for key, value in wanted.items():
            if entry.get(key) != value:
                entry[key] = value
                changed = True
    serialized = serialize_items_pack(data)
    if changed or ITEMS_JSON.read_text(encoding="utf-8") != serialized:
        ITEMS_JSON.write_text(serialized, encoding="utf-8")
        changed = True
    return changed


def main() -> int:
    if not ITEM_CS.exists():
        print(f"Missing vanilla source: {ITEM_CS}", file=sys.stderr)
        return 1
    sound_assets = parse_sound_id_assets()
    lines = ITEM_CS.read_text(encoding="utf-8-sig").splitlines()
    interpreter = UseSoundInterpreter(lines, base.load_is_food())
    if not interpreter.asts:
        print("No SetDefaultsN functions found in Item.cs", file=sys.stderr)
        return 1

    vanilla_names = base.load_item_names()
    internal_ids = load_internal_ids()
    metadata: dict[str, tuple[str, int, float, float]] = {}
    missing_fields: set[str] = set()
    missing_ids: list[tuple[int, str]] = []
    for item_id in sorted(vanilla_names):
        if item_id <= 0:
            continue
        value = interpreter.resolve_use_sound(item_id)
        if value is None or value == "":
            continue
        if isinstance(value, tuple) and value[0] == "SoundID":
            field = value[1]
            asset = sound_assets.get(field)
            if asset is None:
                missing_fields.add(field)
                continue
            sound, variants, volume, pitch_variance = asset
        elif isinstance(value, str):
            sound, variants, volume, pitch_variance = value, 1, 1.0, 0.0
        else:
            continue
        internal = internal_ids.get(item_id)
        if internal is None:
            missing_ids.append((item_id, vanilla_names[item_id]))
            continue
        metadata[internal] = (sound, variants, volume, pitch_variance)

    if missing_fields:
        print(
            "Unmapped SoundID fields in UseSound: " + ", ".join(sorted(missing_fields)),
            file=sys.stderr,
        )
        return 1
    if missing_ids:
        print("Items with UseSound missing internal mapping:", file=sys.stderr)
        for item_id, name in missing_ids:
            print(f"  {item_id} {name}", file=sys.stderr)
        return 1
    changed = update_items_pack(metadata)
    print(
        f"{'Updated' if changed else 'Unchanged'} {ITEMS_JSON.relative_to(ROOT)}: "
        f"{len(metadata)} items with vanilla UseSound"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
