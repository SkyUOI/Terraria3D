extends SceneTree

# Rendered Vulkan showcase for UI-INFO-HUD-VANILLA-PARITY:
# 01: closed inventory info rows under the corner minimap (fixed vanilla slots).
# 02: inventory open: horizontal row at 1536x900 (>=820), vertical 2-column
#     fallback grid at 1280x720 / 1024x768 (<820, minimap style 1).
# 03: map off (style 0): horizontal row without the +261 minimap offset.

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
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 400
	player.HealthMax = 400
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.5).timeout
	await process_frame

	player.ClearMainInventory()
	for item_id in [
		"CopperWatch", "WeatherRadio", "Sextant", "FishermansGuide", "Compass", "DepthMeter",
		"Radar", "TallyCounter", "MetalDetector", "LifeformAnalyzer", "Stopwatch", "DPSMeter",
	]:
		player.GiveItem(item_id, 1)
	player.NoteInfoCreatureHitForTest("GreenSlime")
	player.CreditInfoBannerKillForTest("GreenSlime")
	player.RecordInfoDamageForTest(137)
	var map = ui.find_child("MinimapWidget", true, false)
	while map != null and int(map.MapStyle) != 1:
		map.ToggleMinimapVisible()
		await process_frame
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	ui.RefreshInfoHudForTest()
	await shot("01_info_rows_closed")
	var closed_ok: bool = int(ui.VisibleInfoDisplayCount) == 12 and not bool(ui.InfoHorizontalLayoutForTest)

	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshInfoHudForTest()
	var raw_size: Vector2 = root.get_visible_rect().size
	var expect_horizontal: bool = raw_size.y >= 820.0
	ui.RefreshInfoHudForTest()
	var horizontal_at_02: bool = bool(ui.InfoHorizontalLayoutForTest)
	var horizontal_ok: bool = horizontal_at_02 == expect_horizontal
	await shot("02_inventory_info_layout")

	if map != null:
		while int(map.MapStyle) != 0:
			map.ToggleMinimapVisible()
			await process_frame
	await process_frame
	ui.RefreshInfoHudForTest()
	var no_map_ok: bool = bool(ui.InfoHorizontalLayoutForTest)
	await shot("03_inventory_map_off_horizontal")

	print("InfoHUD parity showcase complete: raw=%s closed=%s horizontal_at_02=%s (expected=%s) map_off_horizontal=%s row0=%s" % [
		str(raw_size), str(closed_ok), str(horizontal_at_02), str(expect_horizontal),
		str(no_map_ok), str(ui.InfoRowIconPositionForTest(0))])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if closed_ok and horizontal_ok and no_map_ok else 1)
