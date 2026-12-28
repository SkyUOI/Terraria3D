extends SceneTree

# Rendered Vulkan showcase for UI-WORLD-SELECT-VANILLA-FRAME-LAYOUT:
# Night main menu + Select World using vanilla UIWorldSelect frame geometry:
# root top=220, container panel height=screen-330, header top=-40 (~55px tall),
# Back/New 315x50 at screenBottom-95..-45 with 20px gap.

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node

const WORLDS := [
	{"name": "Terraria", "seed": 20261214, "size": "Large", "evil": "Corruption", "difficulty": "Classic", "favorite": true, "date": "2026-12-14"},
	{"name": "Crimson Ridge", "seed": 88841, "size": "Medium", "evil": "Crimson", "difficulty": "Expert", "favorite": false, "date": "2026-11-02"},
	{"name": "Drunk Sky", "seed": 5162, "size": "Medium", "evil": "Corruption", "difficulty": "Master", "favorite": false, "date": "2026-10-21"},
	{"name": "Zenith Bees", "seed": 771900, "size": "Small", "evil": "Crimson", "difficulty": "Journey", "favorite": false, "date": "2026-09-08"},
	{"name": "Moonlit Bay", "seed": 43117, "size": "Large", "evil": "Corruption", "difficulty": "Classic", "favorite": false, "date": "2026-08-19"},
]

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

func _world_dir(name: String) -> String:
	return ProjectSettings.globalize_path("user://Worlds").path_join(name)

func _wld_path(name: String) -> String:
	return ProjectSettings.globalize_path("user://Worlds").path_join(name + ".wld")

func _cleanup_world(name: String) -> void:
	var dir := _world_dir(name)
	if DirAccess.dir_exists_absolute(dir):
		DirAccess.remove_absolute(dir)
	var wld := _wld_path(name)
	if FileAccess.file_exists(wld):
		DirAccess.remove_absolute(wld)

func _write_world(entry: Dictionary) -> void:
	var name: String = entry["name"]
	var wld := _wld_path(name)
	DirAccess.make_dir_recursive_absolute(wld.get_base_dir())
	var f := FileAccess.open(wld, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": name,
		"Seed": entry["seed"],
		"WorldSize": entry["size"],
		"Difficulty": entry["difficulty"],
		"WorldEvil": entry["evil"],
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"IsFavorite": entry["favorite"],
		"CreatedAt": entry["date"],
	}))
	f.close()
	var dir := _world_dir(name)
	DirAccess.make_dir_recursive_absolute(dir)
	var sf := FileAccess.open(dir.path_join("world_state.json"), FileAccess.WRITE)
	sf.store_string("{\"IsHardmode\":false}")
	sf.close()

func run() -> void:
	# capture-game seeds an ephemeral Test.wld; remove it so the showcase shows only our list.
	_cleanup_world("Test")
	for entry in WORLDS:
		_cleanup_world(entry["name"])
	for entry in WORLDS:
		_write_world(entry)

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
	# Match the real SinglePlayer -> CharacterSelect -> WorldSelect flow: main menu buttons hidden.
	var main_buttons = menu.get_node_or_null("MainButtons") as Control
	if main_buttons != null:
		main_buttons.visible = false
	var worlds = menu.get_node("WorldChoose") as Control
	worlds.LoadAndShow()
	await process_frame
	await process_frame
	await process_frame
	await process_frame
	var select_view := worlds.find_child("SelectView", true, false) as Control
	var panel := select_view.find_child("ContainerPanel", true, false) as Control
	var header := select_view.find_child("HeaderBadge", true, false) as Control
	var actions := select_view.find_child("ActionButtons", true, false) as Control
	var back := actions.find_child("BackButton", true, false) as Button
	var new_btn := actions.find_child("NewButton", true, false) as Button
	var h := float(root.size.y)
	var panel_ok: bool = absf(panel.global_position.y - 220.0) <= 0.7 \
		and absf(panel.size.x - 650.0) <= 0.7 \
		and absf(panel.size.y - (h - 330.0)) <= 0.7
	var header_ok: bool = absf(header.global_position.y - 180.0) <= 0.7 \
		and absf(header.size.y - 55.0) <= 1.2
	var buttons_ok: bool = absf(actions.global_position.y - (h - 95.0)) <= 0.7 \
		and absf(back.size.y - 50.0) <= 0.7 \
		and absf(back.size.x - 315.0) <= 1.0 \
		and absf(new_btn.size.x - 315.0) <= 1.0 \
		and absf(new_btn.global_position.x - (back.global_position.x + back.size.x) - 20.0) <= 1.0
	await shot("01_world_select_vanilla_frame_night")
	var ok: bool = panel_ok and header_ok and buttons_ok
	print("World select vanilla frame showcase complete: ok=%s panel=%s header=%s buttons=%s size=%s panel_rect=%s header_rect=%s action_rect=%s" % [
		str(ok), str(panel_ok), str(header_ok), str(buttons_ok), str(root.size),
		str(Rect2(panel.global_position, panel.size)),
		str(Rect2(header.global_position, header.size)),
		str(Rect2(actions.global_position, actions.size))])
	for entry in WORLDS:
		_cleanup_world(entry["name"])
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
