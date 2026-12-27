extends SceneTree

# Rendered Vulkan showcase for FISHING-NOTTHEBEES-FLAG-AND-CONTEXT:
# 01: World select card with vanilla Not the Bees world icon.
# 02: World creation seed "not the bees" showing vanilla Seed_NotTheBees description.

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node
var worlds: Control
var world_names := ["NotTheBeesShowcase"]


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

func _cleanup() -> void:
	for name in world_names:
		var w := ProjectSettings.globalize_path("user://Worlds").path_join(name + ".wld")
		if FileAccess.file_exists(w):
			DirAccess.remove_absolute(w)

func run() -> void:
	_cleanup()
	var wld_path := ProjectSettings.globalize_path("user://Worlds/NotTheBeesShowcase.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "NotTheBeesShowcase",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Crimson",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"NotTheBeesWorld": true,
		"IsFavorite": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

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
	await create_timer(0.4).timeout

	var card := worlds.find_child("WorldCard_NotTheBeesShowcase", true, false) as Control
	var icon_ok := false
	if card != null:
		var view = card.find_child("WorldIcon", true, false)
		if view != null:
			icon_ok = str(view.FrameResourcesForTest()) == "UI/IconCrimsonNotTheBees"
	await shot("01_world_select_not_the_bees_icon")

	worlds.OnNewWorldPressed()
	await process_frame
	await process_frame
	var seed_input := worlds.find_child("SeedInput", true, false) as LineEdit
	var desc := worlds.find_child("DescriptionLabel", true, false) as Label
	var desc_ok := false
	if seed_input != null and desc != null:
		seed_input.text = "not the bees"
		seed_input.emit_signal("text_changed", seed_input.text)
		await process_frame
		await process_frame
		var expected := str(TranslationServer.translate("Main.UI.Seed_NotTheBees_Title")) + "\n" \
			+ str(TranslationServer.translate("Main.UI.Seed_NotTheBees"))
		desc_ok = desc.text == expected and not desc.text.contains("Main.UI.")
	await shot("02_world_create_not_the_bees_seed")

	var ok: bool = card != null and icon_ok and desc_ok
	print("Not the Bees showcase complete: ok=%s icon=%s desc=%s" % [str(ok), str(icon_ok), str(desc_ok)])
	worlds.OnCreateCancel()
	menu.queue_free()
	_cleanup()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
