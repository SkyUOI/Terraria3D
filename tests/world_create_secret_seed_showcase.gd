extends SceneTree

# Rendered Vulkan showcase for UI-WORLD-CREATE-SECRET-SEED-DESCRIPTIONS:
# 01: New world dialog with "get fixed boi" showing vanilla Zenith secret seed description.
# 02: Seed "05162020" showing vanilla Drunk secret seed description.

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node
var worlds: Control
var seed: LineEdit
var desc: Label

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _set_seed(text: String) -> bool:
	seed.text = text
	seed.emit_signal("text_changed", text)
	await process_frame
	await process_frame
	return true

func run() -> void:
	menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	await process_frame
	await process_frame
	menu.get_node("Mask").hide()
	worlds = menu.get_node("WorldChoose")
	worlds.LoadAndShow()
	await process_frame
	worlds.OnNewWorldPressed()
	await process_frame
	await process_frame
	await create_timer(0.4).timeout
	seed = worlds.find_child("SeedInput", true, false) as LineEdit
	desc = worlds.find_child("DescriptionLabel", true, false) as Label
	var ok := seed != null and desc != null
	if ok:
		await _set_seed("get fixed boi")
		var zenith := str(TranslationServer.translate("Main.UI.Seed_Everything_Title")) + "\n" \
			+ str(TranslationServer.translate("Main.UI.Seed_Everything"))
		ok = ok and desc.text == zenith
	await shot("01_world_create_zenith_seed")
	if ok:
		await _set_seed("05162020")
		var drunk := str(TranslationServer.translate("Main.UI.Seed_Drunk_Title")) + "\n" \
			+ str(TranslationServer.translate("Main.UI.Seed_Drunk"))
		ok = ok and desc.text == drunk
	await shot("02_world_create_drunk_seed")
	print("World create secret seed showcase complete: ok=%s desc=%s" % [str(ok), desc.text if desc != null else ""])
	worlds.OnCreateCancel()
	menu.queue_free()
	await create_timer(0.25).timeout
	quit(0 if ok else 1)
