extends SceneTree

# Rendered Vulkan showcase for UI-PLAYER-SELECT-VANILLA-FRAME-LAYOUT:
# Night main menu + Select Player using vanilla UICharacterSelect frame geometry:
# root top=220, container panel height=screen-330, header top=-40 (~55px tall),
# Back/New 315x50 at screenBottom-95..-45 with 20px gap (reference UI.png).

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node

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

func _write_player(name: String, difficulty: String, favorite: bool, health: int, play_time: int) -> void:
	var dir := ProjectSettings.globalize_path("user://Players")
	DirAccess.make_dir_recursive_absolute(dir)
	var f := FileAccess.open(dir.path_join(name + ".plr"), FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"Name": name,
		"Version": 1,
		"Difficulty": difficulty,
		"Health": health,
		"HealthMax": health,
		"Mana": 200,
		"ManaMax": 200,
		"IsFavorite": favorite,
		"PlayTimeSeconds": play_time,
		"MainInventory": [{"Id": "CopperShortsword", "Amount": 1}],
	}))
	f.close()

func _clear_players() -> void:
	var dir := ProjectSettings.globalize_path("user://Players")
	if not DirAccess.dir_exists_absolute(dir):
		return
	for file in DirAccess.get_files_at(dir):
		if file.ends_with(".plr"):
			DirAccess.remove_absolute(dir.path_join(file))

func run() -> void:
	_clear_players()
	_write_player("Wild_gfb", "Classic", true, 400, 89081)
	_write_player("EmperorLi", "Classic", false, 405, 96052)
	_write_player("Fwlimuy", "Classic", false, 500, 100212)
	_write_player("God_Limuy", "Classic", false, 120, 4178)
	_write_player("HardLid", "Hardcore", false, 120, 970)
	_write_player("Limuy", "Classic", false, 140, 120)

	menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	await process_frame
	await process_frame
	# Reference UI.png was captured on the night menu backdrop; pin title night phase.
	menu.SetMenuCelestialForTest(16200.0, false, 3, 2)
	menu.set_process(false)
	var single = menu.get_node("MainButtons/SinglePlayer") as Button
	single.emit_signal("pressed")
	await process_frame
	await process_frame
	await process_frame
	await process_frame
	var choose = menu.get_node("PlayerChoose") as Control
	var select_view := choose.find_child("SelectView", true, false) as Control
	var panel := select_view.find_child("ContainerPanel", true, false) as Control
	var header := select_view.find_child("HeaderBadge", true, false) as Control
	var actions := select_view.find_child("AuthenticActions", true, false) as Control
	var back := actions.find_child("BackButton", true, false) as Button
	var new_btn := actions.find_child("NewButton", true, false) as Button
	var h := float(root.size.y)
	var w := float(root.size.x)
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
	await shot("01_player_select_vanilla_frame_night")
	var ok: bool = panel_ok and header_ok and buttons_ok
	print("Player select vanilla frame showcase complete: ok=%s panel=%s header=%s buttons=%s size=%s panel_rect=%s header_rect=%s action_rect=%s" % [
		str(ok), str(panel_ok), str(header_ok), str(buttons_ok), str(root.size),
		str(Rect2(panel.global_position, panel.size)),
		str(Rect2(header.global_position, header.size)),
		str(Rect2(actions.global_position, actions.size))])
	_clear_players()
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
