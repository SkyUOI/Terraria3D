extends SceneTree

# Rendered Vulkan showcase for VOXEL-SMART-INTERACT-PARITY:
# 01 Smart Interact cyan highlight on a chest (2x2x2 footprint).
# 02 Smart Interact cyan highlight on a door / pylon.
# 03 Cursor settings page with Block Crosshair and Smart Cursor: Release Mid-Use rows.
# 04 Remaining SmartCursorHelper step (Grass Seeds) + block crosshair style.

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
	await create_timer(0.8).timeout
	await process_frame

	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	var camera: Camera3D = root.get_camera_3d()
	var stone: int = int(world.GetBlockModel("Stone"))
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var ax := base.x + 3
	var az := base.z - 2
	var gy := base.y - 2
	for dy in range(3, -5, -1):
		if int(tool.get_voxel(Vector3i(ax, base.y + dy, az))) != 0:
			gy = base.y + dy
			break
	for x in range(ax - 5, ax + 6):
		for z in range(az - 5, az + 6):
			tool.set_voxel(Vector3i(x, gy, z), stone)
			for y in range(gy + 1, gy + 7):
				tool.set_voxel(Vector3i(x, y, z), 0)

	# Place a chest, door, switch and pylon in the showroom.
	var chest_origin := Vector3i(ax, gy + 1, az)
	player.ClearMainInventory()
	player.GiveItem("IceChest", 1)
	player.SelectHotbarSlot(0)
	player.PlaceSelectedBlockAt(chest_origin)
	var chest: Node3D = null
	for node in get_nodes_in_group("storage_chests"):
		if is_instance_valid(node) and node.VoxelPos == chest_origin:
			chest = node
			break

	var door_origin := Vector3i(ax - 2, gy + 1, az - 2)
	tool.set_voxel(door_origin + Vector3i(0, 3, 0), stone)
	tool.set_voxel(door_origin + Vector3i(1, 3, 0), stone)
	var door_id := ""
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if file.ends_with("Door.res"):
			door_id = file.get_basename()
			break
	player.ClearMainInventory()
	player.GiveItem(door_id, 1)
	player.SelectHotbarSlot(0)
	player.PlaceSelectedBlockAt(door_origin)
	var door: Node3D = null
	for node in get_nodes_in_group("placed_doors"):
		if is_instance_valid(node) and node.VoxelPos == door_origin:
			door = node
			break

	var switch_cell := Vector3i(ax + 2, gy + 2, az - 2)
	world.Wiring.AddDeviceColored(switch_cell, "Switch", 0)

	var pylon_cell := Vector3i(ax + 3, gy + 1, az + 2)
	player.ClearMainInventory()
	player.GiveItem("TeleportationPylonPurity", 1)
	player.SelectHotbarSlot(0)
	player.PlaceSelectedBlockAt(pylon_cell)
	var pylon: Node3D = null
	for node in get_nodes_in_group("placed_pylon"):
		if is_instance_valid(node):
			pylon = node

	player.ClearMainInventory()

	# 01: IceChest Smart Interact cyan highlight.
	if chest != null:
		var target: Vector3 = chest.global_position + Vector3.UP * 0.5
		camera.look_at(target + Vector3.UP * 0.15, Vector3.UP)
		player.SetSmartCursorWanted(true, false)
		player.SetSmartCursorAimForTest(camera.global_position, (target - camera.global_position).normalized())
		player.RefreshSmartInteractForTest(false)
		ui.RefreshMechanicalHudForTest()
		await process_frame
		print("SmartInteract 01 chest showing=%s kind=%s cells=%d" % [
			str(player.SmartInteractShowing), str(player.SmartInteractKindName), int(player.SmartInteractCellCount)])
		await shot("01_smart_interact_chest_cyan")

	# 02: Door + switch Smart Interact cyan highlight.
	if door != null:
		var target: Vector3 = door.global_position + Vector3(0.25, 0.75, 0.0)
		camera.look_at(target, Vector3.UP)
		player.SetSmartCursorWanted(true, false)
		player.SetSmartCursorAimForTest(camera.global_position, (target - camera.global_position).normalized())
		player.RefreshSmartInteractForTest(false)
		ui.RefreshMechanicalHudForTest()
		await process_frame
		print("SmartInteract 02 door showing=%s kind=%s cells=%d" % [
			str(player.SmartInteractShowing), str(player.SmartInteractKindName), int(player.SmartInteractCellCount)])
		await shot("02_smart_interact_door_cyan")

	# 03: Cursor settings page showing the new Block Crosshair + Hold/Release rows.
	player.SetSmartCursorWanted(false, false)
	player.ClearSmartCursorAimForTest()
	ui.RefreshMechanicalHudForTest()
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var settings_btn := ui.find_child("VanillaSettingsButton", true, false) as BaseButton
	if settings_btn == null:
		settings_btn = ui.get("Settings") as BaseButton
	if settings_btn != null:
		settings_btn.emit_signal("pressed")
		await process_frame
		var cat3 := ui.find_child("Category_3", true, false) as BaseButton
		if cat3 != null:
			cat3.emit_signal("pressed")
			await process_frame
	await shot("03_cursor_settings_new_rows")
	var resume_btn := ui.find_child("ResumeBtn", true, false) as BaseButton
	if resume_btn != null:
		resume_btn.emit_signal("pressed")
		await process_frame

	# 04: New SmartCursorHelper step: Grass Seeds on exposed Dirt, with Block Crosshair style.
	var dirt_cell := Vector3i(ax, gy + 1, az + 3)
	var dirt_id: int = int(world.GetBlockModel("Dirt"))
	tool.set_voxel(dirt_cell, dirt_id)
	for n in [Vector3i.RIGHT, Vector3i.LEFT, Vector3i.FORWARD, Vector3i.BACK, Vector3i.UP]:
		tool.set_voxel(dirt_cell + n, 0)
	player.BlockCrosshairForTest = true
	player.ClearMainInventory()
	player.GiveItem("GrassSeeds", 5)
	player.SelectHotbarSlot(0)
	var seed_target: Vector3 = terrain.to_global(Vector3(dirt_cell) + Vector3.ONE * 0.5)
	camera.look_at(seed_target, Vector3.UP)
	player.SetSmartCursorWanted(true, false)
	player.SetSmartCursorAimForTest(camera.global_position, (seed_target - camera.global_position).normalized())
	player.RefreshSmartCursorForTest(false)
	ui.RefreshMechanicalHudForTest()
	await process_frame
	print("SmartCursor 04 grass seeds showing=%s step=%s target=%s block_crosshair=%s" % [
		str(player.SmartCursorShowing), str(player.SmartCursorStepName), str(player.SmartCursorTargetVoxel),
		str(ui.BlockCrosshairStyleApplied)])
	await shot("04_grass_seed_step_block_crosshair")

	player.ClearSmartCursorAimForTest()
	player.SetSmartCursorWanted(false, false)
	player.BlockCrosshairForTest = false
	ui.RefreshMechanicalHudForTest()
	await create_timer(0.2).timeout
	quit(0)
