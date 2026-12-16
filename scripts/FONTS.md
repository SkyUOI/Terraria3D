# Local UI fonts

Bake the fonts and language packs on each new checkout before testing.
The old vector fonts have been removed. An incomplete local bake produces
a warning and may leave Godot controls using the engine default font.

## Build on Linux

From the project root with .NET 10, point the command at your own trusted
Terraria installation. The tool loads that installation's FNA.dll to decode
LZX frames. It does not launch Terraria or read player files.

```bash
dotnet run --file scripts/BakeFonts.cs -p:PublishAot=false -p:NuGetAudit=false -- "$HOME/.local/share/Steam/steamapps/common/Terraria"
```

This one-time step extracts character codes, rectangles, offsets, advances,
line spacing and default characters into `resources/font_maps/`. Use a
matching game version for the maps and PNGs. After editing the PNGs, only
the second step is needed. Run it with Python 3 and Pillow.

```bash
python scripts/bake_fonts.py
```

The baker reads the alpha channel of `vanilla-resource/Fonts/*.png`, checks
page dimensions and glyph bounds, then writes BMFont files and paired
glyph and shadow PNG masks under `resources/fonts/`. Restart the game after baking.
Let the editor reimport changed files before exporting. The runtime can
also load a fresh bake directly before the first import.

## Language packs

From the root, use the project Godot binary to bake all twelve language packs.

```bash
specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/bake_locales.gd
```

The input is the local `vanilla-source/decompiled/Terraria/Localization/Content/`
directory merged with `resources/locales/overrides/<locale>.json`. Rerun this
step whenever an override or vanilla localization file changes. All twelve
locales (`en-US`, `zh-Hans`, `de-DE`, `it-IT`, `fr-FR`, `es-ES`, `ru-RU`,
`pt-BR`, `pl-PL`, `ja-JP`, `ko-KR`, `zh-Hant`) are emitted as compressed Godot
`.translation` resources under `resources/locales/`. Missing entries inherit the
English project string. `en-US` and `zh-Hans` are preloaded via `project.godot`;
other locales are loaded on demand by `GameSettings`.

`GameSettings` selects a pack before child controls initialize. The language
picker lists installed packs by native name. The same bitmap faces cover
all twelve locales. Do not commit local font extraction intermediates; baked
`.translation` packs under `resources/locales/` are committed in Git (see
`resources/locales/README.md`). When exporting with an explicit resource list,
include all local `.translation` and imported `.fnt` resources because the
loader selects them by path at runtime.

## Missing characters

Mouse_Text and Death_Text retain all 38,636 glyphs in the local source.
The baker mirrors `DynamicSpriteFont.GetCharacterData` by mapping missing
BMP characters from U+0020 onward (excluding surrogates) to the same
rectangle, offsets and advance as the face's default character, currently
`*`. The original string is preserved. Godot system fallback is disabled
on baked faces. For supplementary characters assigned in Python's Unicode
database through U+EFFFF, each scalar maps to two default glyphs with twice
the advance, matching the two UTF-16 code units processed by XNA. Unassigned
supplementary characters and supplementary private-use planes are omitted.
The three number-only uses are restricted to printable ASCII.

## Rendering

| Source | Native line height | Current use |
| --- | ---: | --- |
| Mouse_Text | 29 | Body, dialogue, tooltips, input |
| Death_Text | 72 | Menu, selection headings and large actions |
| Item_Stack | 24 | Slot numbers and quantities |
| Combat_Text | 30 | 3D damage numbers |
| Combat_Crit | 38 | Generated for future critical-hit events |

`ReLogic/Graphics/DynamicSpriteFontReader.cs` defines the page layout.
`DynamicSpriteFont.InternalDrawFast` advances by the three kerning components
and character spacing. BMFont uses integer advances and a constant left
bearing per glyph. It cannot apply the special first-character negative
bearing clamp. Font size in the Godot theme sets the scale separately from
the line height. `TerrariaUiKit.BindFonts` adjusts blank space for Godot's
centered controls without modifying the source glyphs.

The outline mask combines the four offsets in `UI/Chat/ChatManager.cs`.
Godot uses one outline mask per fixed-size face. This scales with the glyph,
so very small sizes and animated hover zoom can differ from four separate
draws at screen-space offsets.

## Verification

Run `tests/font_smoke.gd` with the project's Godot .NET build and disposable
user data after baking. It cycles all twelve locales and checks native menu glyphs, mixed and numeric
advances, shadow pages, default glyphs, line heights and layout. `tests/theme_smoke.gd`
and `tests/item_visual_smoke.gd` cover navigation and in-world interactions.
