extends SceneTree

# Rendered Vulkan showcase for ITEM-POWDER-PROJECTILES.
# 01_powder_inventory_tooltip: hotbar shows Purification/Vile/Vicious Powder and
#    the localized Vile Powder tooltip.
# 02_powder_patches_before: staged three-patch block row before conversion.
# 03_powders_converted_with_dust: after Purification (left), Vile (middle) and
#    Vicious (right) powder projectiles each convert their 7x7x7 scan cube and
#    emit 30 authentic Dust.png particles (DustIDs 20 / 21 / 231).
# Run: bash scripts/capture-game.sh powder-projectiles tests/powder_projectiles_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.05, settle_frames: int = 4) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(settle_frames):
		await process_frame
	if delay_seconds > 0.0:
		await create_timer(delay_seconds).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var size := DisplayServer.window_get_size()
	root.get_texture().get_image().save_png(
		output.path_join("%s_%dx%d.png" % [file_name, size.x, size.y]))

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)

func _focus(target: Vector3, offset: Vector3, fov: float = 44.0) -> void:
	cam.fov = fov
	cam.global_position = target + offset
	cam.look_at(target, Vector3.UP)
	await process_frame
	await process_frame

func _set_block(tool, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))

func run() -> void:
	var scene_node = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene_node.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene_node)
	current_scene = scene_node
	world = scene_node
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	var floor_frames := 0
	for _i in range(1800):
		await physics_frame
		if player.Enable and player.is_on_floor():
			floor_frames += 1
			if floor_frames >= 15:
				break
		else:
			floor_frames = 0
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
	player.Godmode = true
	player.HealthMax = 100000
	player.Health = 100000
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetUseCooldownForTest()
	player.ResetPowdersForTest()
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	world.Trees.SimulationEnabled = false
	world.Trees.GrowthRollZeroForTest = true
	ui.visible = true
	await create_timer(0.8).timeout
	await process_frame

	# 01 Inventory hotbar with all three powders and hovered Vile Powder tooltip.
	player.SetMainSlotForTest(0, "PurificationPowder", 5, 0)
	player.SetMainSlotForTest(1, "VilePowder", 5, 0)
	player.SetMainSlotForTest(2, "ViciousPowder", 5, 0)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var slot := ui.find_child("InvSlot_1", true, false) as Control
	if slot != null:
		_push_motion(slot.get_global_rect().get_center())
		await process_frame
		await process_frame
	await shot("01_powder_inventory_tooltip", 0.3)
	var tip = ui.find_child("Tooltip", true, false)
	var tooltip_visible: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# Build a clean flat stage around the already-loaded spawn chunks.
	var terrain = world.Terrain
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	for _i in range(30):
		await physics_frame
	var tool = terrain.get_voxel_tool()
	var base_cell := Vector3i(terrain.to_local(player.global_position).floor())
	var floor_y := base_cell.y - 2
	var stage_min := Vector3i(base_cell.x - 12, floor_y - 1, base_cell.z - 6)
	var stage_max := Vector3i(base_cell.x + 12, floor_y + 18, base_cell.z + 6)
	for _i in range(300):
		if tool.is_area_editable(AABB(Vector3(stage_min), Vector3(stage_max - stage_min + Vector3i.ONE))):
			break
		await physics_frame
	for x in range(base_cell.x - 12, base_cell.x + 13):
		for z in range(base_cell.z - 6, base_cell.z + 7):
			for y in range(floor_y - 1, floor_y + 19):
				tool.set_voxel(Vector3i(x, y, z), 0)
			_set_block(tool, Vector3i(x, floor_y, z), "Stone")
	var left_center := Vector3i(base_cell.x - 6, floor_y, base_cell.z)
	var mid_center := Vector3i(base_cell.x, floor_y, base_cell.z)
	var right_center := Vector3i(base_cell.x + 6, floor_y, base_cell.z)
	# Left patch: Corrupt/Crimson blocks to be purified by PurificationPowder.
	for dx in range(-1, 2):
		for dz in range(-1, 2):
			var block := "Ebonstone"
			if dx == -1:
				block = "CorruptGrass"
			elif dx == 0:
				block = "CrimsonGrass" if dz >= 0 else "Crimstone"
			elif dx == 1:
				block = "PurpleIceBlock"
			_set_block(tool, left_center + Vector3i(dx, 0, dz), block)
	_set_block(tool, left_center + Vector3i(0, 1, 0), "Ebonstone")
	# Middle/right patches: clean Grass + Stone to be corrupted/crimsoned.
	for patch_center in [mid_center, right_center]:
		for dx in range(-1, 2):
			for dz in range(-1, 2):
				var block := "Grass"
				if dx == 0 and dz == 0:
					block = "Stone"
				elif dx == 1 and dz == -1:
					block = "Ice"
				_set_block(tool, patch_center + Vector3i(dx, 0, dz), block)
		_set_block(tool, patch_center + Vector3i(0, 1, 0), "Grass")
	var stage_center: Vector3 = terrain.to_global(
		Vector3(base_cell.x + 0.5, floor_y + 1.0, base_cell.z + 0.5))
	tool = null
	player.SetThirdPersonView(false)
	if player.PlayerModel != null:
		player.PlayerModel.visible = false
	cam = Camera3D.new()
	cam.name = "PowderShowcaseCamera"
	cam.near = 0.05
	world.add_child(cam)
	cam.current = true
	cam.make_current()
	await process_frame
	for _i in range(150):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame
	await _focus(stage_center + Vector3(0.0, 0.0, 0.0), Vector3(0.0, 4.5, 13.0), 42.0)
	await shot("02_powder_patches_before", 0.05)

	# Spawn one projectile per powder above each patch, advance one tick (the
	# conversion tick + first-tick 30-particle DustID burst), then render while
	# the authentic vanilla dust puffs are still visible.
	var purified = player.SpawnPowderProjectileForTest("PurificationPowder",
		terrain.to_global(Vector3(left_center) + Vector3(0.5, 1.5, 0.5)), Vector3.ZERO)
	var viled = player.SpawnPowderProjectileForTest("VilePowder",
		terrain.to_global(Vector3(mid_center) + Vector3(0.5, 1.5, 0.5)), Vector3.ZERO)
	var vicious = player.SpawnPowderProjectileForTest("ViciousPowder",
		terrain.to_global(Vector3(right_center) + Vector3(0.5, 1.5, 0.5)), Vector3.ZERO)
	for p in [purified, viled, vicious]:
		if p != null:
			p.set_physics_process(false)
			p.AdvanceForTest(1)
	for _i in range(12):
		await physics_frame
	await shot("03_powders_converted_with_dust", 0.0, 1)
	var left_id := str(world.GetVoxelBlockId(left_center + Vector3i(-1, 0, 0)))
	var mid_id := str(world.GetVoxelBlockId(mid_center + Vector3i(-1, 0, 0)))
	var right_id := str(world.GetVoxelBlockId(right_center + Vector3i(-1, 0, 0)))
	var dust_ids: Array = []
	for node in get_nodes_in_group("powder_dust"):
		if is_instance_valid(node):
			dust_ids.append(int(node.DustId))
	var left_converted := left_id == "Grass"
	var mid_converted := mid_id == "CorruptGrass"
	var right_converted := right_id == "CrimsonGrass"
	print("Powder showcase complete: tip=%s left=%s mid=%s right=%s dust=%s" % [
		str(tooltip_visible), left_id, mid_id, right_id, str(dust_ids)])
	var ok := tooltip_visible and left_converted and mid_converted and right_converted
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
