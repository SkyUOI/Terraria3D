extends SceneTree

# Rendered Vulkan showcase for ITEM-FERTILIZERS.
# 01 Fertilizer / Super Fertilizer inventory tooltips.
# 02 Sky grass stage with two Forest saplings before fertilizing.
# 03 Fertilizer (Projectile 1019) instantly grows a normal tree with dirt dust burst.
# 04 Super Fertilizer (Projectile 1051, addon 15) grows a much taller tree beside it.
# Run: bash scripts/capture-game.sh fertilizers tests/fertilizers_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.05) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(delay_seconds).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var size := DisplayServer.window_get_size()
	root.get_texture().get_image().save_png(
		output.path_join("%s_%dx%d.png" % [file_name, size.x, size.y]))

func _hover_control(control: Control) -> void:
	if control == null:
		return
	var pos := control.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await process_frame
	await process_frame

func _focus(target: Vector3, offset: Vector3, fov: float = 44.0) -> void:
	cam.fov = fov
	cam.global_position = target + offset
	cam.look_at(target, Vector3.UP)
	await process_frame
	await process_frame

func _spawn_and_advance(item_id: String, cell: Vector3i) -> Node:
	var pos: Vector3 = world.Terrain.to_global(Vector3(cell) + Vector3.ONE * 0.5)
	var p = player.SpawnFertilizerProjectileForTest(item_id, pos, Vector3.ZERO)
	if p == null:
		return null
	p.set_physics_process(false)
	p.AdvanceForTest(1)
	return p

func run() -> void:
	var scene_node = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene_node.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene_node)
	current_scene = scene_node
	scene = scene_node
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
	player.Health = 100000
	player.HealthMax = 100000
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.set_physics_process(false)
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
	await create_timer(1.0).timeout
	await process_frame

	# 01 Inventory tooltip for Fertilizer / Super Fertilizer (slots 1/2; slot 0 empty hides hand model).
	player.SetMainSlotForTest(1, "Fertilizer", 5, 0)
	player.SetMainSlotForTest(2, "SuperFertilizer", 5, 0)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_2", true, false))
	await shot("01_fertilizer_tooltips", 0.35)
	var tip = ui.find_child("Tooltip", true, false)
	var tip_visible: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()

	# Clean daylight sky stage above the forest, grass platform with two ready saplings.
	player.global_position += Vector3(0.0, 60.0, 0.0)
	player.velocity = Vector3.ZERO
	await create_timer(2.0).timeout
	await process_frame
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var grass := int(world.GetBlockModel("Grass"))
	var sapling_model := int(world.GetBlockModel("ForestSapling"))
	var base_cell := Vector3i(terrain.to_local(player.global_position).floor())
	var floor_y := base_cell.y - 2
	for x in range(base_cell.x - 14, base_cell.x + 15):
		for z in range(base_cell.z - 4, base_cell.z + 5):
			for y in range(floor_y + 1, floor_y + 41):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, floor_y, z), grass)
	var regular_cell := Vector3i(base_cell.x - 5, floor_y + 1, base_cell.z)
	var super_cell := Vector3i(base_cell.x + 5, floor_y + 1, base_cell.z)
	tool.set_voxel(regular_cell, sapling_model)
	tool.set_voxel(super_cell, sapling_model)
	world.Trees.NotifyBlockChanged(regular_cell, sapling_model)
	world.Trees.NotifyBlockChanged(super_cell, sapling_model)
	var stage_center: Vector3 = terrain.to_global(Vector3(base_cell.x + 0.5, floor_y + 1.0, base_cell.z + 0.5))
	# Keep the player out of the staged tree shots.
	player.global_position = stage_center + Vector3(30.0, 0.0, 0.0)
	player.SetThirdPersonView(false)
	if player.PlayerModel != null:
		player.PlayerModel.visible = false
	cam = Camera3D.new()
	cam.name = "FertilizerShowcaseCamera"
	cam.near = 0.05
	world.add_child(cam)
	cam.current = true
	await process_frame
	await create_timer(2.5).timeout

	await _focus(stage_center + Vector3(0.0, 0.5, 0.0), Vector3(0.0, 2.8, 12.5), 42.0)
	await shot("02_saplings_ready", 0.15)

	# 03 Regular Fertilizer grows the left sapling into a normal-height tree + dirt dust burst.
	var regular = _spawn_and_advance("Fertilizer", regular_cell)
	var regular_height := int(world.Trees.LastGrownHeight)
	await create_timer(2.0).timeout
	await _focus(stage_center + Vector3(-1.5, float(regular_height) * 0.25, 0.0),
		Vector3(0.0, 1.8, 14.0), 44.0)
	await shot("03_fertilizer_normal_tree", 0.05)
	if regular != null:
		regular.queue_free()

	# 04 Super Fertilizer grows a 20..31 block tree beside the normal tree + gold/dirt dust burst.
	var super_p = _spawn_and_advance("SuperFertilizer", super_cell)
	var super_height := int(world.Trees.LastGrownHeight)
	await create_timer(1.2).timeout
	await _focus(stage_center + Vector3(0.0, 5.0, 0.0), Vector3(0.0, 7.5, 24.0), 48.0)
	await shot("04_super_fertilizer_tall_tree", 0.05)
	if super_p != null:
		super_p.queue_free()

	print("Fertilizers showcase complete: tip=%s heights=%d/%d" % [
		str(tip_visible), regular_height, super_height])
	await create_timer(0.7).timeout
	cam.queue_free()
	await process_frame
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
