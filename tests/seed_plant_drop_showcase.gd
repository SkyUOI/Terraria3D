extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-SEED-GRASS-DROP:
# 01: Seed + Blowpipe in inventory with Seed tooltip.
# 02: Cutting TallGrass/YellowMarigold/SkyBlueFlower with Blowpipe and forced drops.
# 03: Blowgun preserving seed drops and CobwebBlock never dropping seeds.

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

func _plant_and_cut(block_id: String, roll: int) -> int:
	var terrain = world.Terrain
	var local: Vector3i = Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(2, 0, 0)
	var tool = terrain.get_voxel_tool()
	var model: int = int(world.GetBlockModel(block_id))
	tool.set_voxel(local, model)
	tool = null
	player.PlantSeedRollOverrideForTest = roll
	var before: int = int(player.CountInventoryItem("Seed"))
	var ok: bool = bool(player.MineVoxelAt(local, false))
	var after: int = int(player.CountInventoryItem("Seed"))
	if not ok:
		push_error("MineVoxelAt failed for " + block_id)
		return -99
	if int(world.Terrain.get_voxel_tool().get_voxel(local)) != 0:
		push_error("Plant voxel not removed for " + block_id)
		return -98
	return after - before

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
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	ui.visible = true
	await create_timer(1.5).timeout
	await process_frame

	# Rule checks through the real voxel-cut path.
	player.ClearMainInventory()
	var no_tool: int = _plant_and_cut("TallGrass", 0)
	player.GiveItem("Blowpipe", 1)
	var pipe_grass: int = _plant_and_cut("YellowMarigold", 0)
	var pipe_fail: int = _plant_and_cut("SkyBlueFlower", 1)
	var pipe_web: int = _plant_and_cut("CobwebBlock", 0)
	player.ClearMainInventory()
	player.GiveItem("Blowgun", 1)
	var gun_flower: int = _plant_and_cut("SkyBlueFlower", 0)
	var rules_ok: bool = no_tool == 0 and pipe_grass == 1 and pipe_fail == 0 \
		and pipe_web == 0 and gun_flower == 1

	# 01: Blowpipe + Seed stack in inventory.
	player.ClearMainInventory()
	player.GiveItem("Blowpipe", 1)
	player.GiveItem("Seed", 12 + pipe_grass + pipe_fail + gun_flower)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_1", true, false))
	await shot("01_seed_with_blowpipe_inventory")
	var tip = ui.find_child("Tooltip", true, false)
	var tip_ok: bool = tip != null and tip.visible and tip.is_visible_in_tree()

	# 02: Blowgun + dropped seeds from SkyBlueFlower.
	player.ClearMainInventory()
	player.GiveItem("Blowgun", 1)
	player.GiveItem("Seed", 2 + gun_flower)
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_1", true, false))
	await shot("02_blowgun_seed_drop_inventory")

	# 03: Inventory with Seed and non-dropping CobwebBlock context note (stack 1).
	player.ClearMainInventory()
	player.GiveItem("Blowpipe", 1)
	player.GiveItem("Seed", 1)
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_1", true, false))
	await shot("03_seed_single_stack_inventory")

	print("Seed grass drop showcase complete: rules=%s no_tool=%d pipe_grass=%d pipe_fail=%d pipe_web=%d gun_flower=%d tip=%s" % [
		str(rules_ok), no_tool, pipe_grass, pipe_fail, pipe_web, gun_flower, str(tip_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if rules_ok and tip_ok else 1)
