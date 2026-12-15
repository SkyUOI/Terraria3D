# Local UI fonts

The project can run without a font bake. It uses the vector fonts in
`resources/terraria.tres` until a local bitmap font is available.

## Build on Linux

From the project root with .NET 10, point the command at your own trusted
Terraria installation. The tool loads that installation's FNA.dll to decode
LZX frames. It does not launch Terraria or read player files.

```bash
dotnet run --file scripts/BakeFonts.cs -p:PublishAot=false -p:NuGetAudit=false -- "$HOME/.local/share/Steam/steamapps/common/Terraria"
```

This one-time step extracts character codes, rectangles, offsets, advances,
line spacing and default characters into `resources/local/FontMaps/`. Use a
matching game version for the maps and PNGs. After editing the PNGs, only
the second step is needed. Run it with Python 3 and Pillow.

```bash
python scripts/bake_fonts.py
```

The baker reads the alpha channel of `vanilla-resource/Fonts/*.png`, checks
page dimensions and glyph bounds, then writes BMFont files and paired
glyph and shadow PNG masks under `resources/local/Fonts/`. Keep both local
directories out of commits and uploads. Restart the game after baking.
Let the editor reimport changed files before exporting. The runtime can
also load a fresh bake directly before the first import.

## Missing characters

Mouse_Text and Death_Text retain all 38,636 glyphs in the local source.
The baker mirrors `DynamicSpriteFont.GetCharacterData` by mapping missing
BMP characters from U+0020 onward (excluding surrogates) to the same
rectangle, offsets and advance as the face's default character, currently
`*`. The original string is preserved. Godot system fallback is disabled
on baked faces. Godot handles supplementary code points as single scalars,
so it may display a missing glyph instead of two UTF-16 default characters.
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
user data after baking. It checks actual menu bindings, Chinese and numeric
advances, shadow pages, default glyphs, line heights and layout. `tests/theme_smoke.gd`
and `tests/item_visual_smoke.gd` cover navigation and in-world interactions.
