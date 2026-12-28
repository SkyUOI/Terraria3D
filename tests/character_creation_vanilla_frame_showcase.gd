extends SceneTree

# Rendered Vulkan showcase for UI-CHARACTER-CREATION-VANILLA-FRAME-LAYOUT:
# 01: New Character info tab in vanilla 500x384 root / 500x230 panel / 80x80 preview /
#     40x40 category tabs at 48px pitch / 188+12+280 info body / 240x50 buttons.
# 02: Hair category tab (10-column grid) inside the same vanilla frame.

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node
var choose: Control
var dialog: Control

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

func _rect(node: Node) -> Rect2:
	return (node as Control).get_global_rect()

func run() -> void:
	menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	await process_frame
	await process_frame
	menu.SetMenuCelestialForTest(16200.0, false, 3, 2)
	menu.set_process(false)
	var single = menu.get_node("MainButtons/SinglePlayer") as Button
	single.emit_signal("pressed")
	await process_frame
	await process_frame
	choose = menu.get_node("PlayerChoose") as Control
	var new_btn := choose.find_child("NewButton", true, false) as Button
	new_btn.emit_signal("pressed")
	await process_frame
	await process_frame
	await process_frame
	dialog = choose.get_node("AuthenticCreateView") as Control
	var name_input := dialog.find_child("NameInput", true, false) as LineEdit
	if name_input != null:
		name_input.text = "Astra"
	await process_frame
	await process_frame

	var panel := dialog.find_child("DialogPanel", true, false) as Control
	var preview := dialog.find_child("StandingCharacterPreview", true, false) as Control
	var tabs := dialog.find_child("CategoryTabs", true, false) as Control
	var name_bar := dialog.find_child("NameBar", true, false) as Control
	var diff_col := dialog.find_child("DifficultyColumn", true, false) as Control
	var desc_box := dialog.find_child("DescriptionBox", true, false) as Control
	var buttons := dialog.get_node("Buttons") as Control
	var cancel := buttons.find_child("CancelButton", true, false) as Control
	var create := buttons.find_child("CreateButton", true, false) as Control
	var tab0 := dialog.find_child("CharTab_0", true, false) as Control
	var tab9 := dialog.find_child("CharTab_9", true, false) as Control
	var w := float(root.size.x)
	var x0 := (w - 500.0) * 0.5
	var frame_ok: bool = absf(_rect(dialog).position.x - x0) <= 0.7 \
		and absf(_rect(dialog).position.y - 220.0) <= 0.7 \
		and absf(_rect(dialog).size.x - 500.0) <= 0.7 \
		and absf(_rect(dialog).size.y - 384.0) <= 0.7 \
		and absf(_rect(panel).position.y - 270.0) <= 0.7 \
		and absf(_rect(panel).size.y - 230.0) <= 0.7
	var rows_ok: bool = absf(_rect(preview).position.y - 200.0) <= 0.7 \
		and absf(_rect(preview).size.x - 80.0) <= 0.7 \
		and absf(_rect(preview).size.y - 80.0) <= 0.7 \
		and absf(_rect(tab0).position.y - 274.0) <= 0.7 \
		and absf(_rect(tab0).size.x - 40.0) <= 0.7 \
		and absf(_rect(tab0).size.y - 40.0) <= 0.7 \
		and absf(_rect(tab9).position.x - (x0 + 442.0)) <= 0.7 \
		and absf(_rect(name_bar).position.y - 329.0) <= 0.7 \
		and absf(_rect(diff_col).position.y - 379.0) <= 0.7 \
		and absf(_rect(diff_col).size.x - 188.0) <= 0.7 \
		and absf(_rect(diff_col).size.y - 107.0) <= 0.7 \
		and absf(_rect(desc_box).size.x - 280.0) <= 0.7 \
		and absf(_rect(desc_box).size.y - 107.0) <= 0.7
	var buttons_ok: bool = absf(_rect(buttons).position.y - 509.0) <= 0.7 \
		and absf(_rect(cancel).size.x - 240.0) <= 0.7 \
		and absf(_rect(cancel).size.y - 50.0) <= 0.7 \
		and absf(_rect(create).size.x - 240.0) <= 0.7 \
		and absf(_rect(create).size.y - 50.0) <= 0.7 \
		and absf(_rect(create).position.x - (_rect(cancel).position.x + 240.0) - 20.0) <= 0.7
	await shot("01_character_creation_vanilla_info")

	var hair_tab := dialog.find_child("CharTab_2", true, false) as Button
	if hair_tab != null:
		hair_tab.emit_signal("pressed")
	await process_frame
	await process_frame
	await process_frame
	await shot("02_character_creation_vanilla_hair")

	var ok: bool = frame_ok and rows_ok and buttons_ok
	print("Character creation vanilla frame showcase complete: ok=%s frame=%s rows=%s buttons=%s size=%s dialog_rect=%s panel_rect=%s tabs_rect=%s preview_rect=%s buttons_rect=%s" % [
		str(ok), str(frame_ok), str(rows_ok), str(buttons_ok), str(root.size),
		str(_rect(dialog)), str(_rect(panel)), str(_rect(tabs)), str(_rect(preview)), str(_rect(buttons))])
	choose.OnCreateCancel()
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
