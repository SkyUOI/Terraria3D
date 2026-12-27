extends SceneTree

# Rendered Vulkan showcase for UI-PLAYER-SELECT-CARD-LAYOUT-PARITY:
# 01: Select Player cards matching reference UI.png two-row structure
#     (compact square portrait + info top row, full-width Play/Favorite/Rename/Delete bottom row).

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node
var choose: Control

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
		"Mana": 20,
		"ManaMax": 20,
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
	_write_player("Astra", "Classic", true, 400, 10020)
	_write_player("Ember", "Mediumcore", false, 180, 3810)
	_write_player("Warden", "Hardcore", false, 120, 65)
	_write_player("Nova", "Classic", false, 400, 47300)
	_write_player("Kite", "Classic", false, 140, 95)

	menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	await process_frame
	await process_frame
	var single = menu.get_node("MainButtons/SinglePlayer") as Button
	single.emit_signal("pressed")
	await process_frame
	await process_frame
	await process_frame
	choose = menu.get_node("PlayerChoose") as Control

	var cards := 0
	var two_row_ok := true
	for node in choose.find_children("PlayerCard_*", "Control", true, false):
		if not is_instance_valid(node):
			continue
		cards += 1
		var top_row := node.find_child("CardTopRow", true, false) as Control
		var actions := node.find_child("CardActions", true, false) as Control
		var portrait := node.find_child("CardPortrait", true, false) as Control
		if top_row == null or actions == null or portrait == null:
			two_row_ok = false
		elif actions.get_parent() != top_row.get_parent():
			two_row_ok = false
		elif actions.global_position.y < portrait.global_position.y + portrait.size.y - 2.0:
			two_row_ok = false
		elif absf(actions.global_position.x - portrait.global_position.x) > 2.0:
			two_row_ok = false
	await shot("01_player_select_card_layout")

	var ok: bool = cards == 5 and two_row_ok
	print("Player select card layout showcase complete: ok=%s cards=%d two_row=%s" % [
		str(ok), cards, str(two_row_ok)])
	_clear_players()
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
