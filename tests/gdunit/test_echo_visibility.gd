extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _spawn_world(clear_state: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _find_furniture(world: Node, cell: Vector3i, furniture_id: String):
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world and node.FurnitureId == furniture_id and node.VoxelPos == cell:
			return node
	return null

func test_echo_block_wall_coating_monolith_equipment_wiring_and_persist() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player: CharacterBody3D = holder[1]
	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	var echo_model: int = int(world.GetBlockModel("EchoBlock"))
	assert_int(echo_model).override_failure_message("EchoBlock voxel model must be registered").is_greater(0)

	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 14, -8)
	for x in range(-4, 17):
		for z in range(-4, 5):
			tool.set_voxel(Vector3i(base.x + x, base.y - 1, base.z + z), stone)
			for y in range(0, 9):
				tool.set_voxel(Vector3i(base.x + x, base.y + y, base.z + z), 0)
	await get_tree().process_frame

	var echo_block := base + Vector3i(0, 0, 0)
	var echo_mine := base + Vector3i(1, 0, 0)
	var coated_block := base + Vector3i(2, 0, 0)
	var echo_wall := base + Vector3i(4, 0, 0)
	var coated_wall := base + Vector3i(6, 0, 0)
	var normal_wall := base + Vector3i(8, 0, 0)
	var monolith_cell := base + Vector3i(11, 0, 0)

	# Place EchoBlock through the real item placement path.
	player.ClearMainInventory()
	player.GiveItem("EchoBlock", 2)
	assert_bool(player.SelectItemById("EchoBlock")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(echo_block)).override_failure_message(
		"EchoBlock should be placeable as an EchoBlock voxel").is_true()
	assert_bool(player.PlaceSelectedBlockAt(echo_mine)).is_true()
	assert_str(str(world.GetVoxelBlockId(echo_block))).is_equal("EchoBlock")
	assert_int(int(world.GetVoxelModel(echo_block))).is_equal(echo_model)

	# Plain block with EchoCoating + plain wall with EchoCoating; plus EchoWall and a normal wall.
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 1)
	assert_bool(player.SelectItemById("StoneBlock")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(coated_block)).is_true()
	var stone_base_model := int(world.GetBlockModel("Stone"))
	assert_int(int(world.GetVoxelModel(coated_block))).is_equal(stone_base_model)
	var coated_model := int(world.GetVoxelModel(coated_block))
	assert_bool(world.Walls.PlaceWall(echo_wall, Vector3i.BACK, "EchoWall")).is_true()
	assert_bool(world.Walls.PlaceWall(coated_wall, Vector3i.BACK, "WoodWall")).is_true()
	assert_bool(world.Walls.PlaceWall(normal_wall, Vector3i.BACK, "WoodWall")).is_true()
	player.SetBlockPaintColorForTest(coated_block, 5, 2)
	coated_model = int(world.GetVoxelModel(coated_block))
	assert_bool(coated_model != stone_base_model).override_failure_message(
		"EchoCoating should swap the ordinary block to its echo-hidden voxel model variant").is_true()
	assert_str(str(world.GetVoxelBlockId(coated_block))).override_failure_message(
		"Echo-coated variant must keep original Stone block identity").is_equal("Stone")
	assert_str(str(world.GetBlockDropItemId("Stone"))).is_equal("StoneBlock")
	player.SetBlockPaintColorForTest(coated_block, 0, 0)
	assert_int(int(world.GetVoxelModel(coated_block))).override_failure_message(
		"Clearing EchoCoating should restore the base voxel model").is_equal(stone_base_model)
	player.SetBlockPaintColorForTest(coated_block, 5, 2)
	assert_int(int(world.GetVoxelModel(coated_block))).is_equal(coated_model)
	player.SetWallPaintColorForTest(coated_wall, Vector3i.BACK, 12, 2)
	await get_tree().process_frame

	# Baseline: no sight. EchoBlock hidden in shader, EchoWall/EchoCoated wall hidden (normal stays),
	# and EchoCoated/embedded overlays hidden while overlay records still exist.
	assert_bool(player.EchoSightActiveForTest).is_false()
	assert_bool(player.EchoBlocksShaderVisibleForTest).is_false()
	assert_bool(world.Walls.IsWallVisualVisibleForTest(echo_wall, Vector3i.BACK)).is_false()
	assert_bool(world.Walls.IsWallVisualVisibleForTest(coated_wall, Vector3i.BACK)).is_false()
	assert_bool(world.Walls.IsWallVisualVisibleForTest(normal_wall, Vector3i.BACK)).is_true()
	assert_int(int(player.PaintOverlayBlockCountForTest)).is_equal(1)
	assert_int(int(player.PaintOverlayWallCountForTest)).is_equal(1)
	assert_bool(player.PaintOverlayBlockVisibleForTest(coated_block)).is_false()
	assert_bool(player.PaintOverlayWallVisibleForTest(coated_wall, Vector3i.BACK)).is_false()

	# Colour-only overlays on EchoBlock/EchoWall also follow echo sight.
	player.SetBlockPaintColorForTest(echo_block, 2, 0)
	player.SetWallPaintColorForTest(echo_wall, Vector3i.BACK, 2, 0)
	assert_int(int(player.PaintOverlayBlockCountForTest)).is_equal(2)
	assert_int(int(player.PaintOverlayWallCountForTest)).is_equal(2)
	assert_bool(player.PaintOverlayBlockVisibleForTest(echo_block)).is_false()
	assert_bool(player.PaintOverlayWallVisibleForTest(echo_wall, Vector3i.BACK)).is_false()

	# Spectre Goggles functional accessory enables echo sight immediately.
	player.GiveItem("SpectreGoggles", 1)
	assert_bool(player.EquipAccessory("SpectreGoggles")).is_true()
	assert_bool(player.EchoSightActiveForTest).is_true()
	assert_bool(player.EchoBlocksShaderVisibleForTest).is_true()
	assert_bool(world.Walls.IsWallVisualVisibleForTest(echo_wall, Vector3i.BACK)).is_true()
	assert_bool(world.Walls.IsWallVisualVisibleForTest(coated_wall, Vector3i.BACK)).is_true()
	assert_bool(player.PaintOverlayBlockVisibleForTest(coated_block)).is_true()
	assert_bool(player.PaintOverlayWallVisibleForTest(coated_wall, Vector3i.BACK)).is_true()
	assert_bool(player.PaintOverlayBlockVisibleForTest(echo_block)).is_true()
	assert_bool(player.PaintOverlayWallVisibleForTest(echo_wall, Vector3i.BACK)).is_true()

	player.ClearEquippedGear()
	assert_bool(player.EchoSightActiveForTest).is_false()
	assert_bool(world.Walls.IsWallVisualVisibleForTest(echo_wall, Vector3i.BACK)).is_false()

	# EchoMonolith can be worn as functional or vanity accessory (vanilla Item 5345 accessory+vanity).
	player.ClearMainInventory()
	player.GiveItem("EchoMonolith", 1)
	assert_bool(player.EquipAccessory("EchoMonolith")).is_true()
	assert_bool(player.EchoSightActiveForTest).is_true()
	player.ClearEquippedGear()
	assert_bool(player.EchoSightActiveForTest).is_false()
	player.GiveItem("EchoMonolith", 1)
	assert_bool(player.EquipVanityAccessory("EchoMonolith")).is_true()
	assert_bool(player.EchoSightActiveForTest).is_true()
	player.ClearEquippedGear()
	assert_bool(player.EchoSightActiveForTest).is_false()

	# Place EchoMonolith furniture: starts inactive; ToggleFixture activates echo sight.
	player.ClearMainInventory()
	player.GiveItem("EchoMonolith", 1)
	assert_bool(player.SelectItemById("EchoMonolith")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(monolith_cell)).override_failure_message(
		"EchoMonolith placement should succeed").is_true()
	await get_tree().process_frame
	var monolith = _find_furniture(world, monolith_cell, "EchoMonolith")
	assert_object(monolith).override_failure_message("Placed EchoMonolith node missing").is_not_null()
	assert_bool(monolith.is_in_group("switchable_furniture")).is_true()
	assert_bool(monolith.is_in_group("floor_models")).is_true()
	assert_bool(monolith.EchoMonolithActive).is_false()
	assert_bool(player.EchoSightActiveForTest).is_false()
	assert_int(monolith.EchoMonolithFrameIndex).is_equal(-1)
	assert_bool(monolith.EchoMonolithGlowVisibleForTest).is_false()
	assert_str(monolith.EchoMonolithBodyMeshNameForTest).is_equal("EchoMonolith")
	assert_object(monolith.get_node_or_null("EchoMonolithGlowMask")).override_failure_message(
		"Echo Monolith must not create a camera-facing glow billboard").is_null()

	monolith.ToggleFixture()
	await get_tree().process_frame
	assert_bool(monolith.EchoMonolithActive).is_true()
	assert_bool(player.EchoSightActiveForTest).is_true()
	assert_bool(world.Walls.IsWallVisualVisibleForTest(echo_wall, Vector3i.BACK)).is_true()
	assert_bool(world.Walls.IsWallVisualVisibleForTest(coated_wall, Vector3i.BACK)).is_true()
	assert_bool(player.EchoBlocksShaderVisibleForTest).is_true()
	assert_int(monolith.EchoMonolithFrameIndex).override_failure_message(
		"Active Echo Monolith must use vanilla active animation frame 1..8").is_between(0, 7)
	assert_bool(monolith.EchoMonolithGlowVisibleForTest).override_failure_message(
		"Active Echo Monolith must show per-surface Glow_330 emission").is_true()
	assert_object(monolith.get_node_or_null("EchoMonolithGlowMask")).override_failure_message(
		"Active Echo Monolith must not use the old camera-facing glow billboard").is_null()
	var glow_mat = monolith.EchoMonolithSurfaceGlowMaterialForTest
	assert_object(glow_mat).override_failure_message("Missing surface glow ShaderMaterial").is_not_null()
	if glow_mat != null:
		assert_bool(glow_mat is ShaderMaterial).is_true()
		assert_str(str(glow_mat.shader.resource_path)).override_failure_message(
			"Unexpected Echo Monolith glow shader").is_equal("res://src/furniture/echo_monolith/echo_monolith_glow.gdshader")
		assert_object(glow_mat.get_shader_parameter("glow_tex")).override_failure_message(
			"Surface glow shader missing Glow_330 strip").is_not_null()
		assert_int(int(round(float(glow_mat.get_shader_parameter("frame_index"))))).override_failure_message(
			"Surface glow frame must follow active frame animation").is_equal(int(monolith.EchoMonolithFrameIndex))
	assert_bool(str(monolith.EchoMonolithBodyMeshNameForTest).begins_with("EchoMonolithActive")).override_failure_message(
		"Active Echo Monolith must use the active 3D frame mesh, got " + str(monolith.EchoMonolithBodyMeshNameForTest)).is_true()

	# Wiring pulse on a cell covered by the monolith toggles it off (WorldGen.SwitchMonolith path).
	var wiring = world.Wiring
	assert_bool(wiring.PlaceWireColor(monolith_cell, 0)).is_true()
	assert_bool(wiring.TriggerAtColor(monolith_cell, 0) > 0).is_true()
	assert_bool(monolith.EchoMonolithActive).is_false()
	assert_bool(player.EchoSightActiveForTest).is_false()
	assert_int(monolith.EchoMonolithFrameIndex).is_equal(-1)
	assert_bool(monolith.EchoMonolithGlowVisibleForTest).is_false()
	assert_str(monolith.EchoMonolithBodyMeshNameForTest).is_equal("EchoMonolith")
	monolith.ToggleFixture()
	await get_tree().process_frame
	assert_bool(monolith.EchoMonolithActive).is_true()
	assert_bool(player.EchoSightActiveForTest).is_true()

	# EchoBlock mining drops EchoBlock while model is present.
	player.GiveItem("Picksaw", 1)
	var echo_before: int = int(player.CountInventoryItem("EchoBlock"))
	assert_bool(player.HitVoxelWithTool(echo_mine, "Picksaw")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("EchoBlock"))).is_equal(echo_before + 1)

	# Save/reload persists active monolith + echo sight + hidden/shown wall state.
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("\"EchoMonolithActive\":true")).is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2 = reloaded[0]
	var player2: CharacterBody3D = reloaded[1]
	await get_tree().process_frame
	await get_tree().process_frame
	var monolith2 = _find_furniture(world2, monolith_cell, "EchoMonolith")
	assert_object(monolith2).override_failure_message("Reloaded EchoMonolith missing").is_not_null()
	assert_bool(monolith2.EchoMonolithActive).override_failure_message(
		"Reloaded EchoMonolithActive should stay true").is_true()
	assert_int(int(world2.GetVoxelModel(coated_block))).override_failure_message(
		"Reloaded EchoCoated ordinary block should keep its hidden-compatible voxel model").is_equal(coated_model)
	assert_str(str(world2.GetVoxelBlockId(coated_block))).is_equal("Stone")
	assert_bool(player2.EchoSightActiveForTest).override_failure_message(
		"Active loaded EchoMonolith should grant echo sight").is_true()
	assert_int(monolith2.EchoMonolithFrameIndex).override_failure_message(
		"Reloaded active Echo Monolith should animate vanilla active frames").is_between(0, 7)
	assert_bool(monolith2.EchoMonolithGlowVisibleForTest).override_failure_message(
		"Reloaded active Echo Monolith should show its glow mask").is_true()
	assert_bool(world2.Walls.IsWallVisualVisibleForTest(echo_wall, Vector3i.BACK)).override_failure_message(
		"Loaded active EchoMonolith should reveal EchoWall").is_true()
	assert_bool(world2.Walls.IsWallVisualVisibleForTest(coated_wall, Vector3i.BACK)).is_true()
	assert_bool(player2.PaintOverlayWallVisibleForTest(coated_wall, Vector3i.BACK)).is_true()

	monolith2.ToggleFixture()
	assert_bool(monolith2.EchoMonolithActive).is_false()
	assert_bool(player2.EchoSightActiveForTest).is_false()
	assert_bool(world2.Walls.IsWallVisualVisibleForTest(echo_wall, Vector3i.BACK)).is_false()
	assert_bool(world2.Walls.IsWallVisualVisibleForTest(coated_wall, Vector3i.BACK)).is_false()
	assert_bool(player2.PaintOverlayWallVisibleForTest(coated_wall, Vector3i.BACK)).is_false()

	await Helper.dispose_world(self, world2)
