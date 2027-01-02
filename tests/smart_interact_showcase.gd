extends SceneTree

# Rendered Vulkan showcase for Smart Interact & Smart Cursor (vanilla 1.4.6.2 outlines):
# 01 Smart Interact golden-yellow silhouette outline on a chest + subtle silver-white on nearby objects.
# 02 Smart Interact golden-yellow silhouette outline on a door (+ nearby chest/pylon in silver-white).
# 03 Smart Interact alpha-silhouette pixel outline on a Town NPC (Hd2dSprite).
# 04 Smart Cursor step (Grass Seeds) + Block Crosshair style.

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
	await create_timer(0.15).timeout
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
	var showcase_npc: Node3D = null
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			if showcase_npc == null:
				showcase_npc = npc
			else:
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
	var ax := base.x
	var az := base.z - 4
	var gy := base.y - 2
	for x in range(ax - 7, ax + 8):
		for z in range(az - 7, az + 9):
			tool.set_voxel(Vector3i(x, gy, z), stone)
			for y in range(gy + 1, gy + 9):
				tool.set_voxel(Vector3i(x, y, z), 0)
	# Stand the player cleanly on top of the flat showroom platform looking toward -Z.
	player.global_position = terrain.to_global(Vector3(ax, gy + 2.5, az + 5.0))
	await process_frame
	await process_frame

	# Place a chest, door, switch and pylon in the showroom.
	var chest_origin := Vector3i(ax - 1, gy + 1, az)
	player.ClearMainInventory()
	player.GiveItem("IceChest", 1)
	player.SelectHotbarSlot(0)
	player.PlaceSelectedBlockAt(chest_origin)
	var chest: Node3D = null
	for node in get_nodes_in_group("storage_chests"):
		if is_instance_valid(node) and node.VoxelPos == chest_origin:
			chest = node
			break

	var door_origin := Vector3i(ax - 4, gy + 1, az - 1)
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

	var switch_cell := Vector3i(ax + 1, gy + 2, az - 1)
	world.Wiring.AddDeviceColored(switch_cell, "Switch", 0)

	var pylon_cell := Vector3i(ax + 3, gy + 1, az - 1)
	player.ClearMainInventory()
	player.GiveItem("TeleportationPylonPurity", 1)
	player.SelectHotbarSlot(0)
	player.PlaceSelectedBlockAt(pylon_cell)

	# Keep showcase NPC on the right side of the chest on the same flat platform.
	if showcase_npc != null:
		showcase_npc.visible = true
		showcase_npc.global_position = terrain.to_global(Vector3(ax + 2.0, gy + 2.0, az + 1.5))

	player.ClearMainInventory()

	# 01: IceChest Smart Interact golden-yellow silhouette outline (plus nearby silver-white).
	if chest != null:
		var target: Vector3 = chest.global_position + Vector3.UP * 0.5
		camera.look_at(target, Vector3.UP)
		player.SetSmartCursorWanted(true, false)
		player.SetSmartCursorAimForTest(camera.global_position, (target - camera.global_position).normalized())
		player.RefreshSmartInteractForTest(false)
		ui.RefreshMechanicalHudForTest()
		await process_frame
		var si = ui.SmartInteractOverlayNode
		print("SmartInteract 01 chest showing=%s kind=%s cells=%d outlines=%d nearby=%d box=%s" % [
			str(player.SmartInteractShowing), str(player.SmartInteractKindName), int(player.SmartInteractCellCount),
			int(si.OutlineMeshCount) if si != null else -1,
			int(si.NearbyOutlineCount) if si != null else -1,
			str(si.UsesBoxOverlay) if si != null else "null"])
		await shot("01_smart_interact_chest_outline")

	# 02: Door Smart Interact golden-yellow silhouette outline (+ nearby chest/pylon silver-white).
	if door != null:
		var target: Vector3 = door.global_position + Vector3(0.25, 0.75, 0.0)
		camera.look_at(target, Vector3.UP)
		player.SetSmartCursorWanted(true, false)
		player.SetSmartCursorAimForTest(camera.global_position, (target - camera.global_position).normalized())
		player.RefreshSmartInteractForTest(false)
		ui.RefreshMechanicalHudForTest()
		await process_frame
		var si2 = ui.SmartInteractOverlayNode
		print("SmartInteract 02 door showing=%s kind=%s cells=%d outlines=%d nearby=%d box=%s" % [
			str(player.SmartInteractShowing), str(player.SmartInteractKindName), int(player.SmartInteractCellCount),
			int(si2.OutlineMeshCount) if si2 != null else -1,
			int(si2.NearbyOutlineCount) if si2 != null else -1,
			str(si2.UsesBoxOverlay) if si2 != null else "null"])
		await shot("02_smart_interact_door_outline")

	# 03: Town NPC silhouette outline.
	if showcase_npc != null:
		var npc_target: Vector3 = showcase_npc.global_position + Vector3.UP * 0.45
		camera.look_at(npc_target, Vector3.UP)
		player.SetSmartCursorWanted(true, false)
		player.SetSmartCursorAimForTest(camera.global_position, (npc_target - camera.global_position).normalized())
		player.RefreshSmartInteractForTest(false)
		ui.RefreshMechanicalHudForTest()
		await process_frame
		var si3 = ui.SmartInteractOverlayNode
		print("SmartInteract 03 npc showing=%s kind=%s outlines=%d nearby=%d box=%s" % [
			str(player.SmartInteractShowing), str(player.SmartInteractKindName),
			int(si3.OutlineMeshCount) if si3 != null else -1,
			int(si3.NearbyOutlineCount) if si3 != null else -1,
			str(si3.UsesBoxOverlay) if si3 != null else "null"])
		await shot("03_smart_interact_npc_outline")
		showcase_npc.visible = false

	# 04: SmartCursorHelper Grass Seeds on exposed Dirt, with Block Crosshair style.
	var dirt_cell := Vector3i(ax, gy + 1, az + 2)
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
