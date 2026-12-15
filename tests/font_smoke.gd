extends SceneTree

# Run after scripts/BakeFonts.cs, with disposable XDG_DATA_HOME.
var failed := false

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error(message)

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	if DisplayServer.get_name() == "headless":
		root.size = Vector2i(1280, 720)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	await process_frame
	await process_frame
	var theme := ThemeDB.get_project_theme()
	var single: Button = menu.get_node("MainButtons/SinglePlayer")
	var body: Font = theme.default_font
	var heading := single.get_theme_font("font")
	var numbers := theme.get_font("font", "StackCount")
	var combat := theme.get_font("font", "CombatNumber")
	if not (body is FontVariation and body.base_font is FontFile and heading is FontVariation):
		push_error("Local font bake missing. See scripts/FONTS.md")
		quit(1)
		return
	for entry in [[body.base_font, "Mouse_Text", 18, 29], [heading.base_font, "Death_Text", 45, 72],
			[numbers, "Item_Stack", 16, 24], [combat, "Combat_Text", 30, 30]]:
		var font: Font = entry[0]
		check(font.get_font_name() == entry[1], "Unexpected face " + font.get_font_name())
		check(is_equal_approx(font.get_height(entry[2]), float(entry[3])), "Line spacing " + entry[1])
		check(font is FontFile and font.get_texture_count(0, Vector2i(entry[2], 1)) > 0, "Missing shadow " + entry[1])
	check(body.has_char(0x7269) and body.has_char(0x54c1), "Chinese coverage")
	check(body.get_string_size("物品0", HORIZONTAL_ALIGNMENT_LEFT, -1, 18).x == 48, "Mixed advances")
	check(numbers.get_string_size("000", HORIZONTAL_ALIGNMENT_LEFT, -1, 16).x == 27, "Item stack advances")
	for face in [body, heading]:
		var font: FontFile = face.base_font
		var key := Vector2i(font.fixed_size, 0)
		check(font.fallbacks.is_empty() and not font.allow_system_fallback, "Unexpected font substitution")
		check(font.get_glyph_uv_rect(0, key, 0x9f98) != font.get_glyph_uv_rect(0, key, 42) and face.has_char(0x9f98), "Native 龘 glyph")
		for layer in [0, 1]:
			key.y = layer
			check(font.get_glyph_uv_rect(0, key, 0xe000) == font.get_glyph_uv_rect(0, key, 42)
				and font.get_glyph_texture_idx(0, key, 0xe000) == font.get_glyph_texture_idx(0, key, 42), "Missing glyph mask")
		check(face.get_string_size("a\ue000b") == face.get_string_size("a*b"), "Default glyph advance")
		for symbol in ["😀", "𠀀"]:
			check(face.has_char(symbol.unicode_at(0)) and face.get_string_size(symbol) == face.get_string_size("**"), "UTF-16 pair width " + symbol)
	var next: Button = menu.get_node("MainButtons/MultiPlayer")
	check(not single.get_global_rect().intersects(next.get_global_rect()), "Menu overlap")
	check(root.get_visible_rect().encloses(menu.get_node("MainButtons/Exit").get_global_rect()), "Menu height")
	menu.queue_free()
	await create_timer(0.2).timeout
	if not failed:
		print("Bitmap font roles, mixed advances, line heights and shadow masks passed.")
	quit(1 if failed else 0)
