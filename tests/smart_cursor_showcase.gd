extends SceneTree

# Rendered Vulkan showcase for Smart Cursor:
# 01 Pickaxe Smart Cursor golden 3D highlight on terrain block + golden crosshair.
# 02 Platform Smart Cursor continuity lock + animated golden direction arrow.
# 03 In-Game Settings -> Cursor tab showing the 3 vanilla localized Smart Cursor options.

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
	player.Health = 100000
	player.HealthMax = 100000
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

	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	var base_cell := Vector3i(terrain.to_local(player.global_position).floor())
	var camera := root.get_camera_3d()

	# Clear space in front (+X) and build a 3-tall pillar at base_cell + (3, 0..2, 0).
	for x in range(base_cell.x + 1, base_cell.x + 6):
		for y in range(base_cell.y, base_cell.y + 5):
			for z in range(base_cell.z - 2, base_cell.z + 3):
				tool.set_voxel(Vector3i(x, y, z), 0)

	player.ClearMainInventory()
	player.GiveItem("DirtBlock", 10)
	player.SelectHotbarSlot(0)
	var sample_cell := base_cell + Vector3i(3, 0, 0)
	player.PlaceSelectedBlockAt(sample_cell)
	var dirt_model := int(tool.get_voxel(sample_cell))
	tool.set_voxel(base_cell + Vector3i(3, 1, 0), dirt_model)
	tool.set_voxel(base_cell + Vector3i(3, 2, 0), dirt_model)

	# 01: Pickaxe Smart Cursor highlight on the 3-block pillar.
	var target_world: Vector3 = terrain.to_global(Vector3(base_cell + Vector3i(3, 1, 0)) + Vector3.ONE * 0.5)
	camera.look_at(target_world, Vector3.UP)
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorWanted(true, false)
	player.RefreshSmartCursorForTest(false)
	ui.RefreshMechanicalHudForTest()
	await process_frame
	print("SmartCursor 01 pickaxe showing=%s step=%s target=%s" % [
		str(player.SmartCursorShowing), str(player.SmartCursorStepName), str(player.SmartCursorTargetVoxel)])
	await shot("01_smart_cursor_pickaxe")

	# 02: Platform Smart Cursor continuity lock + direction arrow.
	for y in range(base_cell.y, base_cell.y + 4):
		tool.set_voxel(base_cell + Vector3i(3, y, 0), 0)
	for x in range(base_cell.x - 1, base_cell.x + 5):
		for y in range(base_cell.y, base_cell.y + 4):
			for z in range(base_cell.z - 5, base_cell.z - 1):
				tool.set_voxel(Vector3i(x, y, z), 0)
	player.ClearMainInventory()
	player.GiveItem("WoodPlatform", 20)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorWanted(false, false)
	var seed_plat := base_cell + Vector3i(0, 1, -3)
	player.PlaceSelectedBlockAt(seed_plat)
	var plat_look: Vector3 = terrain.to_global(Vector3(seed_plat + Vector3i(1, 0, 0)) + Vector3.ONE * 0.5)
	camera.look_at(plat_look, Vector3.UP)
	player.SetSmartCursorWanted(true, false)
	player.SetSmartCursorAimForTest(camera.global_position, (plat_look - camera.global_position).normalized())
	player.RefreshSmartCursorForTest(true)
	ui.RefreshMechanicalHudForTest()
	await process_frame
	var overlay = ui.SmartCursorOverlayNode
	print("SmartCursor 02 platform showing=%s step=%s target=%s locked=%s arrow=%s" % [
		str(player.SmartCursorShowing), str(player.SmartCursorStepName),
		str(player.SmartCursorTargetVoxel), str(player.SmartCursorLockedDirection),
		str(overlay.ArrowVisible if overlay != null else false)])
	await shot("02_smart_cursor_platform_arrow")

	# 03: EmptyBucket Step_EmptyBuckets targeting a water pool in front of the player.
	world.FluidSystem.ClearSimulation()
	var pool_cell := base_cell + Vector3i(0, 1, -3)
	tool.set_voxel(pool_cell, 0)
	world.FluidSystem.SetSimulationCell(pool_cell, 1, 8)
	var pool_world: Vector3 = terrain.to_global(Vector3(pool_cell) + Vector3.ONE * 0.5)
	camera.look_at(pool_world, Vector3.UP)
	player.ClearMainInventory()
	player.GiveItem("EmptyBucket", 1)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorWanted(true, false)
	player.SetSmartCursorAimForTest(camera.global_position, (pool_world - camera.global_position).normalized())
	player.RefreshSmartCursorForTest(false)
	ui.RefreshMechanicalHudForTest()
	await process_frame
	print("SmartCursor 03 bucket showing=%s step=%s target=%s" % [
		str(player.SmartCursorShowing), str(player.SmartCursorStepName), str(player.SmartCursorTargetVoxel)])
	await shot("03_smart_cursor_bucket")
	world.FluidSystem.ClearSimulation()

	# 04: In-Game Settings -> Cursor tab showing Smart Cursor options.
	player.ClearSmartCursorAimForTest()
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var settings_btn := ui.find_child("VanillaSettingsButton", true, false) as BaseButton
	if settings_btn != null:
		settings_btn.emit_signal("pressed")
		await process_frame
		var cat3 := ui.find_child("Category_3", true, false) as BaseButton
		if cat3 != null:
			cat3.emit_signal("pressed")
			await process_frame
	await shot("04_smart_cursor_settings")
	quit(0)
