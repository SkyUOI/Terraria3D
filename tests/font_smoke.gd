extends SceneTree

# Run after the font and locale bakes, with disposable XDG_DATA_HOME.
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
	var picker: OptionButton = menu.find_child("LanguageOption", true, false)
	check(picker.item_count == 12, "Missing language packs. See scripts/FONTS.md")
	var original: String = menu.GetLanguage()
	var seen := {}
	var initial := TranslationServer.get_locale()
	for i in range(picker.item_count):
		var code: String = picker.get_item_metadata(i)
		picker.select(i)
		picker.item_selected.emit(i)
		await process_frame
		await process_frame
		var title := str(TranslationServer.translate("Legacy.LegacyMenu.12"))
		check(menu.GetLanguage() == code and TranslationServer.get_locale() == TranslationServer.standardize_locale(code), code + " not applied")
		check(title != "Legacy.LegacyMenu.12" and not title.is_empty(), code + " missing menu title")
		seen[title] = true
		print(code, " ", title)
		for face in [body, heading]:
			var f: FontFile = face.base_font
			var size := Vector2i(f.fixed_size, 0)
			for c in title + picker.get_item_text(i):
				check(f.get_glyph_uv_rect(0, size, c.unicode_at(0)) != f.get_glyph_uv_rect(0, size, 42)
					or f.get_glyph_texture_idx(0, size, c.unicode_at(0)) != f.get_glyph_texture_idx(0, size, 42), code + " missing " + c)
		var dir := OS.get_environment("SCREENSHOT_DIR")
		if not dir.is_empty() and DisplayServer.get_name() != "headless":
			await RenderingServer.frame_post_draw
			check(root.get_texture().get_image().save_png(dir.path_join(code + ".png")) == OK, code)
	var screenshot_dir := OS.get_environment("SCREENSHOT_DIR")
	if not screenshot_dir.is_empty() and DisplayServer.get_name() != "headless":
		var settings: Control = menu.get_node("SettingsPanel")
		var tabs: TabContainer = settings.find_child("TabContainer", true, false)
		menu.get_node("MainButtons").hide()
		settings.show()
		tabs.current_tab = 3
		await process_frame
		await RenderingServer.frame_post_draw
		check(root.get_texture().get_image().save_png(screenshot_dir.path_join("settings.png")) == OK, "Language tab")
	check(seen.size() >= 10, "Language switching did not change titles")
	menu.SetLanguage(original)
	check(TranslationServer.get_locale() == initial, "Locale restoration")
	menu.queue_free()
	await create_timer(0.2).timeout
	if not failed:
		print("Bitmap font roles, mixed advances, line heights and shadow masks passed.")
	quit(1 if failed else 0)
