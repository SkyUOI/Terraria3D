extends SceneTree

# Rendered Vulkan showcase for UI-WORLD-CREATION-VANILLA-DIALOG-LAYOUT:
# 01: New world dialog with vanilla 500x452 page / 500x298 panel / 480x278 info
#     content / 34px option rows / 40px description panel / 240x50 Back+Create.
# 02: Secret seed description (get fixed boi) in the vanilla 40px panel.

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node
var worlds: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	var main_buttons = menu.get_node_or_null("MainButtons") as Control
	if main_buttons != null:
		main_buttons.visible = false
	await process_frame
	await process_frame
	menu.SetMenuCelestialForTest(16200.0, false, 3, 2)
	menu.set_process(false)
	worlds = menu.get_node("WorldChoose") as Control
	worlds.LoadAndShow()
	await process_frame
	worlds.OnNewWorldPressed()
	await process_frame
	await process_frame
	var name_input := worlds.find_child("NameInput", true, false) as LineEdit
	var seed_input := worlds.find_child("SeedInput", true, false) as LineEdit
	if name_input != null:
		name_input.text = "TerraWorld"
	if seed_input != null:
		seed_input.text = "20261214"
	for id in ["Diff_Expert", "Evil_Crimson", "Size_Large"]:
		var btn := worlds.find_child(id, true, false) as Button
		if btn != null:
			btn.emit_signal("pressed")
	await process_frame
	await process_frame
	await process_frame

	var dialog := worlds.get_node("CreateDialog") as Control
	var panel := dialog.find_child("DialogPanel", true, false) as Control
	var layout := worlds.find_child("CreationLayout", true, false) as Control
	var size_medium := worlds.find_child("Size_Medium", true, false) as Control
	var diff_expert := worlds.find_child("Diff_Expert", true, false) as Control
	var evil_crimson := worlds.find_child("Evil_Crimson", true, false) as Control
	var desc_box := worlds.find_child("DescriptionBox", true, false) as Control
	var buttons := dialog.get_node("Buttons") as Control
	var cancel := buttons.find_child("CancelButton", true, false) as Control
	var create := buttons.find_child("CreateButton", true, false) as Control
	var w := float(root.size.x)
	var x0 := (w - 500.0) * 0.5
	var layout_ok: bool = absf(dialog.global_position.x - x0) <= 0.7 \
		and absf(dialog.global_position.y - 152.0) <= 0.7 \
		and absf(dialog.size.x - 500.0) <= 0.7 \
		and absf(dialog.size.y - 452.0) <= 0.7 \
		and absf(panel.global_position.y - 202.0) <= 0.7 \
		and absf(panel.size.y - 298.0) <= 0.7 \
		and absf(layout.global_position.y - 210.0) <= 0.7 \
		and absf(layout.size.x - 480.0) <= 0.7 \
		and absf(layout.size.y - 278.0) <= 0.7
	var rows_ok: bool = absf(size_medium.global_position.y - 304.0) <= 0.7 \
		and absf(size_medium.size.y - 34.0) <= 0.7 \
		and absf(size_medium.size.x - 152.0) <= 0.7 \
		and absf(diff_expert.global_position.y - 352.0) <= 0.7 \
		and absf(diff_expert.size.y - 34.0) <= 0.7 \
		and absf(diff_expert.size.x - 117.0) <= 0.7 \
		and absf(evil_crimson.global_position.y - 400.0) <= 0.7 \
		and absf(evil_crimson.size.y - 34.0) <= 0.7 \
		and absf(desc_box.global_position.y - 450.0) <= 0.7 \
		and absf(desc_box.size.y - 40.0) <= 0.7
	var buttons_ok: bool = absf(buttons.global_position.y - 509.0) <= 0.7 \
		and absf(cancel.size.x - 240.0) <= 0.7 \
		and absf(cancel.size.y - 50.0) <= 0.7 \
		and absf(create.size.x - 240.0) <= 0.7 \
		and absf(create.size.y - 50.0) <= 0.7 \
		and absf(create.global_position.x - (cancel.global_position.x + cancel.size.x) - 20.0) <= 0.7
	await shot("01_world_create_vanilla_layout")
	if seed_input != null:
		seed_input.text = "get fixed boi"
		seed_input.emit_signal("text_changed", "get fixed boi")
	await process_frame
	await process_frame
	await shot("02_world_create_vanilla_zenith_seed")
	var ok: bool = layout_ok and rows_ok and buttons_ok
	print("World create vanilla layout showcase complete: ok=%s layout=%s rows=%s buttons=%s size=%s dialog_rect=%s panel_rect=%s desc_rect=%s buttons_rect=%s" % [
		str(ok), str(layout_ok), str(rows_ok), str(buttons_ok), str(root.size),
		str(dialog.get_global_rect()), str(panel.get_global_rect()),
		str(desc_box.get_global_rect()), str(buttons.get_global_rect())])
	worlds.OnCreateCancel()
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
