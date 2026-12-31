extends SceneTree

# Exercise the actual menu paths so scene overrides and runtime theme bindings
# are checked together. Run with an isolated XDG_DATA_HOME.
var failed := false

func _initialize() -> void:
	call_deferred("run")

func check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		failed = true

func move_to(control: Control) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = control.get_global_rect().get_center()
	motion.global_position = motion.position
	root.push_input(motion, true)
	await process_frame

func click(control: Control) -> void:
	await move_to(control)
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		event.position = control.get_global_rect().get_center()
		event.global_position = event.position
		root.push_input(event, true)
		await process_frame
	await process_frame

func run() -> void:
	if DisplayServer.get_name() == "headless":
		root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	menu.get_node("Mask").hide()
	await process_frame
	await process_frame
	var theme := ThemeDB.get_project_theme()
	var single: Button = menu.get_node("MainButtons/SinglePlayer")
	check(single.theme_type_variation == &"MenuAction", "Menu theme missing")
	# ButtonBase.ApplyVanillaStyling applies the vanilla 40 * UIScale menu glyph
	# size as a runtime override (replacing the legacy scene override of 30).
	var expected_menu_font := int(round(40.0 * float(menu.UiScale)))
	check(single.has_theme_font_size_override("font_size"), "Runtime menu font size override missing")
	check(single.get_theme_font_size("font_size") == expected_menu_font,
		"Menu size %d != expected %d" % [single.get_theme_font_size("font_size"), expected_menu_font])
	check(single.get_theme_stylebox("hover") is StyleBoxEmpty, "Hover inherits generic button panel")
	check(single.get_theme_font("font").has_char(0x73a9), "Missing Chinese glyph")
	for entry in [["GameInput", "normal"], ["GameInput", "focus"], ["GameStat", "panel"],
			["TooltipPanel", "panel"], ["VScrollBar", "scroll"], ["VScrollBar", "grabber"]]:
		var box := theme.get_stylebox(entry[1], entry[0])
		check(box is StyleBoxTexture and box.texture != null, "Missing texture " + str(entry))
	await click(single)
	var choose = menu.get_node("PlayerChoose")
	var new_button: Button = choose.get_node("SelectView/AuthenticActions/NewButton")
	check(new_button.is_visible_in_tree(), "Character selection did not open")
	await click(new_button)
	var input: LineEdit = choose.NameInput
	check(input.is_visible_in_tree() and input.theme_type_variation == &"GameInput", "Name input theme")
	var info: Button = choose.find_child("CharTab_0", true, false)
	var hair: Button = choose.find_child("CharTab_2", true, false)
	await move_to(hair)
	check(info.button_pressed and not hair.button_pressed, "Hover changed selection")
	check(hair.get_node("Visual/HoverRim").is_visible_in_tree(), "Hover rim missing")
	await click(hair)
	check(hair.button_pressed and not info.button_pressed, "Selection did not follow click")
	await click(info)
	check(info.button_pressed and input.is_visible_in_tree(), "Could not restore info tab")
	choose.hide()
	var worlds = menu.get_node("WorldChoose")
	worlds.LoadAndShow()
	worlds.OnNewWorldPressed()
	await process_frame
	await process_frame
	var dialog: Control = worlds.get_node("CreateDialog")
	check(root.get_visible_rect().encloses(dialog.get_global_rect()), "World dialog clipped")
	var medium: Button = worlds.find_child("Size_Medium", true, false)
	var large: Button = worlds.find_child("Size_Large", true, false)
	check(medium.button_pressed and not large.button_pressed, "Default world size")
	await click(large)
	await click(large)
	check(not medium.button_pressed and large.button_pressed, "World size selection must be exclusive")
	check(large.get_node("Visual/NineBorder").is_visible_in_tree(), "Missing picked texture")
	menu.queue_free()
	await create_timer(0.2).timeout
	if not failed:
		print("Theme inheritance, local textures and pointer interaction passed.")
	quit(1 if failed else 0)
