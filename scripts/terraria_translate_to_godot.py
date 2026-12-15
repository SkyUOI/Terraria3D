import json
import csv
import os
import re
from typing import Dict, List


# Base files under localization/<locale>/*.json are the unmodified unpacked
# vanilla localization files. Project additions and overrides live separately in
# localization/overrides/<locale>.json (top-level keys are the base file stems,
# e.g. {"Main": {"Terraria3D": {...}}}). This script merges both before writing
# localization/csv_convert/<locale>.csv so the vanilla files stay auditable and
# byte-identical to the unpacked source.


def strip_trailing_commas(json_str):
    pattern = r",(\s*[\}\]])"
    cleaned_str = re.sub(pattern, r"\1", json_str)
    return cleaned_str


def convert_dict_to_list(d: Dict, key: str = "") -> List:
    l = []
    for k, v in d.items():
        name = f"{key}.{k}" if key else str(k)
        if isinstance(v, dict):
            l.extend(convert_dict_to_list(v, name))
        else:
            l.append([name, v])
    return l


def load_json_with_trailing_commas(path: str) -> Dict:
    with open(path, "r", encoding="utf-8-sig") as f:
        cleaned_str = strip_trailing_commas(f.read())
        return json.loads(cleaned_str)


def merge_dict(base: Dict, override: Dict) -> Dict:
    """Recursively merge override into base, preserving base key order."""
    for key, value in override.items():
        if isinstance(value, dict) and isinstance(base.get(key), dict):
            merge_dict(base[key], value)
        else:
            base[key] = value
    return base


def load_overrides(locale: str) -> Dict:
    path = os.path.join("overrides", f"{locale}.json")
    if not os.path.isfile(path):
        return {}
    return load_json_with_trailing_commas(path)


def save_csv(data, lang, output_file):
    with open(output_file, "w", newline="", encoding="utf-8") as f:
        writer = csv.writer(f, lineterminator="\n")
        writer.writerow(["KEYS", lang])
        writer.writerows(data)


def convert_all(root_dir: str):
    os.chdir(root_dir)
    os.makedirs("csv_convert", exist_ok=True)
    langs = [
        name
        for name in sorted(os.listdir("."))
        if name not in ("csv_convert", "overrides") and os.path.isdir(name)
    ]
    for locale in langs:
        overrides = load_overrides(locale)
        if overrides:
            print(
                f"Applying overrides for {locale}: {len(overrides)} file sections from overrides/{locale}.json"
            )
        sections = {}
        section_order = []
        for root, _, files in os.walk(locale):
            for file in files:
                if not file.endswith(".json"):
                    continue
                path = os.path.join(root, file)
                stem = os.path.splitext(file)[0]
                print(f"Converting {path}...")
                sections[stem] = load_json_with_trailing_commas(path)
                section_order.append(stem)
        for stem in overrides:
            if stem not in sections:
                sections[stem] = {}
                section_order.append(stem)
            merge_dict(sections[stem], overrides[stem])
        lang_all_trans = []
        for stem in section_order:
            lang_all_trans.extend(convert_dict_to_list(sections[stem], stem))
        save_csv(lang_all_trans, locale, os.path.join("csv_convert", f"{locale}.csv"))
    os.chdir("..")


def main():
    os.makedirs("localization/csv_convert", exist_ok=True)
    os.makedirs("localization/overrides", exist_ok=True)
    convert_all("localization")


if __name__ == "__main__":
    main()
