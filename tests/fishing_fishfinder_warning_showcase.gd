extends SceneTree

# Rendered Vulkan showcase for FISHING-BITE-FAILURE-AND-FISHFINDER-WARNING:
# Fish Finder info row (vanilla Main.DrawInfoAccs) shows GameUI.FishingWarning for
# TruffleWorm bait and GameUI.FishingPower for normal Master Bait.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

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

func _fishfinder_text() -> String:
	for i in range(int(ui.VisibleInfoDisplayCount)):
		if int(ui.InfoRowHideIndex(i)) == 2:
			return str(ui.InfoRowText(i))
	return ""

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	await process_frame
	await process_frame
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(600):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.set_physics_process(false)
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("TruffleWorm", 1)
	player.GiveItem("FishFinder", 1)
	player.SelectItemById("GoldenFishingRod")
	ui.RefreshInfoHudForTest()
	await process_frame
	var warning := str(TranslationServer.translate("Main.GameUI.FishingWarning"))
	var warning_text := _fishfinder_text()
	var warning_ok: bool = warning_text == warning
	await shot("01_fishfinder_truffle_worm_warning")

	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	player.GiveItem("FishFinder", 1)
	player.SelectItemById("GoldenFishingRod")
	ui.RefreshInfoHudForTest()
	await process_frame
	var power_text := _fishfinder_text()
	var fishing = world.Fishing
	var expected_power: int = int(fishing.CurrentFishingLevel(player))
	var power_ok: bool = power_text.contains(str(expected_power)) and power_text != warning
	await shot("02_fishfinder_normal_fishing_power")

	var ok: bool = warning_ok and power_ok
	print("Fish Finder warning showcase complete: ok=%s warning=%s power=%s row_warning=%s row_power=%s size=%s" % [
		str(ok), str(warning_ok), str(power_ok), warning_text, power_text, str(root.size)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
