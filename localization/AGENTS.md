# Localization Rules

## Never modify the unpacked vanilla locale files

- Files under `localization/en-US/` and `localization/zh-Hans/` are extracted vanilla Terraria localization files. They MUST remain byte-identical to the unpacked originals.
- Do NOT edit, reformat, reorder, append to, or fix trailing commas in those files. Do NOT add project keys (for example `Terraria3D.*`) or change existing vanilla values there.
- Before finishing any localization change, verify that the base locale files have no diff against the vanilla baseline (for example `git diff <vanilla-baseline> -- localization/en-US localization/zh-Hans` must be empty).

## Put every project addition or override in the separate override JSON

- All project-specific strings and any intentional changes to vanilla keys go in `localization/overrides/<locale>.json` (for example `localization/overrides/en-US.json` and `localization/overrides/zh-Hans.json`).
- The override file is a nested JSON object whose top-level keys are the source JSON file stems (`Main`, `Items`, `Game`, `NPCs`, `Projectiles`, `Town`, `Legacy`), followed by the same nested key structure as the source file. Example:
  ```json
  {
    "Main": {
      "Terraria3D": {
        "UI": {
          "Bestiary": "Bestiary"
        }
      }
    }
  }
  ```
- Keep both `zh-Hans` and `en-US` override entries in sync. Reuse vanilla keys whenever possible; only add new keys when no vanilla key exists.
- Never write project strings directly into the base locale files, even temporarily.

## Generate CSVs through the merge script

- Run `python scripts/terraria_translate_to_godot.py` after changing an override file. The script merges each locale's unmodified base JSON files with `localization/overrides/<locale>.json` and writes `localization/csv_convert/<locale>.csv`.
- Do not hand-edit generated CSV files as a substitute for updating the override JSON. Regenerating CSVs from the merge script keeps changes reviewable as a single diff in the override JSON.
- After updating locale assets, run the i18n check (`tests/i18n_smoke.gd`) and `python specified_godot.py import` when translations are re-imported by Godot.
