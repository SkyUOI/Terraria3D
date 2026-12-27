extends SceneTree

# Rendered Vulkan showcase for UI-WORLD-SELECT-RENAME-FAVORITE-DELETE:
# 01: World select cards with Play/Favorite/Seed/Rename/Delete actions + hover hint.
# 02: World rename dialog with prefilled world name.
# 03: Vanilla DeleteConfirmation dialog for a non-favorite world.

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node
var worlds: Control

const WLD_NAMES := ["Aetheria", "Emberfall", "Hollowmere"]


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

func _wld_path(name: String) -> String:
	return ProjectSettings.globalize_path("user://Worlds").path_join(name + ".wld")

func _world_dir(name: String) -> String:
	return ProjectSettings.globalize_path("user://Worlds").path_join(name)

func _write_world(name: String, evil: String, difficulty: String, seed_value: int, favorite: bool) -> void:
	var wld := _wld_path(name)
	DirAccess.make_dir_recursive_absolute(wld.get_base_dir())
	var f := FileAccess.open(wld, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": name,
		"Seed": seed_value,
		"WorldSize": "Medium",
		"Difficulty": difficulty,
		"WorldEvil": evil,
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"IsFavorite": favorite,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _cleanup() -> void:
	for name in WLD_NAMES:
		var d := _world_dir(name)
		if DirAccess.dir_exists_absolute(d):
			DirAccess.remove_absolute(d)
		var w := _wld_path(name)
		if FileAccess.file_exists(w):
			DirAccess.remove_absolute(w)

func run() -> void:
	_cleanup()
	var test_wld := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	if FileAccess.file_exists(test_wld):
		DirAccess.remove_absolute(test_wld)
	_write_world("Aetheria", "Crimson", "Classic", 2026, true)
	_write_world("Emberfall", "Corruption", "Expert", 4179, false)
	_write_world("Hollowmere", "Corruption", "Master", 8081, false)

	menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	await process_frame
	await process_frame
	worlds = menu.get_node("WorldChoose")
	worlds.LoadAndShow()
	await process_frame
	await process_frame

	var card := worlds.find_child("WorldCard_Aetheria", true, false) as Control
	var rename_btn := card.find_child("CardRename", true, false) as Button
	var hint := card.find_child("CardActionHint", true, false) as Label
	rename_btn.emit_signal("mouse_entered")
	await process_frame
	var ok1 := card != null and rename_btn != null and hint != null \
		and card.find_child("CardPlay", true, false) != null \
		and card.find_child("CardFav", true, false) != null \
		and card.find_child("CardSeed", true, false) != null \
		and card.find_child("CardDelete", true, false) != null \
		and hint.text == str(TranslationServer.translate("Main.UI.Rename"))
	await shot("01_world_select_card_actions")
	rename_btn.emit_signal("mouse_exited")

	rename_btn.emit_signal("pressed")
	await process_frame
	await process_frame
	var rename_view := worlds.find_child("AuthenticRenameView", true, false) as Control
	var ok2 := rename_view != null and rename_view.visible
	await shot("02_world_rename_dialog")
	worlds.OnBackPressed()
	await process_frame
	await process_frame

	var ember_card := worlds.find_child("WorldCard_Emberfall", true, false) as Control
	var ember_delete := ember_card.find_child("CardDelete", true, false) as Button
	ember_delete.emit_signal("pressed")
	await process_frame
	await process_frame
	var delete_view := worlds.find_child("AuthenticDeleteView", true, false) as Control
	var ok3 := delete_view != null and delete_view.visible
	await shot("03_world_delete_confirmation")

	var ok: bool = ok1 and ok2 and ok3
	print("World select actions showcase complete: ok=%s card_actions=%s rename_dialog=%s delete_dialog=%s" % [
		str(ok), str(ok1), str(ok2), str(ok3)])
	_cleanup()
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
