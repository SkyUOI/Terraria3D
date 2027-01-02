extends SceneTree

# Rendered Vulkan showcase for ITEM-GLOWSTICKS.
# 01 Six glowstick variants glowing on a night platform (Projectiles 50/53/473/515/870/1089).
# 02 Held Spelunker Glowstick warm hand light + ore sparkles at night.
# 03 Fairy Glowstick (4-frame AI_170 hover) and Rainbow Glowstick close-up.
# 04 Inventory icons + tooltip for all six glowsticks.
# Run: bash scripts/capture-game.sh glowsticks tests/glowsticks_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var stage_center := Vector3.ZERO
var floor_cell_y := 0
var base_cell := Vector3i.ZERO

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.30) -> void:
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

func _focus(target: Vector3, offset: Vector3, fov: float = 40.0) -> void:
	cam.fov = fov
	cam.global_position = target + offset
	cam.look_at(target, Vector3.UP)
	await process_frame
	await process_frame

func _clear_glowsticks() -> void:
	for node in get_nodes_in_group("glowstick_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame

func _clear_sparkles() -> void:
	for node in get_nodes_in_group("spelunker_glowstick_sparkle"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame

func _spawn_staged(item_id: String, pos: Vector3, advance_ticks: int) -> Node:
	var p = player.SpawnGlowstickForTest(item_id, pos, Vector3.ZERO)
	if p == null:
		return null
	p.set_physics_process(false)
	if advance_ticks > 0:
		p.AdvanceForTest(advance_ticks)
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
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.ClearSharedBanksForTest()
	player.set_physics_process(false)
	player.set_process(false)
	player.SetThirdPersonView(true)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(0.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	# Night stage high above the forest canopy with a clean stone platform.
	player.global_position += Vector3(0.0, 60.0, 0.0)
	player.velocity = Vector3.ZERO
	await create_timer(2.0).timeout
	await process_frame
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var stone := int(world.GetBlockModel("Stone"))
	var ore_model := int(world.GetBlockModel("IronOre"))
	base_cell = Vector3i(terrain.to_local(player.global_position).floor())
	floor_cell_y = base_cell.y - 3
	for x in range(base_cell.x - 15, base_cell.x + 16):
		for z in range(base_cell.z - 6, base_cell.z + 23):
			for y in range(floor_cell_y + 1, floor_cell_y + 10):
				tool.set_voxel(Vector3i(x, y, z), 0)
			if abs(x - base_cell.x) <= 13 and abs(z - base_cell.z) <= 4:
				tool.set_voxel(Vector3i(x, floor_cell_y, z), stone)
	stage_center = terrain.to_global(Vector3(base_cell.x + 0.5, floor_cell_y + 1.0, base_cell.z + 0.5))
	await process_frame
	await create_timer(0.5).timeout
	await process_frame

	cam = Camera3D.new()
	cam.name = "ShowcaseCamera"
	cam.fov = 42.0
	cam.near = 0.05
	world.add_child(cam)
	cam.current = true
	await process_frame

	# 01 Six glowsticks resting/hovering in a row on the night platform.
	player.set_process(false)
	player.ClearMainInventory()
	player.SetThirdPersonView(false)
	if player.PlayerModel != null:
		player.PlayerModel.visible = false
	var row_items := ["Glowstick", "StickyGlowstick", "BouncyGlowstick", "SpelunkerGlowstick", "FairyGlowstick", "RainbowGlowstick"]
	var offsets := [-5.0, -3.0, -1.0, 1.0, 3.0, 5.0]
	for i in range(row_items.size()):
		var item_id: String = row_items[i]
		var pos := stage_center + Vector3(offsets[i], 0.35, 0.0)
		var p = _spawn_staged(item_id, pos, 0 if item_id == "FairyGlowstick" else 100)
		if p != null:
			if item_id == "FairyGlowstick":
				# Stage the settled AI_170 hover so it stays in a readable row; frames 0-3 still animate.
				p.SetFairyPhaseForTest(2)
				p.AdvanceForTest(12)
			print("row %s -> type=%d frame=%d color=%s" % [item_id, int(p.ProjectileType), int(p.Frame), str(p.CurrentLightColor)])
	await _focus(stage_center + Vector3(0.0, 0.55, 0.0), Vector3(0.0, 2.5, 9.5), 42.0)
	world.Lighting.RebuildNow()
	await shot("01_six_glowsticks_night_row", 0.15)
	await _clear_glowsticks()

	# 02 Held Spelunker Glowstick: warm hand light + gold ore sparkles on a small ore stack.
	if player.PlayerModel != null:
		player.PlayerModel.visible = true
	player.SetThirdPersonView(true)
	player.global_position = stage_center + Vector3(0.0, float(player.FeetOffsetY) + 0.02, 0.0)
	player.velocity = Vector3.ZERO
	for ox in [-3, 3]:
		for oy in range(1, 4):
			tool.set_voxel(Vector3i(base_cell.x + ox, floor_cell_y + oy, base_cell.z - 1), ore_model)
	for oy in range(1, 3):
		tool.set_voxel(Vector3i(base_cell.x, floor_cell_y + oy, base_cell.z - 3), ore_model)
	await create_timer(0.4).timeout
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("SpelunkerGlowstick", 1)
	player.SelectItemById("SpelunkerGlowstick")
	player.SetSpelunkerRollOverrideForTest(0)
	player.set_process(true)
	for _i in range(3):
		await process_frame
	player.AdvanceHeldGlowstickForTest(11.0 / 60.0)
	await _focus(stage_center + Vector3(0.0, 0.95, -0.4), Vector3(2.5, 1.25, 4.1), 40.0)
	world.Lighting.RebuildNow()
	await shot("02_held_spelunker_glowstick_ores", 0.04)
	player.SetSpelunkerRollOverrideForTest(-1)
	await _clear_sparkles()

	# 03 Close-up: AI_170 Fairy Glowstick (4 frames) beside a cyan Rainbow Glowstick.
	player.set_process(false)
	player.ClearMainInventory()
	player.AdvanceHeldGlowstickForTest(0.0)
	player.global_position = stage_center + Vector3(7.0, 0.0, 5.0)
	player.SetThirdPersonView(false)
	if player.PlayerModel != null:
		player.PlayerModel.visible = false
	await _clear_glowsticks()
	var fairy = _spawn_staged("FairyGlowstick", stage_center + Vector3(-1.05, 0.72, -0.7), 0)
	if fairy != null:
		fairy.SetFairyPhaseForTest(2)
		fairy.AdvanceForTest(12)
		print("fairy closeup frame=%d frameName=%s color=%s" % [int(fairy.Frame), str(fairy.CurrentTextureFrameName), str(fairy.CurrentLightColor)])
	var rainbow = _spawn_staged("RainbowGlowstick", stage_center + Vector3(1.0, 0.34, -0.7), 112)
	if rainbow != null:
		print("rainbow closeup tick=112 color=%s tint=%s" % [str(rainbow.CurrentLightColor), str(rainbow.CurrentSpriteTint)])
	await _focus(stage_center + Vector3(0.0, 0.55, -0.7), Vector3(0.0, 1.0, 3.0), 38.0)
	world.Lighting.RebuildNow()
	await shot("03_fairy_and_rainbow_closeup", 0.15)

	# 04 Inventory icons/tooltip for all six glowsticks.
	await _clear_glowsticks()
	player.ClearMainInventory()
	for item_id in row_items:
		player.GiveItem(str(item_id), 3)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_3", true, false))
	await shot("04_glowstick_inventory_tooltip", 0.30)
	var tip = ui.find_child("Tooltip", true, false)
	var tip_visible: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	print("Glowsticks showcase complete: tooltip_visible=%s kinds=%d" % [str(tip_visible), row_items.size()])
	await _clear_glowsticks()
	await _clear_sparkles()
	cam.queue_free()
	await process_frame
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
