extends SceneTree

# Rendered Vulkan showcase for UI-PLAYER-SELECT-RENAME-FAVORITE-DELETE:
# 01: Vanilla character select cards with Play/Favorite/Rename/Delete icon row.
# 02: Rename dialog using vanilla Rename panel and name input.
# 03: Vanilla DeleteConfirmation dialog for a non-favorite character.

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
	choose = menu.get_node("PlayerChoose") as Control

	var astra_card := choose.find_child("PlayerCard_Astra", true, false) as Control
	var rename_btn := astra_card.find_child("CardRename", true, false) as Button
	var hint := astra_card.find_child("CardActionHint", true, false) as Label
	rename_btn.emit_signal("mouse_entered")
	await process_frame
	var ok1 := astra_card != null and rename_btn != null \
		and astra_card.find_child("CardPlay", true, false) != null \
		and astra_card.find_child("CardFav", true, false) != null \
		and astra_card.find_child("CardDelete", true, false) != null \
		and hint.text == str(TranslationServer.translate("Main.UI.Rename"))
	await shot("01_player_select_card_actions")
	rename_btn.emit_signal("mouse_exited")

	rename_btn.emit_signal("pressed")
	await process_frame
	await process_frame
	var rename_view := choose.find_child("AuthenticRenameView", true, false) as Control
	var ok2 := rename_view != null and rename_view.visible
	await shot("02_player_rename_dialog")
	choose.OnBackPressed()
	await process_frame
	await process_frame

	var ember_card := choose.find_child("PlayerCard_Ember", true, false) as Control
	var ember_delete := ember_card.find_child("CardDelete", true, false) as Button
	ember_delete.emit_signal("pressed")
	await process_frame
	await process_frame
	var delete_view := choose.find_child("AuthenticDeleteView", true, false) as Control
	var ok3 := delete_view != null and delete_view.visible
	await shot("03_player_delete_confirmation")

	var ok: bool = ok1 and ok2 and ok3
	print("Player select actions showcase complete: ok=%s card_actions=%s rename_dialog=%s delete_dialog=%s" % [
		str(ok), str(ok1), str(ok2), str(ok3)])
	_clear_players()
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
